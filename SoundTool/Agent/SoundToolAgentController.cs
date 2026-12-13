#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using SoundTool.Settings;
using System;
using System.Text;
using System.Threading.Tasks;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Agent;

/// <summary>
/// Runs the agent bridge as the settings say: it is off until the user turns it on in Options, and the choice takes effect at once, in either direction.
/// </summary>
/// <remarks>
/// <para>
/// The bridge is off by default and registering it starts nothing. <see cref="Start"/> applies the setting once at startup and then follows the setting: the controller acts only
/// when <see cref="SoundToolSettings.AgentBridgeEnabled"/> changes, and not for the other changes of the settings (a file that was opened, a theme, the place of the window), which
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
public sealed class SoundToolAgentController : IDisposable
{
    /// <summary>The text that tells an agent what the tools cannot say: what the program is and how to change the catalog.</summary>
    internal const string Instructions =
        "This is SoundTool, the editor of the sound catalog (SAMPLE INFOS) of Tomb Raider levels. Call catalog.list to see the sounds of the open catalog: id, name, number of samples and whether the sound is included for MAIN.SFX. "
        + "Create a sound with sound.create (id, optional name) and show it with sound.select. Every change you make is an undo step of the user, who can take it back with Undo; you cannot undo yourself. "
        + "Commands that open a dialog are not available to you, and only the commands that the user allowed are listed.";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly AgentBridgeHost _bridge;
    private readonly ISoundToolSettingsStore _settings;
    private readonly IMessageService _messages;
    private readonly IAgentApprovalPrompt _prompt;
    private readonly ILocalizationService _text;
    private readonly IUiDispatcher _dispatcher;
    private readonly AgentBridgeUserRequest _request;

    private Task _pending = Task.CompletedTask;
    private bool _isStarted;
    private bool _appliedEnabled;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolAgentController"/> class.
    /// </summary>
    /// <param name="bridge">The bridge host, which is off.</param>
    /// <param name="settings">The settings that hold <see cref="SoundToolSettings.AgentBridgeEnabled"/>.</param>
    /// <param name="messages">Tells the user when the bridge could not start.</param>
    /// <param name="prompt">The question that asks the user before an agent runs a command.</param>
    /// <param name="text">The texts.</param>
    /// <param name="dispatcher">The UI dispatcher, which the changes are applied on.</param>
    /// <param name="request">Tells which writes of the settings are the user's request in Options.</param>
    public SoundToolAgentController(
        AgentBridgeHost bridge,
        ISoundToolSettingsStore settings,
        IMessageService messages,
        IAgentApprovalPrompt prompt,
        ILocalizationService text,
        IUiDispatcher dispatcher,
        AgentBridgeUserRequest request)
    {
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
        => _pending = ApplyAsync(_pending, enabled, userAsked);

    private async Task ApplyAsync(Task previous, bool enabled, bool userAsked)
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

            Report(_bridge.Start(), userAsked);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Warn(exception, "The agent bridge could not be switched.");
        }
    }

    private void Report(AgentBridgeStartResult result, bool userAsked)
    {
        if (result.IsRunning)
        {
            s_logger.Info("The agent bridge is on.");

            return;
        }

        s_logger.Warn("The agent bridge did not start: {0} {1}", result.Outcome, result.Message);

        if (userAsked)
            _dispatcher.Post(() => _messages.ShowError(Describe(result), _text["~SoundTool.Agent.StartFailedCaption"]));
    }

    private string Describe(AgentBridgeStartResult result)
        => result.Outcome switch
        {
            AgentBridgeStartOutcome.NameInUse => _text["~SoundTool.Agent.NameInUse"],
            AgentBridgeStartOutcome.NoUiDispatcher or AgentBridgeStartOutcome.NoApprovalPrompt => _text["~SoundTool.Agent.NotReady"],
            _ => _text.Format("~SoundTool.Agent.StartFailed", result.Message ?? result.Outcome.ToString())
        };

    private AgentApprovalTexts CreateApprovalTexts()
        => new()
        {
            Caption = _text["~SoundTool.Agent.Approval.Caption"],
            AllowOnce = _text["~SoundTool.Agent.Approval.AllowOnce"],
            AllowForSession = _text["~SoundTool.Agent.Approval.AllowForSession"],
            Refuse = _text["~SoundTool.Agent.Approval.Refuse"],
            FormatMessage = FormatApproval
        };

    private string FormatApproval(AgentApprovalRequest request)
    {
        var text = new StringBuilder();

        _ = text.AppendLine(_text["~SoundTool.Agent.Approval.Intro"]).AppendLine();
        _ = text.AppendLine(_text.Format("~SoundTool.Agent.Approval.Command", request.Title, request.CommandId));

        if (!string.IsNullOrWhiteSpace(request.Description))
            _ = text.AppendLine(_text.Format("~SoundTool.Agent.Approval.WhatItDoes", request.Description));

        if (request.ArgumentsText is { } arguments)
            _ = text.AppendLine(_text.Format("~SoundTool.Agent.Approval.Arguments", arguments));

        return text.AppendLine().Append(_text.Format("~SoundTool.Agent.Approval.Claim", request.ClientName)).ToString();
    }
}
