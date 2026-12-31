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
/// file, and three dispatcher tiers (editor, outside text, then global) that a window feeds with every key press.
/// </summary>
/// <remarks>
/// <para>
/// A tier consumes a stroke only for a command that can run, so an unavailable command lets the stroke fall through to the next
/// tier and, past the last one, to the control that has the focus. The editor tier answers every command while an editor has the
/// keyboard focus. The next one answers the commands declared <see cref="KeyScope.OutsideText"/> while the focus is not in a text. The global tier answers the commands declared <see cref="KeyScope.Global"/> wherever the focus is.
/// </para>
/// <para>
/// Bindings by position (<see cref="KeyStrokeKind.Position"/>) read the keyboard layout through <see cref="ObserveLayout"/>; the
/// service starts on US QWERTY because it is created before any window exists.
/// </para>
/// <para>
/// A file the service rejects (one of another schema version, or with two commands on one chord), or one that is not valid JSON, leaves
/// the default bindings in force and the file untouched: <see cref="RejectionReason"/> says why (the studio writes the sentence for
/// the user), and a rebinding is refused until the user fixes the file. A file that cannot be opened now (in use, access denied)
/// leaves the default bindings in force too, but the store is not rejected by the host: <see cref="RejectionReason"/> names the I/O
/// error and a rebinding is refused only until a load reads the file (<see cref="KeyBindingService.ReloadAsync"/>), which clears
/// the reason, and then it is saved.
/// </para>
/// <para>
/// One chord belongs to one command, in all tiers: there is a single catalog of the default bindings of the whole application, so
/// two declarations of the same chord, from any two contributors, make <see cref="CreateAsync(CommandHost, IEnumerable{WorkbenchKeyBinding}, string, IEditorFocusProbe, WorkbenchKeyBindingsOptions?, CancellationToken)"/>
/// throw an <see cref="ArgumentException"/> that names both commands. A key that means different things in different places (F2
/// for rename in the editor and in the explorer, Delete) is one command that dispatches by the focus
/// (<see cref="FocusDispatchedCommand"/>), or is left to the controls. The palette claims Ctrl+Shift+P, Ctrl+P, Ctrl+G,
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
    private readonly IKeyBindingOverrideStore _store;
    private readonly RejectionState _rejection;
    private readonly ServiceRefusalLog _serviceLog;
    private readonly IReadOnlyDictionary<string, KeyScope> _scopes;
    private readonly SemaphoreSlim _fileGate = new(1, 1);
    private readonly object _reloadSync = new();

    private Task<KeyBindingOutcome>? _lastReload;
    private bool _lastReloadStarted;

    private WorkbenchKeyBindings(
        KeyBindingCatalog catalog,
        KeyBindingService service,
        DesktopKeyDisplayTextFormatter formatter,
        DeferredKeyLayoutSource layout,
        KeyBindingDispatcherChain chain,
        JsonKeyBindingOverrideStore? jsonStore,
        IKeyBindingOverrideStore store,
        RejectionState rejection,
        ServiceRefusalLog serviceLog,
        IReadOnlyDictionary<string, KeyScope> scopes)
    {
        _store = store;
        _rejection = rejection;
        _serviceLog = serviceLog;
        _scopes = scopes;
        _catalog = catalog;
        _service = service;
        _formatter = formatter;
        _layout = layout;
        _chain = chain;
        _jsonStore = jsonStore;

        Parser = formatter.Profile.CreateParser();
    }

    /// <summary>
    /// Gets the service for lookups only: <see cref="KeyBindingService.GetBindings"/>, <see cref="KeyBindingService.ValidateDetailed"/>, the shortcut text and the like. Every apply, reset and reload goes through
    /// <see cref="ApplyAsync"/>, <see cref="ResetAsync"/>, <see cref="ResetAllAsync"/> and <see cref="ReloadAsync"/> of this object, which are serialized; a call of the same name on the service itself bypasses that and can
    /// write over a file that a reload has read and that is not judged yet. (The Toolkit has no read-only interface with these lookups to expose instead.)
    /// </summary>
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
        => _jsonStore?.RejectionReason ?? (_store as IKeyBindingStoreRejection)?.RejectionReason ?? _rejection.Own;

    /// <summary>
    /// Reads the overrides from the store again and applies them, as <see cref="KeyBindingService.ReloadAsync"/> does, and keeps <see cref="RejectionReason"/> right: a file that the service
    /// refuses now is marked refused, with the reason that the service gives, so no save writes over it, and a file that the service accepts lifts the mark again.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait of this call; the reload itself, which other calls may share, is not canceled by it.</param>
    /// <returns>What the reload did: <see cref="KeyBindingOutcome.Succeeded"/>, <see cref="KeyBindingOutcome.InvalidOverrides"/> when the file cannot be applied (the keys in force stay), or <see cref="KeyBindingOutcome.Canceled"/> when the token was canceled while waiting.</returns>
    /// <remarks>
    /// <para>
    /// A reload and a save of this object (<see cref="ApplyAsync"/>, <see cref="ResetAsync"/>, <see cref="ResetAllAsync"/>) run one at a time, the reload together with its verdict, so a save never meets a file that a reload has read and
    /// that is not judged yet. That guarantee is this object's, not the store's. A reload that is asked for while another one runs waits for it and runs once more; every call that asks for a reload while one waits joins that one,
    /// so there is never more than one waiting. A queued reload is not tied to the token of any caller: each caller cancels only its own wait.
    /// </para>
    /// <para>
    /// The store of the Toolkit over a file (<see cref="CreateAsync(CommandHost, IEnumerable{WorkbenchKeyBinding}, string, IEditorFocusProbe, WorkbenchKeyBindingsOptions?, CancellationToken)"/>) that refused the file keeps refusing it for
    /// the life of the store and reads it as an empty document from then on, so a reload of it changes nothing and reports <see cref="KeyBindingOutcome.InvalidOverrides"/> until the program starts again.
    /// A store that implements <see cref="IKeyBindingStoreRejection"/> is marked refused for as long as a reload does not read a file that the service accepts. A reload that ends with no verdict (an
    /// exception, also one that a handler of the change threw after the file was applied) leaves the refusal in force as it was; the next reload judges the file again.
    /// </para>
    /// </remarks>
    public async Task<KeyBindingOutcome> ReloadAsync(CancellationToken cancellationToken = default)
    {
        Task<KeyBindingOutcome> reload = GetOrQueueReload();

        try
        {
            return await reload.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested && exception.CancellationToken == cancellationToken)
        {
            // The token of the exception tells this caller's cancel from a reload that ended canceled itself, also when the reload completes in between.
            return KeyBindingOutcome.Canceled;
        }
    }

    private Task<KeyBindingOutcome> GetOrQueueReload()
    {
        lock (_reloadSync)
        {
            // A reload that has not started yet reads the file after this call, so it serves this call too.
            if (_lastReload is { } waiting && !_lastReloadStarted)
                return waiting;

            _lastReloadStarted = false;

            // The task is published here, before its body runs (it yields first), so nothing that runs inside a reload can start one that is not tracked.
            Task<KeyBindingOutcome> reload = ReloadAfterAsync(_lastReload);

            _lastReload = reload;

            return reload;
        }
    }

    /// <summary>
    /// Gives a command keys and writes the file, one at a time with the reloads and the other saves of this object.
    /// </summary>
    /// <param name="commandId">The id of the command to rebind.</param>
    /// <param name="chords">The keys to store for the command.</param>
    /// <param name="conflictPolicy">What to do with a command that has one of the keys.</param>
    /// <param name="cancellationToken">Cancels the wait for the turn and the save.</param>
    /// <returns>The outcome of <see cref="KeyBindingService.ApplyAsync"/>, or <see cref="KeyBindingOutcome.Canceled"/> when the token was canceled while waiting.</returns>
    public Task<KeyBindingOutcome> ApplyAsync(string commandId, IReadOnlyList<KeyChord> chords, KeyBindingConflictPolicy conflictPolicy, CancellationToken cancellationToken = default)
        => SaveAsync(() => _service.ApplyAsync(commandId, chords, conflictPolicy, cancellationToken), cancellationToken);

    /// <summary>
    /// Gives a command its default keys back and writes the file, one at a time with the reloads and the other saves of this object.
    /// </summary>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="cancellationToken">Cancels the wait for the turn and the save.</param>
    /// <returns>The outcome of <see cref="KeyBindingService.ResetAsync"/>, or <see cref="KeyBindingOutcome.Canceled"/> when the token was canceled while waiting.</returns>
    public Task<KeyBindingOutcome> ResetAsync(string commandId, CancellationToken cancellationToken = default)
        => SaveAsync(() => _service.ResetAsync(commandId, cancellationToken), cancellationToken);

    /// <summary>
    /// Gives every command its default keys back and writes the file, one at a time with the reloads and the other saves of this object.
    /// </summary>
    /// <param name="cancellationToken">Cancels the wait for the turn and the save.</param>
    /// <returns>The outcome of <see cref="KeyBindingService.ResetAllAsync"/>, or <see cref="KeyBindingOutcome.Canceled"/> when the token was canceled while waiting.</returns>
    public Task<KeyBindingOutcome> ResetAllAsync(CancellationToken cancellationToken = default)
        => SaveAsync(() => _service.ResetAllAsync(cancellationToken), cancellationToken);

    private async Task<KeyBindingOutcome> SaveAsync(Func<Task<KeyBindingOutcome>> save, CancellationToken cancellationToken)
    {
        // The turn is taken before the service is entered and never inside a callback of the store: the service takes its own gate inside, and the other order would wait for each other.
        if (!await TakeTurnAsync(cancellationToken).ConfigureAwait(false))
            return KeyBindingOutcome.Canceled;

        try
        {
            return await save().ConfigureAwait(false);
        }
        finally
        {
            _ = _fileGate.Release();
        }
    }

    private async Task<bool> TakeTurnAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _fileGate.WaitAsync(cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task<KeyBindingOutcome> ReloadAfterAsync(Task<KeyBindingOutcome>? previous)
    {
        await Task.Yield();

        if (previous is not null)
        {
            // The reload that runs ends first, however it ends; its caller has its outcome or exception.
            try
            {
                _ = await previous.ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // Not this call's failure.
            }
        }

        lock (_reloadSync)
            _lastReloadStarted = true;

        await _fileGate.WaitAsync().ConfigureAwait(false);

        try
        {
            return await ReloadAndJudgeAsync().ConfigureAwait(false);
        }
        finally
        {
            _ = _fileGate.Release();
        }
    }

    private async Task<KeyBindingOutcome> ReloadAndJudgeAsync()
    {
        // Only a refusal that this wrapper recorded sticks: the reason of the store of the Toolkit is also set by a file that could not be opened at one moment, and that must not outlive a read.
        if (_rejection.JsonStoreRejected)
            return KeyBindingOutcome.InvalidOverrides;

        _serviceLog.Clear();

        KeyBindingOutcome outcome = await _service.ReloadAsync(CancellationToken.None).ConfigureAwait(false);

        if (outcome is KeyBindingOutcome.InvalidOverrides)
        {
            // The service says why in the warning that it logs for the refusal, in the form that the start gives it.
            string reason = _serviceLog.LastReason ?? "The file holds keys that cannot be applied.";

            if (_jsonStore is not null)
            {
                _jsonStore.Reject(reason);
                _rejection.JsonStoreRejected = true;
            }
            else if (_store is IKeyBindingStoreRejection rejectable)
            {
                rejectable.Reject(reason);
            }
            else
            {
                _rejection.Own = reason;
            }
        }
        else if (outcome is KeyBindingOutcome.Succeeded)
        {
            (_store as IKeyBindingStoreRejection)?.LiftRejection();
            _rejection.Own = null;
        }

        return outcome;
    }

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
        => _layout.Attach(source);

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
        var rejection = new RejectionState();
        var serviceLog = new ServiceRefusalLog(options.Logger);

        WorkbenchKeyBinding[] bindings = [.. declarations];

        var keyRules = bindings
            .Where(static binding => binding.AreKeysAvailable is not null)
            .ToDictionary(static binding => binding.CommandId, static binding => binding.AreKeysAvailable!, StringComparer.Ordinal);
        HashSet<string> globalCommands = [.. bindings.Where(static binding => binding.Scope is KeyScope.Global).Select(static binding => binding.CommandId)];
        HashSet<string> outsideTextCommands = [.. bindings.Where(static binding => binding.Scope is KeyScope.OutsideText).Select(static binding => binding.CommandId)];
        var catalog = new KeyBindingCatalog([.. bindings.Select(static binding => binding.ToDescriptor())]);

        // The service takes its layout source when it is created, and the window that the source observes is created later.
        var layout = new DeferredKeyLayoutSource(options.Logger is { } layoutLogger ? exception => LogLayoutHandlerFailed(layoutLogger, exception) : null);
        var formatter = new DesktopKeyDisplayTextFormatter(options.DisplayProfile ?? KeyDisplayProfile.ForCurrentPlatform);

        var serviceOptions = new KeyBindingServiceOptions
        {
            DisplayTextFormatter = formatter,
            Dispatcher = options.Dispatcher,
            LayoutSource = layout
        };

        KeyBindingService service = await CreateServiceAsync(catalog, store, jsonStore, serviceOptions, serviceLog, rejection, cancellationToken).ConfigureAwait(false);

        // A tier consumes a stroke only for the commands that can run, which the dispatcher also asks for the first stroke of a chord.
        var chain = new KeyBindingDispatcherChain(
        [
            new KeyBindingDispatcher(service, new KeyBindingDispatcherHooks(commandId => editorFocus.IsEditorFocused && CanRun(commandId), host.Start)),
            new KeyBindingDispatcher(service, new KeyBindingDispatcherHooks(commandId => outsideTextCommands.Contains(commandId) && !editorFocus.IsTextFocused && CanRun(commandId), host.Start)),
            new KeyBindingDispatcher(service, new KeyBindingDispatcherHooks(commandId => globalCommands.Contains(commandId) && CanRun(commandId), host.Start))
        ]);

        return new WorkbenchKeyBindings(catalog, service, formatter, layout, chain, jsonStore, store, rejection, serviceLog, bindings.ToDictionary(static binding => binding.CommandId, static binding => binding.Scope, StringComparer.Ordinal));

        bool CanRun(string commandId)
            => (!keyRules.TryGetValue(commandId, out Func<bool>? areKeysAvailable) || areKeysAvailable()) && host.CanRun(commandId);
    }

    // A file the service rejects, such as one of another schema version or with two commands on one chord, or that is not valid JSON, leaves
    // the catalog defaults in force, for every store. A store that can be rejected refuses every save then, so the file stays as the user wrote it. A file that
    // cannot be opened now is no refused document: the defaults apply over an empty document, the store is not rejected, and it refuses
    // the saves only until a load reads the file (the I/O error of a transient lock does not outlive it).
    private static async Task<KeyBindingService> CreateServiceAsync(
        KeyBindingCatalog catalog,
        IKeyBindingOverrideStore store,
        JsonKeyBindingOverrideStore? jsonStore,
        KeyBindingServiceOptions serviceOptions,
        ILogger? logger,
        RejectionState rejection,
        CancellationToken cancellationToken)
    {
        try
        {
            return await KeyBindingService.CreateAsync(catalog, store, serviceOptions, logger, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidDataException exception) when (jsonStore is not null)
        {
            if (logger is not null)
                LogOverridesRejected(logger, exception);

            jsonStore.Reject(exception.Message);
            rejection.JsonStoreRejected = true;

            return await KeyBindingService.CreateAsync(catalog, store, serviceOptions, logger, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidDataException exception)
        {
            // Any other store: the service refuses the document (a key that two commands claim, a version that it does not read), so the defaults apply over an empty one. A store that can
            // refuse its saves is told, so the file is left as it is; the reason is shown either way.
            if (logger is not null)
                LogOverridesRejected(logger, exception);

            if (store is IKeyBindingStoreRejection rejectable)
                rejectable.Reject(exception.Message);
            else
                rejection.Own = exception.Message;

            return KeyBindingService.Create(catalog, store, new KeyBindingOverrides(), serviceOptions, logger);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (logger is not null)
                LogOverridesUnreadable(logger, exception);

            return KeyBindingService.Create(catalog, store, new KeyBindingOverrides(), serviceOptions, logger);
        }
    }

    // What the wrapper itself recorded about a file that the service refused: the reason for a store that cannot hold one, and whether the store of the Toolkit was told to reject (which it never forgets).
    private sealed class RejectionState
    {
        public string? Own { get; set; }

        public bool JsonStoreRejected { get; set; }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The key bindings file was rejected, so the default key bindings apply.")]
    private static partial void LogOverridesRejected(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The key bindings file cannot be read now, so the default key bindings apply until it can be.")]
    private static partial void LogOverridesUnreadable(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A handler of the keyboard layout change failed.")]
    private static partial void LogLayoutHandlerFailed(ILogger logger, Exception exception);
}
