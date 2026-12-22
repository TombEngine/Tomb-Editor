using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.AgentBridge;

/// <summary>
/// Runs the agent bridge of one tool as the suite settings file of the agents says: the bridge serves while the master switch of the tool is on, an agent reaches every
/// command that the tool lists, the mode of the tool decides which calls ask the user (<see cref="AgentToolSwitch.RunsWithoutAsking"/>), and the approval question speaks the
/// language of the program.
/// </summary>
/// <remarks>
/// <para>
/// The bridge is off by default and registering it starts nothing. <see cref="Start"/> applies the settings once and then follows them: the file is shared by every tool
/// and every window, so the store reports the writes of this process and, through its watcher, those of the others (the AI agents page of TombIDE switches every tool).
/// The controller acts on a change of the switch only, so a start that fails is tried once per choice and not at every write. A
/// change of the mode needs no action: the bridge reads it at every call.
/// </para>
/// <para>
/// The changes are applied one after the other on the UI thread. A start waits for the stop that is still closing the pipe, and opens the pipe only when the file on the
/// disk says on as well (<see cref="AgentToolSwitch.IsAllowed"/>): after a write that failed, or while the file is locked, nothing serves, and the activation of the window
/// tries again (<see cref="NotifyActivated"/>). A failure is shown only when the user asked for the start in this process; otherwise it is logged.
/// </para>
/// </remarks>
public sealed partial class AgentToolController : IDisposable
{
    private readonly AgentBridgeHost _bridge;
    private readonly SuiteAgentSettingsStore _settings;
    private readonly AgentToolSwitch _switch;
    private readonly IAgentApprovalPrompt _prompt;
    private readonly ILocalizationService _text;
    private readonly IUiDispatcher _dispatcher;
    private readonly AgentBridgeUserRequest _request;
    private readonly IMessageBoxService _messages;
    private readonly ILogger _logger;

    private Task _pending = Task.CompletedTask;
    private bool _isStarted;
    private bool _appliedEnabled;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentToolController"/> class.
    /// </summary>
    /// <param name="bridge">The bridge host of the tool, which is off.</param>
    /// <param name="settings">The suite settings file of the agents.</param>
    /// <param name="agentSwitch">Reads the switch and the mode of the tool from the file on the disk, and holds the commands an agent can reach, which are read at <see cref="Start"/>.</param>
    /// <param name="prompt">The question that asks the user before an agent runs a command; the controller gives it the texts of the program.</param>
    /// <param name="text">The texts.</param>
    /// <param name="dispatcher">The UI dispatcher, which the changes are applied on.</param>
    /// <param name="request">Tells which writes of the settings are the user's request in this process.</param>
    /// <param name="messages">Tells the user when the bridge could not start.</param>
    /// <param name="logger">Receives the starts, the stops and the failures, or <see langword="null"/> to log nowhere.</param>
    public AgentToolController(
        AgentBridgeHost bridge,
        SuiteAgentSettingsStore settings,
        AgentToolSwitch agentSwitch,
        IAgentApprovalPrompt prompt,
        ILocalizationService text,
        IUiDispatcher dispatcher,
        AgentBridgeUserRequest request,
        IMessageBoxService messages,
        ILogger<AgentToolController>? logger = null)
    {
        _bridge = bridge;
        _settings = settings;
        _switch = agentSwitch;
        _prompt = prompt;
        _text = text;
        _dispatcher = dispatcher;
        _request = request;
        _messages = messages;
        _logger = logger ?? NullLogger<AgentToolController>.Instance;
    }

    /// <summary>Gets the tool whose bridge this controller runs.</summary>
    public AgentTool Tool => _switch.Tool;

    /// <summary>Gets the bridge host.</summary>
    public AgentBridgeHost Bridge => _bridge;

    /// <summary>Gets the suite settings file of the agents.</summary>
    public SuiteAgentSettingsStore Settings => _settings;

    /// <summary>Gets the commands an agent can reach, with their recommendations for Auto, which the Options window lists.</summary>
    public AgentPermissionSet Permissions => _switch.Permissions;

    /// <summary>Gets a task that ends when the changes that were asked for so far are applied, for the tests.</summary>
    public Task WhenIdle => _pending;

    /// <summary>Applies the settings and follows their changes from now on.</summary>
    public void Start()
    {
        if (_isStarted)
            return;

        _isStarted = true;

        _bridge.AllowRule = Permissions.Rule;
        _appliedEnabled = _settings.Get(Tool.Id).Enabled;

        UpdateApprovalTexts();

        _settings.Changed += HandleSettingsChanged;
        AppLocalization.Instance.PropertyChanged += HandleLanguageChanged;

        Enqueue(_appliedEnabled, userAsked: false);
    }

    /// <summary>
    /// Tells the controller that the main window was activated: the file is read again, and a window that should serve and does not (its start failed, or the file could not
    /// be read when the switch went on) tries again, quietly. A failed retry is logged and shown to nobody.
    /// </summary>
    public void NotifyActivated()
    {
        if (!_isStarted || !_appliedEnabled || !_pending.IsCompleted)
            return;

        // The watcher of the file can miss a write of another process: the activation reads the file once, which turns this window off when the switch went off elsewhere.
        _settings.ReloadIfReadable();

        if (!_appliedEnabled || _bridge.IsRunning || !_switch.IsAllowed())
            return;

        _pending = ApplyAsync(_pending, enabled: true, userAsked: false, quiet: true);
    }

    /// <summary>
    /// The Stop of the status of an agent: the tool goes to <see cref="AgentMode.AskBeforeEveryEdit"/>, so the next edit of an agent asks the user again, and the sessions of
    /// the agents end, which cancels the command they run and drops every approval they had. A bridge that was serving listens again, unless the switch went off while the
    /// pipe was closing.
    /// </summary>
    /// <returns>A task that ends when the agents are disconnected and the bridge listens again or stays closed.</returns>
    /// <remarks>The stop is a step of the queue of the changes, so a change of the switch that comes meanwhile is applied after it and has the last word.</remarks>
    public Task StopAgentsAsync()
    {
        // The bridge reads the mode from the file on the disk, so the file decides, not what this process read last: another window may have changed it.
        if (_settings.ReadFresh(Tool.Id) is not { Mode: AgentMode.AskBeforeEveryEdit })
        {
            AgentSettingsWriteResult result = _settings.Update(Tool.Id, static current => current with { Mode = AgentMode.AskBeforeEveryEdit });

            if (!result.IsSaved)
                LogModeNotSaved(_logger, Tool.Id, result.Reason);
        }

        _pending = RestartAsync(_pending);

        return _pending;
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

    [LoggerMessage(Level = LogLevel.Information, Message = "The agent bridge of {Tool} is on.")]
    private static partial void LogStarted(ILogger logger, string tool);

    [LoggerMessage(Level = LogLevel.Information, Message = "The agent bridge of {Tool} is not started: the settings file does not say on, or cannot be read now.")]
    private static partial void LogNotAllowed(ILogger logger, string tool);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent bridge of {Tool} did not start: {Outcome} {Message}")]
    private static partial void LogStartFailed(ILogger logger, string tool, AgentBridgeStartOutcome outcome, string? message);

    [LoggerMessage(Level = LogLevel.Debug, Message = "The agent bridge of {Tool} did not start again: {Outcome} {Message}")]
    private static partial void LogRetryFailed(ILogger logger, string tool, AgentBridgeStartOutcome outcome, string? message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent bridge of {Tool} could not be switched.")]
    private static partial void LogSwitchFailed(ILogger logger, string tool, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Tool} could not be set to ask before every edit in the settings file: {Reason}")]
    private static partial void LogModeNotSaved(ILogger logger, string tool, string? reason);

    private void Detach()
    {
        _settings.Changed -= HandleSettingsChanged;
        AppLocalization.Instance.PropertyChanged -= HandleLanguageChanged;
        _isStarted = false;
    }

    // The store raises the event on the thread of the write, so the scope of the user's request is read here, before the change is marshaled.
    private void HandleSettingsChanged(object? sender, EventArgs e)
    {
        bool userAsked = _request.IsActive;

        if (_dispatcher.CheckAccess())
            ApplyChange(userAsked);
        else
            _dispatcher.Post(() => ApplyChange(userAsked));
    }

    private void ApplyChange(bool userAsked)
    {
        if (!_isStarted)
            return;

        AgentToolSettings current = _settings.Get(Tool.Id);

        if (current.Enabled == _appliedEnabled)
            return;

        _appliedEnabled = current.Enabled;

        Enqueue(current.Enabled, userAsked);
    }

    private void HandleLanguageChanged(object? sender, EventArgs e)
        => UpdateApprovalTexts();

    private void UpdateApprovalTexts()
    {
        if (_prompt is AgentApprovalPrompt approval)
            approval.Texts = CreateApprovalTexts();
    }

    // The steps run one after the other. The first one runs at once when nothing is pending, so a change on the UI thread has taken effect when the settings call returns. A
    // step never pumps messages (the box for a failed start is posted, not shown inside the step), so no other step can be queued while one runs, and the chain stays in order.
    private void Enqueue(bool enabled, bool userAsked)
        => _pending = ApplyAsync(_pending, enabled, userAsked, quiet: false);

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

            if (!_switch.IsAllowed())
            {
                LogNotAllowed(_logger, Tool.Id);

                return;
            }

            Report(_bridge.Start(), userAsked, quiet);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            LogSwitchFailed(_logger, Tool.Id, exception);
        }
    }

    private async Task RestartAsync(Task previous)
    {
        try
        {
            await previous.ConfigureAwait(true);

            if (!_bridge.IsRunning)
                return;

            await _bridge.StopAsync().ConfigureAwait(true);

            // The switch may have gone off in this window, in the file or in another tool while the pipe was closing, or the controller may have been shut down: then the
            // pipe stays closed.
            if (!_isStarted || !_appliedEnabled || !_switch.IsAllowed())
                return;

            Report(_bridge.Start(), userAsked: false, quiet: false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            LogSwitchFailed(_logger, Tool.Id, exception);
        }
    }

    private void Report(AgentBridgeStartResult result, bool userAsked, bool quiet)
    {
        if (result.IsRunning)
        {
            LogStarted(_logger, Tool.Id);

            return;
        }

        if (quiet)
        {
            LogRetryFailed(_logger, Tool.Id, result.Outcome, result.Message);

            return;
        }

        LogStartFailed(_logger, Tool.Id, result.Outcome, result.Message);

        if (userAsked)
            _dispatcher.Post(() => _ = _messages.ShowErrorAsync(Describe(result), _text["~TombLib.Agent.StartFailedCaption"]));
    }

    private string Describe(AgentBridgeStartResult result)
        => result.Outcome switch
        {
            AgentBridgeStartOutcome.NameInUse => _text.Format("~TombLib.Agent.NameInUse", Tool.DisplayName),
            AgentBridgeStartOutcome.NoUiDispatcher or AgentBridgeStartOutcome.NoApprovalPrompt => _text["~TombLib.Agent.NotReady"],
            _ => _text.Format("~TombLib.Agent.StartFailed", result.Message ?? result.Outcome.ToString())
        };

    private AgentApprovalTexts CreateApprovalTexts()
        => new()
        {
            Caption = _text["~TombLib.Agent.Approval.Caption"],
            AllowOnce = _text["~TombLib.Agent.Approval.AllowOnce"],
            AllowForSession = _text["~TombLib.Agent.Approval.AllowForSession"],
            AllowAll = _text["~TombLib.Agent.Approval.AllowAll"],
            Refuse = _text["~TombLib.Agent.Approval.Refuse"],
            FormatMessage = FormatApproval
        };

    private string FormatApproval(AgentApprovalRequest request)
    {
        if (request.Batch is { } batch)
            return FormatBatchApproval(request, batch);

        var text = new StringBuilder();

        _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.Intro", Tool.DisplayName)).AppendLine();
        _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.Command", request.Title, request.CommandId));

        if (!string.IsNullOrWhiteSpace(request.Description))
            _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.WhatItDoes", request.Description));

        if (request.ArgumentsText is { } arguments)
            _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.Arguments", arguments));

        if (request.EffectText is { } effect)
            _ = text.AppendLine(effect);

        return text.AppendLine().Append(_text.Format("~TombLib.Agent.Approval.Claim", request.ClientName)).ToString();
    }

    // One question covers every command of a batch: it lists those that it is asked for first, each with its place in the batch and a short part of its arguments, then the others, and counts
    // those past the limit.
    private string FormatBatchApproval(AgentApprovalRequest request, AgentApprovalBatch batch)
    {
        var text = new StringBuilder();

        _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.BatchIntro", Tool.DisplayName, batch.Commands.Count));

        if (batch.IsPreview)
            _ = text.AppendLine(_text["~TombLib.Agent.Approval.BatchPreview"]);

        _ = text.AppendLine();

        if (!string.IsNullOrWhiteSpace(batch.Title))
            _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.BatchTitle", batch.Title));

        IReadOnlyList<AgentApprovalBatchCommand> listed = batch.PickListed(AgentApprovalTexts.MaxListedBatchCommands);

        AppendBatchCommands(text, "~TombLib.Agent.Approval.BatchAsking", listed.Where(static command => command.NeedsApproval));
        AppendBatchCommands(text, "~TombLib.Agent.Approval.BatchOthers", listed.Where(static command => !command.NeedsApproval));

        if (batch.Commands.Count > listed.Count)
            _ = text.AppendLine(_text.Format("~TombLib.Agent.Approval.BatchMore", batch.Commands.Count - listed.Count));

        return text.AppendLine().Append(_text.Format("~TombLib.Agent.Approval.Claim", request.ClientName)).ToString();
    }

    private void AppendBatchCommands(StringBuilder text, string headingKey, IEnumerable<AgentApprovalBatchCommand> commands)
    {
        foreach ((int index, AgentApprovalBatchCommand command) in commands.Index())
        {
            if (index == 0)
                _ = text.AppendLine(_text[headingKey]);

            _ = text.AppendLine(command.ArgumentsText is { } arguments
                ? _text.Format("~TombLib.Agent.Approval.BatchCommandWithArguments", command.Position, command.Title, command.CommandId, arguments)
                : _text.Format("~TombLib.Agent.Approval.BatchCommand", command.Position, command.Title, command.CommandId));

            if (command.EffectText is { } effect)
                _ = text.AppendLine(effect);
        }
    }
}
