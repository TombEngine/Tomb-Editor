#nullable enable

using NLog;
using SoundTool.Settings;
using System;
using System.Text;
using System.Threading.Tasks;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Agent;

/// <summary>
/// Runs the agent bridge as the settings say: it is off until the user turns it on in Options, and the choice takes effect at once, in either direction.
/// </summary>
/// <remarks>
/// <para>
/// The bridge is off by default and registering it starts nothing. <see cref="Start"/> applies the setting once at startup and then follows every change of the settings, so the check box of
/// the Options window starts and stops the bridge without a restart. The question that asks the user before an agent runs a command speaks the language of the program.
/// </para>
/// </remarks>
public sealed class SoundToolAgentController : IDisposable
{
    /// <summary>The text that tells an agent what the tools cannot say: what the program is and how to change the catalog.</summary>
    internal const string Instructions =
        "This is SoundTool, the editor of the sound catalog (SAMPLE INFOS) of Tomb Raider levels. Call catalog.list to see the sounds of the open catalog: id, name, number of samples and whether the sound is included for MAIN.SFX. "
        + "Create a sound with sound.create (id, optional name) and show it with sound.select. Every change you make is an undo step of the user, who can take it back with edit.undo. "
        + "Commands that open a dialog are not available to you, and only the commands that the user allowed are listed.";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly AgentBridgeHost _bridge;
    private readonly ISoundToolSettingsStore _settings;
    private readonly IMessageService _messages;
    private readonly IAgentApprovalPrompt _prompt;
    private readonly ILocalizationService _text;

    private bool _isStarted;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolAgentController"/> class.
    /// </summary>
    /// <param name="bridge">The bridge host, which is off.</param>
    /// <param name="settings">The settings that hold <see cref="SoundToolSettings.AgentBridgeEnabled"/>.</param>
    /// <param name="messages">Tells the user when the bridge could not start.</param>
    /// <param name="prompt">The question that asks the user before an agent runs a command.</param>
    /// <param name="text">The texts.</param>
    public SoundToolAgentController(
        AgentBridgeHost bridge,
        ISoundToolSettingsStore settings,
        IMessageService messages,
        IAgentApprovalPrompt prompt,
        ILocalizationService text)
    {
        _bridge = bridge;
        _settings = settings;
        _messages = messages;
        _prompt = prompt;
        _text = text;
    }

    /// <summary>Gets the bridge host, for the tests.</summary>
    public AgentBridgeHost Bridge => _bridge;

    /// <summary>Applies the setting and follows its changes from now on.</summary>
    public void Start()
    {
        if (_isStarted)
            return;

        _isStarted = true;

        if (_prompt is AgentApprovalPrompt approval)
            approval.Texts = CreateApprovalTexts();

        _settings.Changed += HandleSettingsChanged;

        Apply();
    }

    /// <summary>Stops following the settings and stops the bridge.</summary>
    /// <returns>A task that ends when the pipe is closed.</returns>
    public async Task StopAsync()
    {
        _settings.Changed -= HandleSettingsChanged;
        _isStarted = false;

        await _bridge.StopAsync().ConfigureAwait(true);
    }

    /// <inheritdoc />
    public void Dispose()
        => _settings.Changed -= HandleSettingsChanged;

    private void HandleSettingsChanged(object? sender, EventArgs e)
        => Apply();

    private void Apply()
    {
        if (!_settings.Current.AgentBridgeEnabled)
        {
            if (_bridge.IsRunning)
                _ = StopQuietlyAsync();

            return;
        }

        if (_bridge.IsRunning)
            return;

        AgentBridgeStartResult result = _bridge.Start();

        if (result.IsRunning)
        {
            s_logger.Info("The agent bridge is on.");

            return;
        }

        s_logger.Warn("The agent bridge did not start: {0} {1}", result.Outcome, result.Message);
        _messages.ShowError(Describe(result), _text["~SoundTool.Agent.StartFailedCaption"]);
    }

    private async Task StopQuietlyAsync()
    {
        try
        {
            await _bridge.StopAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            s_logger.Warn(exception, "The agent bridge did not stop cleanly.");
        }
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
