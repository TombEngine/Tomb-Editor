#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF.Services.Abstract;
using WadTool.Commands;

namespace WadTool.Agent;

/// <summary>
/// The gate that every run of an agent passes before the undo groups of the command host open: it labels the run as the run of an agent, so the step in the history says so, and it
/// refuses the run while the user is busy with a command of their own.
/// </summary>
/// <remarks>
/// The refusal is a failed run with a plain message, which the agent can read and try again after. A query is not gated: the host opens no undo group for it, and it changes nothing.
/// </remarks>
public sealed class WadToolAgentGate
{
    private readonly WadToolRunActivity _activity;
    private readonly AgentToolSwitch _switch;
    private readonly ILocalizationService _text;

    /// <summary>Initializes a new instance of the <see cref="WadToolAgentGate"/> class.</summary>
    /// <param name="activity">Tells whether a run of the user is in progress.</param>
    /// <param name="agentSwitch">Reads the switch of WadTool from the agent settings file of the suite.</param>
    /// <param name="text">The text of the refusal.</param>
    public WadToolAgentGate(WadToolRunActivity activity, AgentToolSwitch agentSwitch, ILocalizationService text)
    {
        _activity = activity;
        _switch = agentSwitch;
        _text = text;
    }

    /// <summary>Opens the gate of a run of an agent.</summary>
    /// <param name="descriptor">The command that the agent runs.</param>
    /// <returns>The mark of the run, which the runner disposes when the run ends.</returns>
    /// <exception cref="AgentRunRefusedException">The user is running a command, a dialog or an editor of their own.</exception>
    public IDisposable? Begin(CommandDescriptor descriptor)
    {
        if (!_switch.IsAllowed())
            throw new AgentRunRefusedException(_text["~WadToolCommands.AgentSwitchedOff"]);

        if (_activity.IsUserRunInProgress)
            throw new AgentRunRefusedException(_text["~WadToolCommands.AgentBusy"]);

        return WadToolRunOrigin.BeginAgentRun();
    }
}

/// <summary>The exception that refuses a call of an agent: the gate throws it when the user is busy or the switch is off, and the approval prompt when the switch is off.</summary>
public sealed class AgentRunRefusedException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="AgentRunRefusedException"/> class.</summary>
    /// <param name="message">The reason. The agent reads it after the library's prefix when the gate throws, and only the log has it when the prompt throws.</param>
    public AgentRunRefusedException(string message)
        : base(message)
    { }
}
