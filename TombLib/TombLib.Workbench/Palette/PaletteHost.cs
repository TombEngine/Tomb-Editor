using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.QuickPick;
using Nickelony.Toolkit.QuickPick.Commands;
using Nickelony.Toolkit.Settings.QuickPick;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Palette;

/// <summary>
/// The command palette and its modes: one <see cref="QuickPickController"/> over the command mode and every mode a slice offers.
/// </summary>
/// <remarks>
/// <para>
/// The command mode lists the catalog of the <see cref="CommandHost"/> and runs the accepted command through the host's runner, so
/// the palette lists exactly what a key, a menu and an agent can run. Other modes (files, symbols, open editors, line, the Script
/// Catalog) are added with <see cref="AddMode"/> under a row of the <see cref="PaletteModes"/> table, which is the one place the
/// prefixes live; a row can be taken once, and a prefix is never read from a provider. A host with no files mode can let the command mode answer the empty prefix too
/// (<see cref="PaletteHostOptions.CommandsWithoutPrefix"/>).
/// </para>
/// <para>
/// The host creates the controller on first use and hands it the whole set of modes again (<see cref="QuickPickController.SetModes"/>)
/// whenever the set changes. The controller starts its next session with the new set, and an open session keeps the modes it started
/// with, so a module that activates under an open palette does not close it. The recently used items live in the host (in memory, or
/// in the file of <see cref="PaletteHostOptions.RecentsPath"/>), and the controller keeps them by prefix, so a change of the set keeps them.
/// Everything here belongs to the UI thread: the controller takes the synchronization context of the thread that first needs it.
/// </para>
/// </remarks>
public sealed class PaletteHost : IDisposable
{
    private readonly CommandHost _commands;
    private readonly PaletteHostOptions _options;
    private readonly ILogger _logger;
    private readonly List<Registration> _registrations = [];
    private readonly InMemoryQuickPickRecentStore _memoryRecents = new();

    private QuickPickController? _controller;
    private JsonQuickPickRecentStore? _recentStore;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="PaletteHost"/> class with the command mode registered.
    /// </summary>
    /// <param name="commands">The command host whose catalog the command mode lists.</param>
    /// <param name="options">The texts, recents file and fault callback, or <see langword="null"/> for the defaults.</param>
    /// <param name="contributors">The slices that supply modes up front, or <see langword="null"/> for none.</param>
    /// <param name="logger">Receives the failures the palette contained, or <see langword="null"/> to log nowhere.</param>
    public PaletteHost(
        CommandHost commands,
        PaletteHostOptions? options = null,
        IEnumerable<IPaletteModeContributor>? contributors = null,
        ILogger<PaletteHost>? logger = null)
    {
        _commands = commands;
        _options = options ?? new PaletteHostOptions();
        _logger = logger ?? NullLogger<PaletteHost>.Instance;

        _registrations.Add(new Registration(PaletteModes.Commands, CreateCommandProvider()));

        foreach (IPaletteModeContributor contributor in contributors ?? [])
        {
            foreach (PaletteModeRegistration registration in contributor.CreateModes())
                Add(registration.Mode, registration.Provider);
        }
    }

    /// <summary>
    /// Gets or sets the source of the shortcut text of a command (the key bindings' <c>GetDisplayText</c>), which the command mode
    /// shows at the right edge of a row, or <see langword="null"/> for none.
    /// </summary>
    /// <remarks>The palette reads it on every listing, so a rebound key shows the next time the palette opens.</remarks>
    public Func<string, string?>? GetShortcutText { get; set; }

    /// <summary>
    /// Gets or sets the function that opens a quick pick of the host application in place of the palette's own: it gets the text to start with (the prefix of the mode and the query after it).
    /// While it is set, <see cref="Open"/> calls it and the host creates no controller, so a presenter is not needed either. It is <see langword="null"/> for an application whose palette is
    /// the only quick pick.
    /// </summary>
    public Action<string>? ExternalOpener { get; set; }

    /// <summary>Raised after the set of modes changed: a module added a mode or took one away.</summary>
    public event EventHandler? ModesChanged;

    /// <summary>Gets the modes that are registered now, in the order of the table.</summary>
    public IReadOnlyList<PaletteMode> Modes
        => [.. PaletteModes.All.Where(mode => mode.IsReserved || _registrations.Any(registration => registration.Mode == mode))];

    /// <summary>Gets a value indicating whether the palette is open.</summary>
    public bool IsOpen => _controller?.State.IsOpen == true;

    /// <summary>
    /// Gets the controller that a presenter shows, creating it on first use.
    /// </summary>
    /// <exception cref="InvalidOperationException">The thread has no UI synchronization context, or the host is disposed.</exception>
    public QuickPickController Controller
    {
        get
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);

            return _controller ??= CreateController();
        }
    }

    /// <summary>
    /// Offers a provider under a row of the table of modes. An open palette keeps its modes until its session ends.
    /// </summary>
    /// <param name="mode">The row of <see cref="PaletteModes"/>.</param>
    /// <param name="provider">The provider of the mode.</param>
    /// <returns>
    /// The handle that takes the mode away again when it is disposed, which belongs to the thread of the controller (the UI thread, as every member of the host). The host does not dispose the provider.
    /// </returns>
    /// <exception cref="ArgumentException">
    /// The mode is not a row of the table, is reserved, or is taken, or the provider serves another mode.
    /// </exception>
    /// <exception cref="InvalidOperationException">The controller exists and the caller is not on its thread.</exception>
    public IDisposable AddMode(PaletteMode mode, IQuickPickProvider provider)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        Registration registration = Add(mode, provider);

        ApplyModes();

        return new ModeHandle(this, registration);
    }

    /// <summary>
    /// Tells whether a mode can be opened now.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="true"/> for the list of modes and for a mode with a provider.</returns>
    public bool IsAvailable(PaletteMode mode)
        => mode.IsReserved || _registrations.Any(registration => registration.Mode == mode);

    /// <summary>
    /// Opens the palette in a mode.
    /// </summary>
    /// <param name="mode">The mode to open.</param>
    /// <param name="query">The text to start with, after the prefix.</param>
    /// <returns><see langword="false"/> when no provider serves the mode, so nothing opened.</returns>
    public bool Open(PaletteMode mode, string query = "")
    {
        if (!IsAvailable(mode))
            return false;

        if (ExternalOpener is { } opener)
            opener(mode.Prefix + query);
        else
            Controller.Open(mode.Prefix + query);

        return true;
    }

    /// <summary>
    /// Gets the modes that are registered now as quick pick modes, each under the prefix of its row of the table, for an application that shows them in a quick pick of its own
    /// (<see cref="ExternalOpener"/>). The list of modes (<c>?</c>) is the quick pick library's and is not in it.
    /// </summary>
    /// <returns>The modes, in the order of the table.</returns>
    public IReadOnlyList<QuickPickMode> GetModes()
        => CreateModes();

    /// <summary>Ends the open session without accepting anything.</summary>
    public void Dismiss()
        => _controller?.Dismiss();

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _controller?.Dispose();
        _controller = null;
    }

    private Registration Add(PaletteMode mode, IQuickPickProvider provider)
    {
        if (!PaletteModes.Contains(mode))
            throw new ArgumentException($"The palette mode '{mode.Id}' is not a row of the table of modes.", nameof(mode));

        if (mode.IsReserved)
            throw new ArgumentException($"The palette mode '{mode.Id}' is reserved by the quick pick library and cannot have a provider.", nameof(mode));

        if (_registrations.Any(registration => registration.Mode == mode))
            throw new ArgumentException($"The palette mode '{mode.Id}' already has a provider.", nameof(mode));

        if (_options.CommandsWithoutPrefix && mode == PaletteModes.Files)
            throw new ArgumentException("The command mode answers the text with no prefix, so the palette cannot have a files mode.", nameof(mode));

        if (_registrations.Any(registration => ReferenceEquals(registration.Provider, provider)))
            throw new ArgumentException("A provider can serve one palette mode only.", nameof(provider));

        var registration = new Registration(mode, provider);

        _registrations.Add(registration);

        return registration;
    }

    private void Remove(Registration registration)
    {
        if (_isDisposed || !_registrations.Remove(registration))
            return;

        ApplyModes();
    }

    // The controller starts its next session with the set it is given, and an open session keeps its own.
    private void ApplyModes()
    {
        _controller?.SetModes(CreateModes());

        ModesChanged?.Invoke(this, EventArgs.Empty);
    }

    private QuickPickController CreateController()
    {
        QuickPickControllerOptions controllerOptions = (_options.Controller ?? QuickPickControllerOptions.Default) with { EnableHelpMode = true };

        return new QuickPickController(CreateModes(), GetRecentStore(), controllerOptions, dispatcher: null, timeProvider: null, ReportFault);
    }

    private QuickPickMode[] CreateModes()
    {
        return
        [
            .. _registrations
                .OrderBy(registration => OrderOf(registration.Mode))
                .Select(registration => new QuickPickMode(registration.Provider, GetPrefix(registration.Mode)))
        ];
    }

    // The prefix that a mode is offered under. The command mode takes the empty prefix when the host asks for it, so one provider and one list of recent commands serve both the text with the
    // prefix that Open types and the text with none.
    private string GetPrefix(PaletteMode mode)
        => _options.CommandsWithoutPrefix && mode == PaletteModes.Commands ? PaletteModes.Files.Prefix : mode.Prefix;

    private static int OrderOf(PaletteMode mode)
    {
        for (int i = 0; i < PaletteModes.All.Count; i++)
        {
            if (PaletteModes.All[i] == mode)
                return i;
        }

        return int.MaxValue;
    }

    private IQuickPickProvider CreateCommandProvider()
    {
        var provider = new CommandQuickPickProvider(
            _commands.Runner,
            new CommandQuickPickHooks
            {
                GetTitle = command => _options.Text?.GetTitle(command),
                GetCategory = command => _options.Text?.GetCategory(command),
                GetShortcutText = command => GetShortcutText?.Invoke(command.Id) is { Length: > 0 } text ? text : null
            },
            _options.Commands);

        return _options.RefineCommandItem is not null || _options.CommandsWithoutPrefix
            ? new CommandRowProvider(provider, _options.RefineCommandItem, ignoreCommandPrefix: _options.CommandsWithoutPrefix)
            : provider;
    }

    private IQuickPickRecentStore GetRecentStore()
        => _options.RecentsPath is { } path ? _recentStore ??= JsonQuickPickRecentStore.Create(path) : _memoryRecents;

    private void ReportFault(Exception exception)
    {
        _logger.LogWarning(exception, "The command palette contained a failure.");
        _options.ReportFault?.Invoke(exception);
    }

    private sealed record Registration(PaletteMode Mode, IQuickPickProvider Provider);

    private sealed class ModeHandle(PaletteHost host, Registration registration) : IDisposable
    {
        public void Dispose()
            => host.Remove(registration);
    }
}
