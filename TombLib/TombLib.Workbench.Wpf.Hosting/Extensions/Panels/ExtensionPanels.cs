using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// The panels of all extensions of a program, with the command that shows and hides each of them.
/// </summary>
/// <param name="host">Knows which extensions run.</param>
/// <param name="program">Takes the calls back when the program ends.</param>
/// <param name="contents">Makes the places of the contents.</param>
/// <param name="windows">Knows whether a window of the program waits for the user.</param>
/// <param name="states">Has the buttons of the commands follow the panels.</param>
/// <param name="text">The language of the user.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
public sealed class ExtensionPanels(
    ExtensionHost host, IProgram program, ExtensionContents contents, IQuestionWindows windows, ICommandStates states, ILocalizationService text, IUiDispatcher? dispatcher = null) : IPanelCommands
{
    // By the id of the extension.
    private readonly Dictionary<string, List<ExtensionPanelEntry>> _panels = new(StringComparer.OrdinalIgnoreCase);

    private IPanelSurface? _surface;

    /// <summary>Gets the panels of the extensions that run.</summary>
    public IEnumerable<ExtensionPanelEntry> All => host.Running.SelectMany(GetPanels);

    /// <summary>
    /// Gives the panels the main window that shows them.
    /// </summary>
    /// <param name="surface">Shows the panels.</param>
    public void Attach(IPanelSurface surface)
        => _surface = surface;

    /// <summary>
    /// Gets the service that an extension names in its constructor.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The panels of the extension.</returns>
    public IExtensionPanels For(ExtensionManifest extension)
        => new OfExtension(this, extension);

    /// <summary>
    /// Finds a panel by its id.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <returns>The panel, or <see langword="null"/> when no extension that runs has it.</returns>
    public ExtensionPanelEntry? Find(string id)
        => All.FirstOrDefault(panel => string.Equals(panel.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Tells whether an extension is installed, although it need not run.
    /// </summary>
    /// <param name="id">The id of a panel.</param>
    /// <returns><see langword="false"/> when the extension of the panel is gone.</returns>
    public bool IsInstalled(string id)
        => host.Found.Any(extension => extension is { Manifest: { } manifest, IsRemoved: false } && id.StartsWith($"{ExtensionPanelEntry.IdPrefix}{manifest.Id}/", StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    public IEnumerable<ExtensionCommand> GetPanelCommands(RunningExtension extension)
        => GetPanels(extension).Select(CreateCommand);

    private IReadOnlyList<ExtensionPanelEntry> GetPanels(RunningExtension extension)
        => _panels.GetValueOrDefault(extension.Manifest.Id) ?? [];

    private ExtensionCommand CreateCommand(ExtensionPanelEntry entry)
        => new(entry.CommandName, entry.Panel.Title, _ =>
        {
            if (entry.IsShown)
                _surface?.Hide(entry);
            else
                _surface?.Show(entry);

            return Task.CompletedTask;
        })
        {
            Description = text.Format("~TombLib.Extensions.PanelDescription", entry.Panel.Title, entry.Extension.Name),
            Icon = entry.Panel.Icon,
            IsChecked = () => entry.IsShown,
            Unavailable = GetUnavailable
        };

    private string? GetUnavailable()
        => _surface is null ? text["~TombLib.Extensions.NoPanels"] : _surface.Unavailable;

    private void Add(ExtensionManifest extension, ExtensionPanel panel)
    {
        ArgumentNullException.ThrowIfNull(panel);
        ArgumentNullException.ThrowIfNull(panel.Create);
        ArgumentException.ThrowIfNullOrWhiteSpace(panel.Title);
        ContentRules.CheckName(panel.Name);
        ContentRules.CheckSize(panel.Size);

        if (host.Running.Any(running => running.Manifest.Id == extension.Id))
            throw new InvalidOperationException("The extension has started. It adds its panels while it registers.");

        if (!_panels.TryGetValue(extension.Id, out List<ExtensionPanelEntry>? panels))
            _panels.Add(extension.Id, panels = []);

        if (panels.Any(other => string.Equals(other.Panel.Name, panel.Name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"The extension has two panels with the name \"{panel.Name}\".");

        var entry = new ExtensionPanelEntry(extension, panel, folder => contents.Add(extension, token => panel.Create(new PanelPlace { CancellationToken = token, ProjectFolder = folder })));

        entry.IsShownChanged += states.Refresh;
        panels.Add(entry);
    }

    private ExtensionPanelEntry Get(ExtensionManifest extension, string name)
        => _panels.GetValueOrDefault(extension.Id)?.FirstOrDefault(entry => string.Equals(entry.Panel.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"The extension has no panel with the name \"{name}\".", nameof(name));

    private async Task<ShowOutcome> SetShownAsync(ExtensionPanelEntry entry, bool isShown, CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, program.CancellationToken);

        cancellation.Token.ThrowIfCancellationRequested();

        if (dispatcher is null)
            return SetShown(entry, isShown);

        // The caller goes on in its own thread.
        var shown = new TaskCompletionSource<ShowOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);

        await using CancellationTokenRegistration registration = cancellation.Token.Register(() => shown.TrySetCanceled(cancellation.Token));

        // Also on the UI thread in a turn of its own: the content can ask while the program is hiding or showing it, and a second change in the middle of the first one breaks the panel.
        dispatcher.Post(() =>
        {
            // A cancel that comes later is too late.
            if (!registration.Unregister())
                return;

            try
            {
                shown.SetResult(SetShown(entry, isShown));
            }
            catch (Exception exception)
            {
                shown.SetException(exception);
            }
        });

        return await shown.Task.ConfigureAwait(false);
    }

    private ShowOutcome SetShown(ExtensionPanelEntry entry, bool isShown)
    {
        if (windows.GetBusyReason(null) is { } reason)
            return new ShowOutcome(OutcomeKind.Refused) { Reason = reason, Refusal = RefusalKind.Busy };

        if (GetUnavailable() is { } unavailable)
            return new ShowOutcome(OutcomeKind.Refused) { Reason = unavailable, Refusal = RefusalKind.NotPossible };

        if (isShown)
            _surface?.Show(entry);
        else if (entry.IsShown)
            _surface?.Hide(entry);
        else
            return new ShowOutcome(OutcomeKind.Unchanged);

        return new ShowOutcome(OutcomeKind.Done);
    }

    private sealed class OfExtension(ExtensionPanels all, ExtensionManifest extension) : IExtensionPanels
    {
        public void Add(ExtensionPanel panel)
            => all.Add(extension, panel);

        public Task<ShowOutcome> ShowAsync(string name, CancellationToken cancellationToken = default)
            => all.SetShownAsync(all.Get(extension, name), isShown: true, cancellationToken);

        public Task<ShowOutcome> HideAsync(string name, CancellationToken cancellationToken = default)
            => all.SetShownAsync(all.Get(extension, name), isShown: false, cancellationToken);

        public bool IsShown(string name)
            => all.Get(extension, name).IsShown;
    }
}
