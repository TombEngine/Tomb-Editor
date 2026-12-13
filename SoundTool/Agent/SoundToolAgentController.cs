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
/// The question that asks the user before an agent runs a command speaks the language of the program, and follows a change of the language.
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
    public SoundToolAgentController(
        AgentBridgeHost bridge,
        ISoundToolSettingsStore settings,
        IMessageService messages,
        IAgentApprovalPrompt prompt,
        ILocalizationService text,
        IUiDispatcher dispatcher)
    {
        _bridge = bridge;
        _settings = settings;
        _messages = messages;
        _prompt = prompt;
        _text = text;
        _dispatcher = dispatcher;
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

    /// <summary>Stops following the settings and stops the bridge.</summary>
    /// <returns>A task that ends when the pipe is closed.</returns>
    public async Task StopAsync()
    {
        Detach();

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

    private void HandleSettingsChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.CheckAccess())
            ApplyChange();
        else
            _dispatcher.Post(ApplyChange);
    }

    // Only a change of the choice counts; the store reports every write.
    private void ApplyChange()
    {
        bool enabled = _settings.Current.AgentBridgeEnabled;

        if (!_isStarted || enabled == _appliedEnabled)
            return;

        _appliedEnabled = enabled;

        Enqueue(enabled, userAsked: true);
    }

    private void HandleLanguageChanged(object? sender, EventArgs e)
        => UpdateApprovalTexts();

    private void UpdateApprovalTexts()
    {
        if (_prompt is AgentApprovalPrompt approval)
            approval.Texts = CreateApprovalTexts();
    }

    // The steps run one after the other. The first one runs at once when nothing is pending, so a change on the UI thread has taken effect when the settings call returns.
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
            _messages.ShowError(Describe(result), _text["~SoundTool.Agent.StartFailedCaption"]);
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
