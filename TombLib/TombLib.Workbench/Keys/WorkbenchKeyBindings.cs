using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.Settings.KeyBindings;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Keys;

/// <summary>
/// Maps key strokes to the commands of the <see cref="CommandHost"/>: one catalog of default bindings, one persisted override
/// file, and two dispatcher tiers (editor, then global) that a window feeds with every key press.
/// </summary>
/// <remarks>
/// <para>
/// A tier consumes a stroke only for a command that can run, so an unavailable command lets the stroke fall through to the next
/// tier and, past the last one, to the control that has the focus. The editor tier answers every command while an editor has the
/// keyboard focus. The global tier answers the commands declared <see cref="KeyScope.Global"/> wherever the focus is.
/// </para>
/// <para>
/// Bindings by position (<see cref="KeyStrokeKind.Position"/>) read the keyboard layout through <see cref="ObserveLayout"/>; the
/// service starts on US QWERTY because it is created before any window exists.
/// </para>
/// <para>
/// A file the store cannot read, or one the service rejects, leaves the default bindings in force and the file untouched:
/// <see cref="RejectionReason"/> says why (the studio writes the sentence for the user, T3), and a rebinding is refused until the
/// user fixes the file.
/// </para>
/// <para>
/// One chord belongs to one command, in both tiers: there is a single catalog of the default bindings of the whole application, so
/// two declarations of the same chord, from any two contributors, make <see cref="CreateAsync(CommandHost, IEnumerable{WorkbenchKeyBinding}, string, IEditorFocusProbe, WorkbenchKeyBindingsOptions?, CancellationToken)"/>
/// throw an <see cref="ArgumentException"/> that names both commands. A key that means different things in different places (F2
/// for rename in the editor and in the explorer, Delete) is one command that dispatches by the focus
/// (<see cref="FocusDispatchedCommand"/>), or is left to the controls. The palette claims Ctrl+Shift+P, F1, Ctrl+P, Ctrl+G,
/// Ctrl+Shift+O and Ctrl+T (<see cref="Palette.PaletteCommands"/>), so go to line is <c>palette.line</c>.
/// </para>
/// </remarks>
public sealed partial class WorkbenchKeyBindings
{
    private readonly KeyBindingCatalog _catalog;
    private readonly KeyBindingService _service;
    private readonly KeyBindingDispatcherChain _chain;
    private readonly DesktopKeyDisplayTextFormatter _formatter;
    private readonly DeferredKeyLayoutSource _layout;
    private readonly JsonKeyBindingOverrideStore? _jsonStore;
    private readonly IReadOnlyDictionary<string, KeyScope> _scopes;

    private WorkbenchKeyBindings(
        KeyBindingCatalog catalog,
        KeyBindingService service,
        DesktopKeyDisplayTextFormatter formatter,
        DeferredKeyLayoutSource layout,
        KeyBindingDispatcherChain chain,
        JsonKeyBindingOverrideStore? jsonStore,
        IReadOnlyDictionary<string, KeyScope> scopes)
    {
        _scopes = scopes;
        _catalog = catalog;
        _service = service;
        _formatter = formatter;
        _layout = layout;
        _chain = chain;
        _jsonStore = jsonStore;

        Parser = formatter.Profile.CreateParser();
    }

    /// <summary>Gets the service that answers lookups and applies rebindings, which the shortcut editor of phase 8 drives.</summary>
    public KeyBindingService Service => _service;

    /// <summary>Gets the dispatcher chain (editor tier, then global tier) that a window feeds with every key press.</summary>
    public IKeyBindingDispatcher Dispatcher => _chain;

    /// <summary>Gets the parser that reads shortcut text as the user sees and types it, such as <c>Ctrl+/</c>.</summary>
    public KeyTextParser Parser { get; }

    /// <summary>Gets the default bindings of every declared command.</summary>
    public IReadOnlyList<KeyBindingDescriptor> Descriptors => _catalog.Descriptors;

    /// <summary>
    /// Gets where the keys of a command work: everywhere, or only while an editor has the keyboard focus.
    /// </summary>
    /// <param name="commandId">The command.</param>
    /// <returns>The scope the command was declared with, or <see cref="KeyScope.Global"/> for a command that is not declared.</returns>
    public KeyScope GetScope(string commandId)
        => _scopes.TryGetValue(commandId, out KeyScope scope) ? scope : KeyScope.Global;

    /// <summary>Gets a value that tells whether a chord is waiting for its next stroke.</summary>
    public bool HasPendingChord => _chain.HasPendingChord;

    /// <summary>Gets the strokes pressed so far of the pending chord, for a status-bar hint.</summary>
    public KeyChord PendingChord => _chain.PendingChord;

    /// <summary>Gets the dropped combination of the last chord that a wrong stroke ended.</summary>
    public KeyChord AbandonedChord => _chain.AbandonedChord;

    /// <summary>
    /// Gets why the override file was rejected, as the store or the service states it, or <see langword="null"/> while the file is in
    /// use. While it is set the default shortcuts apply and the file stays as it is; the studio words the notice for the user.
    /// </summary>
    public string? RejectionReason
        => _jsonStore?.RejectionReason;

    /// <summary>Raised after a rebinding, a reset or a layout change changed what a command shows as its shortcut.</summary>
    public event EventHandler<BindingsChangedEventArgs>? BindingsChanged
    {
        add => _service.BindingsChanged += value;
        remove => _service.BindingsChanged -= value;
    }

    /// <summary>
    /// Creates the key bindings over a JSON override file.
    /// </summary>
    /// <param name="host">The command host whose commands the keys run.</param>
    /// <param name="declarations">The key bindings of every command.</param>
    /// <param name="overridesPath">The full path of the override file; it is created on the first save.</param>
    /// <param name="editorFocus">Tells whether an editor has the keyboard focus, which opens the editor tier.</param>
    /// <param name="options">The dispatcher, display profile and logger, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The key bindings.</returns>
    /// <exception cref="ArgumentException">
    /// Two declarations claim one chord (the message names both commands and the chord), or a command is declared twice.
    /// </exception>
    public static async Task<WorkbenchKeyBindings> CreateAsync(
        CommandHost host,
        IEnumerable<WorkbenchKeyBinding> declarations,
        string overridesPath,
        IEditorFocusProbe editorFocus,
        WorkbenchKeyBindingsOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(overridesPath);

        JsonKeyBindingOverrideStore store = JsonKeyBindingOverrideStore.Create(overridesPath);

        return await CreateCoreAsync(host, declarations, store, store, editorFocus, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates the key bindings over any override store, such as an in-memory one.
    /// </summary>
    /// <param name="host">The command host whose commands the keys run.</param>
    /// <param name="declarations">The key bindings of every command.</param>
    /// <param name="store">The store that supplies the saved overrides and persists each change.</param>
    /// <param name="editorFocus">Tells whether an editor has the keyboard focus, which opens the editor tier.</param>
    /// <param name="options">The dispatcher, display profile and logger, or <see langword="null"/> for the defaults.</param>
    /// <param name="cancellationToken">Cancels the load.</param>
    /// <returns>The key bindings.</returns>
    /// <exception cref="ArgumentException">
    /// Two declarations claim one chord (the message names both commands and the chord), or a command is declared twice.
    /// </exception>
    public static async Task<WorkbenchKeyBindings> CreateAsync(
        CommandHost host,
        IEnumerable<WorkbenchKeyBinding> declarations,
        IKeyBindingOverrideStore store,
        IEditorFocusProbe editorFocus,
        WorkbenchKeyBindingsOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return await CreateCoreAsync(host, declarations, store, store as JsonKeyBindingOverrideStore, editorFocus, options, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Returns each command of the key bindings that the catalog does not hold, for a startup check or a test.
    /// </summary>
    /// <param name="catalog">The catalog of the host, once every contributor has registered.</param>
    /// <returns>The ids that bind a key to nothing.</returns>
    public IReadOnlyList<string> FindUnknownCommands(ICommandCatalog catalog)
        => _catalog.FindUnknownCommands(catalog.Descriptors.Select(static descriptor => descriptor.Id));

    /// <summary>
    /// Dispatches a key press through the editor tier and then the global tier.
    /// </summary>
    /// <param name="press">The press, which carries the character and the position of the key.</param>
    /// <returns>What the dispatcher did with the press.</returns>
    public KeyStrokeDispatchOutcome Dispatch(KeyPress press)
        => _chain.Dispatch(press, context: null);

    /// <summary>Abandons a chord in progress.</summary>
    public void CancelPendingChord()
        => _chain.CancelPendingChord();

    /// <summary>Gets the shortcut of a command as display text, or an empty string when it has none.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The text of the binding under the layout in use.</returns>
    public string GetDisplayText(string commandId)
        => _service.GetShortcutText(commandId);

    /// <summary>Gets the display text of one stroke under the layout in use, such as a stroke the shortcut editor recorded.</summary>
    /// <param name="stroke">The stroke.</param>
    /// <returns>The display text.</returns>
    public string GetDisplayText(KeyStroke stroke)
        => _formatter.GetDisplayText(stroke, _layout.Current);

    /// <summary>
    /// Starts reading the keyboard layout from a source, so the shortcut text names the key that a stroke by position finds on the
    /// layout in use.
    /// </summary>
    /// <param name="source">The source, such as the layout reader over the window that routes the key presses.</param>
    /// <returns>The handle that stops the reading and returns the service to US QWERTY.</returns>
    public IDisposable ObserveLayout(IKeyLayoutSource source)
        => _layout.Observe(source);

    private static async Task<WorkbenchKeyBindings> CreateCoreAsync(
        CommandHost host,
        IEnumerable<WorkbenchKeyBinding> declarations,
        IKeyBindingOverrideStore store,
        JsonKeyBindingOverrideStore? jsonStore,
        IEditorFocusProbe editorFocus,
        WorkbenchKeyBindingsOptions? options,
        CancellationToken cancellationToken)
    {
        options ??= new WorkbenchKeyBindingsOptions();

        WorkbenchKeyBinding[] bindings = [.. declarations];

        ThrowForSharedChords(bindings);

        HashSet<string> globalCommands = [.. bindings.Where(static binding => binding.Scope is KeyScope.Global).Select(static binding => binding.CommandId)];
        var catalog = new KeyBindingCatalog([.. bindings.Select(static binding => binding.ToDescriptor())]);

        var layout = new DeferredKeyLayoutSource();
        var formatter = new DesktopKeyDisplayTextFormatter(options.DisplayProfile ?? KeyDisplayProfile.ForCurrentPlatform);

        var serviceOptions = new KeyBindingServiceOptions
        {
            DisplayTextFormatter = formatter,
            Dispatcher = options.Dispatcher,
            LayoutSource = layout
        };

        KeyBindingService service = await CreateServiceAsync(catalog, store, jsonStore, serviceOptions, options.Logger, cancellationToken).ConfigureAwait(false);

        // A tier consumes a stroke only for the commands that can run, which the dispatcher also asks for the first stroke of a chord.
        var chain = new KeyBindingDispatcherChain(
        [
            new KeyBindingDispatcher(service, new KeyBindingDispatcherHooks(commandId => editorFocus.IsEditorFocused && host.CanRun(commandId), host.Start)),
            new KeyBindingDispatcher(service, new KeyBindingDispatcherHooks(commandId => globalCommands.Contains(commandId) && host.CanRun(commandId), host.Start))
        ]);

        return new WorkbenchKeyBindings(catalog, service, formatter, layout, chain, jsonStore, bindings.ToDictionary(static binding => binding.CommandId, static binding => binding.Scope, StringComparer.Ordinal));
    }

    // A file the store cannot read or the service rejects, such as one of another schema version or with two commands on one chord,
    // leaves the catalog defaults in force. The store then refuses every save, so the file stays as the user wrote it.
    private static async Task<KeyBindingService> CreateServiceAsync(
        KeyBindingCatalog catalog,
        IKeyBindingOverrideStore store,
        JsonKeyBindingOverrideStore? jsonStore,
        KeyBindingServiceOptions serviceOptions,
        ILogger? logger,
        CancellationToken cancellationToken)
    {
        try
        {
            return await KeyBindingService.CreateAsync(catalog, store, serviceOptions, logger, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (jsonStore is not null && exception is InvalidDataException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            if (logger is not null)
                LogOverridesRejected(logger, exception);

            jsonStore.Reject(exception.Message);

            return await KeyBindingService.CreateAsync(catalog, store, serviceOptions, logger, cancellationToken).ConfigureAwait(false);
        }
    }

    // The library rejects a chord that two commands claim too, but its message names no command, and with a dozen slices that is the
    // first thing to ask. The check here covers the same spelling; a claim that only the layout pairing finds is left to the library.
    private static void ThrowForSharedChords(WorkbenchKeyBinding[] bindings)
    {
        var owners = new Dictionary<KeyChord, string>();

        foreach (WorkbenchKeyBinding binding in bindings)
        {
            foreach (KeyChord chord in binding.DefaultBindings)
            {
                if (!owners.TryAdd(chord, binding.CommandId) && owners[chord] != binding.CommandId)
                    throw new ArgumentException($"The commands '{owners[chord]}' and '{binding.CommandId}' both claim the chord {chord}. One chord belongs to one command.", nameof(bindings));
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The key bindings file was rejected, so the default key bindings apply.")]
    private static partial void LogOverridesRejected(ILogger logger, Exception exception);

    // The service takes its layout source when it is created, and the window that the source observes is created later.
    private sealed class DeferredKeyLayoutSource : IKeyLayoutSource
    {
        private volatile IKeyLayoutSource? _source;

        public event EventHandler? Changed;

        public KeyLayout Current => _source?.Current ?? KeyLayout.UsQwerty;

        internal IDisposable Observe(IKeyLayoutSource source)
        {
            void Forward(object? sender, EventArgs e)
                => Changed?.Invoke(this, EventArgs.Empty);

            source.Changed += Forward;
            _source = source;

            // The text that the service built so far names the keys of US QWERTY.
            Changed?.Invoke(this, EventArgs.Empty);

            return new Observation(this, source, Forward);
        }

        private void Stop(IKeyLayoutSource source, EventHandler forward)
        {
            source.Changed -= forward;

            if (ReferenceEquals(_source, source))
            {
                _source = null;
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        private sealed class Observation(DeferredKeyLayoutSource owner, IKeyLayoutSource source, EventHandler forward) : IDisposable
        {
            private bool _isDisposed;

            public void Dispose()
            {
                if (_isDisposed)
                    return;

                _isDisposed = true;
                owner.Stop(source, forward);
            }
        }
    }
}
