using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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
/// prefixes live (T47d); a row can be taken once, and a prefix is never read from a provider.
/// </para>
/// <para>
/// The library fixes the modes when it creates a controller, so the host creates it on first use and again after the set of modes
/// changed, and raises <see cref="ControllerChanged"/> so a presenter follows. A change while the palette is open waits until the
/// palette closes, so a module that activates under an open palette does not close it. The recently used items live in the host
/// (in memory, or in the file of <see cref="PaletteHostOptions.RecentsPath"/>), not in a controller, so a rebuild keeps them.
/// Everything here belongs to the UI thread: the controller takes the synchronization context of the thread that first needs it.
/// </para>
/// </remarks>
public sealed class PaletteHost : IDisposable
{
    private readonly CommandHost _commands;
    private readonly PaletteHostOptions _options;
    private readonly ILogger _logger;
    private readonly List<Registration> _registrations = [];
    private readonly MemoryRecentStore _memoryRecents = new();

    private QuickPickController? _controller;
    private SynchronizationContext? _controllerContext;
    private JsonQuickPickRecentStore? _recentStore;
    private bool _isRebuildPending;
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
    /// Raised after the controller was replaced because the set of modes changed. A presenter reads <see cref="Controller"/> again.
    /// </summary>
    public event EventHandler? ControllerChanged;

    /// <summary>
    /// Offers a provider under a row of the table of modes. An open palette keeps its modes until it closes.
    /// </summary>
    /// <param name="mode">The row of <see cref="PaletteModes"/>.</param>
    /// <param name="provider">The provider of the mode.</param>
    /// <returns>The handle that takes the mode away again when it is disposed. The host does not dispose the provider.</returns>
    /// <exception cref="ArgumentException">
    /// The mode is not a row of the table, is reserved, or is taken, or the provider serves another mode.
    /// </exception>
    public IDisposable AddMode(PaletteMode mode, IQuickPickProvider provider)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        Registration registration = Add(mode, provider);

        Invalidate();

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

        // The user asks for a palette now, so a change that waited for the old one to close applies first.
        if (_isRebuildPending)
            Rebuild(force: true);

        Controller.Open(mode.Prefix + query);

        return true;
    }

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

        Invalidate();
    }

    // The library reads the modes once, so a changed set needs a new controller. The next use creates it, and an open palette is
    // left alone until it closes.
    private void Invalidate()
    {
        if (_controller is null)
            return;

        if (_controller.State.IsOpen)
        {
            _isRebuildPending = true;

            return;
        }

        Rebuild(force: false);
    }

    private void Rebuild(bool force)
    {
        if (_controller is not { } controller || (!force && controller.State.IsOpen))
            return;

        _isRebuildPending = false;
        _controller = null;
        controller.Changed -= HandleControllerStateChanged;
        controller.Dispose();

        ControllerChanged?.Invoke(this, EventArgs.Empty);
    }

    private void HandleControllerStateChanged(object? sender, EventArgs e)
    {
        if (!_isRebuildPending || sender is not QuickPickController { State.IsOpen: false })
            return;

        // The controller raises this from its own state change, so it is replaced after the change has been delivered.
        if (_controllerContext is { } context)
            context.Post(static state => ((PaletteHost)state!).RebuildWhenClosed(), this);
        else
            RebuildWhenClosed();
    }

    private void RebuildWhenClosed()
    {
        if (_isRebuildPending && !_isDisposed)
            Rebuild(force: false);
    }

    private QuickPickController CreateController()
    {
        QuickPickMode[] modes =
        [
            .. _registrations
                .OrderBy(registration => OrderOf(registration.Mode))
                .Select(registration => new QuickPickMode(registration.Provider, registration.Mode.Prefix))
        ];

        QuickPickControllerOptions controllerOptions = (_options.Controller ?? QuickPickControllerOptions.Default) with { EnableHelpMode = true };

        _controllerContext = SynchronizationContext.Current;

        var controller = new QuickPickController(modes, GetRecentStore(), controllerOptions, timeProvider: null, ReportFault);

        controller.Changed += HandleControllerStateChanged;

        return controller;
    }

    private static int OrderOf(PaletteMode mode)
    {
        for (int i = 0; i < PaletteModes.All.Count; i++)
        {
            if (PaletteModes.All[i] == mode)
                return i;
        }

        return int.MaxValue;
    }

    private CommandQuickPickProvider CreateCommandProvider()
        => new(
            _commands.Runner,
            new CommandQuickPickHooks
            {
                GetTitle = command => _options.Text?.GetTitle(command),
                GetCategory = command => _options.Text?.GetCategory(command),
                GetShortcutText = command => GetShortcutText?.Invoke(command.Id) is { Length: > 0 } text ? text : null
            },
            _options.Commands);

    private IQuickPickRecentStore GetRecentStore()
        => _options.RecentsPath is { } path ? _recentStore ??= JsonQuickPickRecentStore.Create(path) : _memoryRecents;

    private void ReportFault(Exception exception)
    {
        _logger.LogWarning(exception, "The command palette contained a failure.");
        _options.ReportFault?.Invoke(exception);
    }

    private sealed record Registration(PaletteMode Mode, IQuickPickProvider Provider);

    // Keeps the recents of a host that has no file, so a replaced controller starts from what the user used.
    private sealed class MemoryRecentStore : IQuickPickRecentStore
    {
        private IReadOnlyDictionary<string, IReadOnlyList<string>> _keysByPrefix = new Dictionary<string, IReadOnlyList<string>>();

        public Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> LoadAsync(CancellationToken cancellationToken)
            => Task.FromResult(_keysByPrefix);

        public Task<bool> SaveAsync(IReadOnlyDictionary<string, IReadOnlyList<string>> keysByPrefix)
        {
            _keysByPrefix = keysByPrefix;

            return Task.FromResult(true);
        }
    }

    private sealed class ModeHandle(PaletteHost host, Registration registration) : IDisposable
    {
        public void Dispose()
            => host.Remove(registration);
    }
}
