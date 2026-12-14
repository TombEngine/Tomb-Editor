#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;
using WadTool.Settings;

namespace WadTool.Agent;

/// <summary>
/// Runs the agent bridge as the settings say: it is off until the user turns it on in Options, and the choice takes effect at once, in either direction.
/// </summary>
/// <remarks>
/// <para>
/// The bridge is off by default and registering it starts nothing. <see cref="Start"/> applies the setting once at startup and then follows the setting: the controller acts only
/// when <see cref="WadToolSettings.AgentBridgeEnabled"/> changes, and not for the other changes of the settings (a file that was opened, a theme, the place of the window), which
/// the settings store reports the same way. A start that fails (the name is in use by another instance) is therefore tried once per choice of the user and not at every write.
/// </para>
/// <para>
/// The changes are applied one after the other on the UI thread. A start waits for the stop that is still closing the pipe, so the bridge never refuses a restart with a
/// <see cref="AgentBridgeStartOutcome.StillStopping"/>. A failure is shown to the user only when the user asked for the start (the check box); at startup it is logged.
/// </para>
/// <para>
/// The question that asks the user before an agent runs a command speaks the language of the program, and follows a change of the language. <c>ILocalizationService</c> has no change
/// event, so the controller listens to <c>AppLocalization</c>, which is where the service reads its texts from; the application has created that instance before any text is asked for.
/// </para>
/// </remarks>
public sealed class WadToolAgentController : IDisposable
{
    // The watcher is made again after an error, a few times close together: a share that keeps failing would otherwise make and log it in a loop. Errors that are further apart than the
    // window count as a new start.
    private const int MaxWatcherRestarts = 5;
    private const long WatcherRestartWindowMilliseconds = 5 * 60 * 1000;

    /// <summary>The text that tells an agent what the tools cannot say: what the program is and how to change the catalog.</summary>
    internal const string Instructions =
        "This is WadTool, the editor of the object wads (moveables, statics and sprite sequences) of levels of the classic games. Call wad.info to see the open wads and objects.list to see the objects of one: "
        + "kind, slot (type id) and name. You change the destination wad only, and you name the objects by kind and slot; what the user has selected in the trees is not part of your commands. "
        + "The commands convert the lighting or the texture mapping of objects, consolidate their textures, remove objects and move an object to a free slot. Every change you make is an undo step "
        + "of the user, labeled with the word Agent, who can take it back; you cannot undo yourself. Commands that open a dialog or an editor are not available to you, and while the user runs a "
        + "command or has a window open your changes are refused: try again later. A NotFound for wad.info or objects.list, or a refusal that says the application could not ask for approval, can mean that agent access is off at the moment: try again later. "
        + "Only the commands that the user allowed are listed.";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly AgentBridgeHost _bridge;
    private readonly IWadToolSettingsStore _settings;
    private readonly IMessageService _messages;
    private readonly IAgentApprovalPrompt _prompt;
    private readonly ILocalizationService _text;
    private readonly IUiDispatcher _dispatcher;
    private readonly AgentBridgeUserRequest _request;
    private readonly WadToolAgentSwitch _switch;

    private FileSystemWatcher? _watcher;
    private int _watcherRestarts;
    private long _lastWatcherRestart;
    private int _verifyPosted;
    private Task _pending = Task.CompletedTask;
    private bool _isStarted;
    private bool _appliedEnabled;

    /// <summary>
    /// Initializes a new instance of the <see cref="WadToolAgentController"/> class.
    /// </summary>
    /// <param name="bridge">The bridge host, which is off.</param>
    /// <param name="settings">The settings that hold <see cref="WadToolSettings.AgentBridgeEnabled"/>.</param>
    /// <param name="messages">Tells the user when the bridge could not start.</param>
    /// <param name="prompt">The question that asks the user before an agent runs a command.</param>
    /// <param name="text">The texts.</param>
    /// <param name="dispatcher">The UI dispatcher, which the changes are applied on.</param>
    /// <param name="request">Tells which writes of the settings are the user's request in Options.</param>
    /// <param name="agentSwitch">Reads the switch of the settings file, which is the one that counts when several windows are open.</param>
    public WadToolAgentController(
        AgentBridgeHost bridge,
        IWadToolSettingsStore settings,
        IMessageService messages,
        IAgentApprovalPrompt prompt,
        ILocalizationService text,
        IUiDispatcher dispatcher,
        AgentBridgeUserRequest request,
        WadToolAgentSwitch agentSwitch)
    {
        _switch = agentSwitch;
        _bridge = bridge;
        _settings = settings;
        _messages = messages;
        _prompt = prompt;
        _text = text;
        _dispatcher = dispatcher;
        _request = request;
    }

    /// <summary>Gets the bridge host, for the tests.</summary>
    public AgentBridgeHost Bridge => _bridge;

    /// <summary>Gets a task that ends when the changes that were asked for so far are applied, for the tests.</summary>
    public Task WhenIdle => _pending;

    /// <summary>Applies the setting and follows its changes from now on.</summary>
    public void Start()
    {
        if (_isStarted)
            return;

        _isStarted = true;
        _appliedEnabled = _settings.Current.AgentBridgeEnabled;

        UpdateApprovalTexts();

        _settings.Changed += HandleSettingsChanged;
        AppLocalization.Instance.PropertyChanged += HandleLanguageChanged;

        Enqueue(_appliedEnabled, userAsked: false);
        WatchSettingsFile();
    }

    /// <summary>
    /// Tells the controller that the main window was activated: a window that should serve and does not (the window that served has closed, and this one found the name in use at
    /// startup) tries again, quietly. A failed retry is logged and shown to nobody (DECISIONS-SUITE G.26).
    /// </summary>
    public void NotifyActivated()
    {
        if (!_isStarted || !_appliedEnabled || _bridge.IsRunning || !_pending.IsCompleted || _switch.Follow() is PersistedSwitch.Off)
            return;

        _pending = ApplyAsync(_pending, enabled: true, userAsked: false, quiet: true);
    }

    /// <summary>Stops following the settings, waits for the changes that are still being applied, and stops the bridge.</summary>
    /// <returns>A task that ends when the pipe is closed.</returns>
    /// <remarks>
    /// A change that is queued behind a stop in flight finds the controller detached when its turn comes, and does not start the bridge again, so the pipe ends closed.
    /// </remarks>
    public async Task StopAsync()
    {
        Detach();

        await _pending.ConfigureAwait(true);
        await _bridge.StopAsync().ConfigureAwait(true);
    }

    /// <inheritdoc />
    public void Dispose()
        => Detach();

    private void Detach()
    {
        _watcher?.Dispose();
        _watcher = null;

        _settings.Changed -= HandleSettingsChanged;
        AppLocalization.Instance.PropertyChanged -= HandleLanguageChanged;
        _isStarted = false;
    }

    // The settings store raises the event on the thread of the write, so the scope of the Options window is read here, before the change is marshaled.
    private void HandleSettingsChanged(object? sender, EventArgs e)
    {
        bool userAsked = _request.IsActive;

        if (_dispatcher.CheckAccess())
            ApplyChange(userAsked);
        else
            _dispatcher.Post(() => ApplyChange(userAsked));
    }

    // Only a change of the choice counts; the store reports every write. Only the user's request in Options is a start that is shown when it fails: the same change that came
    // from elsewhere (the file of another instance, merged in) is logged.
    private void ApplyChange(bool userAsked)
    {
        bool enabled = _settings.Current.AgentBridgeEnabled;

        if (!_isStarted || enabled == _appliedEnabled)
            return;

        _appliedEnabled = enabled;

        Enqueue(enabled, userAsked);
    }

    private void HandleLanguageChanged(object? sender, EventArgs e)
        => UpdateApprovalTexts();

    private void UpdateApprovalTexts()
    {
        if (_prompt is AgentApprovalPrompt approval)
            approval.Texts = CreateApprovalTexts();
    }

    // The steps run one after the other. The first one runs at once when nothing is pending, so a change on the UI thread has taken effect when the settings call returns. A step
    // never pumps messages (the box for a failed start is posted, not shown inside the step), so no other step can be queued while one runs, and the chain stays in order.
    private void Enqueue(bool enabled, bool userAsked)
        => _pending = ApplyAsync(_pending, enabled, userAsked, quiet: false);

    // Another window that turns the bridge off writes the file, and this window learns of it without waiting for an agent call: the file is read again on the UI thread.
    private void WatchSettingsFile()
    {
        if (!_switch.WatchesFile || _settings.FilePath is not { } path || Path.GetDirectoryName(path) is not { Length: > 0 } folder)
            return;

        _watcher?.Dispose();
        _watcher = null;

        if (!Directory.Exists(folder))
        {
            s_logger.Warn("The folder of the settings file {0} does not exist, so it is not watched; the switch of the agent bridge is read at the next call of an agent.", folder);

            return;
        }

        try
        {
            _watcher = new FileSystemWatcher(folder, Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                EnableRaisingEvents = true
            };

            _watcher.Changed += HandleFileChanged;
            _watcher.Created += HandleFileChanged;
            _watcher.Renamed += HandleFileChanged;
            _watcher.Error += HandleWatcherError;
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The settings file of the agent bridge cannot be watched; the switch is read at the next call of an agent.");
        }
    }

    // A buffer overflow or a removed folder ends the watching silently: it is logged, the watcher is made again, and the read of the file in between is the one of the next call of an agent.
    private void HandleWatcherError(object sender, ErrorEventArgs e)
    {
        s_logger.Warn(e.GetException(), "The watcher of the settings file failed.");

        _dispatcher.Post(() =>
        {
            if (!_isStarted)
                return;

            long now = Environment.TickCount64;

            if (now - _lastWatcherRestart > WatcherRestartWindowMilliseconds)
                _watcherRestarts = 0;

            _lastWatcherRestart = now;

            if (++_watcherRestarts > MaxWatcherRestarts)
            {
                s_logger.Warn("The watcher of the settings file failed {0} times close together and is not started again; the switch is read at the next call of an agent.", MaxWatcherRestarts);
                _watcher?.Dispose();
                _watcher = null;

                return;
            }

            WatchSettingsFile();

            // The events that were lost while the watcher was down are not coming: the file is read once now.
            if (_bridge.IsRunning)
                _ = _switch.Follow();
        });
    }

    private void HandleFileChanged(object sender, FileSystemEventArgs e)
    {
        // One read answers the events that come together (the atomic write makes several). An event shows that the watcher works again.
        _ = Interlocked.Exchange(ref _watcherRestarts, 0);

        if (Interlocked.Exchange(ref _verifyPosted, 1) == 0)
        {
            _dispatcher.Post(() =>
            {
                _ = Interlocked.Exchange(ref _verifyPosted, 0);

                if (_isStarted && _bridge.IsRunning)
                    _ = _switch.Follow();
            });
        }
    }

    private async Task ApplyAsync(Task previous, bool enabled, bool userAsked, bool quiet)
    {
        try
        {
            await previous.ConfigureAwait(true);

            if (!enabled)
            {
                await _bridge.StopAsync().ConfigureAwait(true);

                return;
            }

            if (_bridge.IsRunning)
                return;

            // The pipe of an earlier stop may still be closing; the start waits for it.
            await _bridge.StopAsync().ConfigureAwait(true);

            // The controller may have been shut down while the stop was closing the pipe; then nothing starts again.
            if (!_isStarted)
                return;

            // The pipe opens only when the file on the disk says on as well (DECISIONS-SUITE G.32): after a write that failed, or while the file is locked, nothing serves; the activation of the
            // window tries again.
            if (!_switch.IsAllowed())
            {
                s_logger.Info("The agent bridge is not started: the settings file does not say on, or cannot be read now.");

                return;
            }

            Report(_bridge.Start(), userAsked, quiet);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Warn(exception, "The agent bridge could not be switched.");
        }
    }

    private void Report(AgentBridgeStartResult result, bool userAsked, bool quiet)
    {
        if (result.IsRunning)
        {
            s_logger.Info("The agent bridge is on.");

            return;
        }

        if (quiet)
        {
            s_logger.Debug("The agent bridge did not start again: {0} {1}", result.Outcome, result.Message);

            return;
        }

        s_logger.Warn("The agent bridge did not start: {0} {1}", result.Outcome, result.Message);

        if (userAsked)
            _dispatcher.Post(() => _messages.ShowError(Describe(result), _text["~WadToolCommands.AgentStartFailedCaption"]));
    }

    private string Describe(AgentBridgeStartResult result)
        => result.Outcome switch
        {
            AgentBridgeStartOutcome.NameInUse => _text["~WadToolCommands.AgentNameInUse"],
            AgentBridgeStartOutcome.NoUiDispatcher or AgentBridgeStartOutcome.NoApprovalPrompt => _text["~WadToolCommands.AgentNotReady"],
            _ => _text.Format("~WadToolCommands.AgentStartFailed", result.Message ?? result.Outcome.ToString())
        };

    private AgentApprovalTexts CreateApprovalTexts()
        => new()
        {
            Caption = _text["~WadToolCommands.AgentApprovalCaption"],
            AllowOnce = _text["~WadToolCommands.AgentApprovalAllowOnce"],
            AllowForSession = _text["~WadToolCommands.AgentApprovalAllowForSession"],
            Refuse = _text["~WadToolCommands.AgentApprovalRefuse"],
            FormatMessage = FormatApproval
        };

    private string FormatApproval(AgentApprovalRequest request)
    {
        var text = new StringBuilder();

        _ = text.AppendLine(_text["~WadToolCommands.AgentApprovalIntro"]).AppendLine();
        _ = text.AppendLine(_text.Format("~WadToolCommands.AgentApprovalCommand", request.Title, request.CommandId));

        if (!string.IsNullOrWhiteSpace(request.Description))
            _ = text.AppendLine(_text.Format("~WadToolCommands.AgentApprovalWhatItDoes", request.Description));

        if (request.ArgumentsText is { } arguments)
            _ = text.AppendLine(_text.Format("~WadToolCommands.AgentApprovalArguments", arguments));

        return text.AppendLine().Append(_text.Format("~WadToolCommands.AgentApprovalClaim", request.ClientName)).ToString();
    }
}
