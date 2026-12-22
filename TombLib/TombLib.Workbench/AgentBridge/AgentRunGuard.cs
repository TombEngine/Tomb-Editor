using System;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The checks that stand in front of every action of an agent of one tool: the switch and the mode of the tool in the agent settings file of the suite, and the work of the user. It is the gate of the
/// runs (<see cref="Begin"/>, which <see cref="AgentBridgeOptions.BeginRun"/> takes) and wraps the approval question (<see cref="Wrap"/>).
/// </summary>
/// <remarks>
/// <para>
/// The gate runs before the undo groups of the command host open: it refuses the run while the command is closed (the switch is off, or the command reaches only Full control
/// and the mode is another, <see cref="AgentToolSwitch.IsOpenFor"/>) or the user is busy, and otherwise marks the run as the run of an agent
/// (<see cref="AgentRunOrigin"/>), so its undo step records the agent as its author. A refusal is a failed run with a plain message, which the agent reads and can try again after. A query
/// opens no undo group, so it passes no gate; it changes nothing.
/// </para>
/// <para>
/// The question is not shown when the settings file does not open the command: the prompt throws, which the library logs and answers with its own wording ("could not ask for approval ... a later
/// call asks again") and no cooldown. It is not shown while the user runs a command either: it waits until the run has ended, so an agent that retries never puts a box over a dialog of the
/// user. The wait ends with the time limit of the approval, which counts as a refusal. The user can be busy in ways that no run counts (a dialog that a gesture opened): the tool tells
/// those with a check of its own, and the question is refused at once while that check says the user is busy.
/// </para>
/// </remarks>
public sealed class AgentRunGuard
{
    private readonly AgentToolSwitch _switch;
    private readonly UserRunActivity _activity;
    private readonly Func<string> _closedText;
    private readonly Func<string> _busyText;
    private readonly Func<bool> _isUserBusy;

    /// <summary>Initializes a new instance of the <see cref="AgentRunGuard"/> class.</summary>
    /// <param name="agentSwitch">Reads the switch and the mode of the tool from the agent settings file of the suite.</param>
    /// <param name="activity">Tells whether a run of the user is in progress.</param>
    /// <param name="closedText">
    /// Gives the reason of a refusal while the command is closed (the switch is off, or the command reaches only Full control and the mode is another), in the language of the
    /// program.
    /// </param>
    /// <param name="busyText">Gives the reason of a refusal while the user is busy, in the language of the program.</param>
    /// <param name="isUserBusy">Tells whether the user is busy in a way that no run counts, or <see langword="null"/> for none. It runs on the UI thread.</param>
    public AgentRunGuard(AgentToolSwitch agentSwitch, UserRunActivity activity, Func<string> closedText, Func<string> busyText, Func<bool>? isUserBusy = null)
    {
        _switch = agentSwitch;
        _activity = activity;
        _closedText = closedText;
        _busyText = busyText;
        _isUserBusy = isUserBusy ?? (static () => false);
    }

    /// <summary>Opens the gate of a run of an agent.</summary>
    /// <param name="descriptor">The command that the agent runs.</param>
    /// <returns>The mark of the run, which the runner disposes when the run ends.</returns>
    /// <exception cref="AgentCallRefusedException">The command is closed, or the user is running a command or has a dialog open.</exception>
    public IDisposable? Begin(CommandDescriptor descriptor)
    {
        RequireOpen(descriptor.Id);

        if (_activity.IsUserRunInProgress || _isUserBusy())
            throw new AgentCallRefusedException(_busyText());

        return AgentRunOrigin.BeginAgentRun();
    }

    /// <summary>
    /// Opens the gate of a batch of an agent (<see cref="AgentBridgeOptions.BeginBatch"/>), before its undo step opens, so the step records the agent as its author. Each command of the
    /// batch passes <see cref="Begin"/> as well, which checks that the command is open.
    /// </summary>
    /// <returns>The mark of the batch, which the runner disposes when the batch is kept or taken back.</returns>
    /// <exception cref="AgentCallRefusedException">The switch of the tool is off, or the user is running a command or has a dialog open.</exception>
    public IDisposable BeginBatch()
    {
        if (!_switch.IsAllowed())
            throw new AgentCallRefusedException(_closedText());

        if (_activity.IsUserRunInProgress || _isUserBusy())
            throw new AgentCallRefusedException(_busyText());

        return AgentRunOrigin.BeginAgentRun();
    }

    /// <summary>Wraps the question that asks the user before an agent runs a command with the checks of this guard.</summary>
    /// <param name="inner">The question that is asked once the checks pass.</param>
    /// <returns>The question with the checks in front of it.</returns>
    public IAgentApprovalPrompt Wrap(IAgentApprovalPrompt inner)
        => new GuardedPrompt(this, inner);

    // The refusal is an exception, not a Deny: the library records a cooldown for a Deny and tells the agent that the user refused, while a callback that throws ends the call without a
    // cooldown and the next call asks again. A file that another window is saving at this moment then costs one refused call.
    private void RequireOpen(string commandId)
    {
        if (!_switch.IsOpenFor(commandId))
            throw new AgentCallRefusedException(_closedText());
    }

    private sealed class GuardedPrompt(AgentRunGuard guard, IAgentApprovalPrompt inner) : IAgentApprovalPrompt
    {
        public async Task<AgentApprovalDecision> AskAsync(AgentApprovalRequest request, CancellationToken cancellationToken)
        {
            guard.RequireOpen(request.CommandId);

            await guard._activity.WhenIdleAsync(cancellationToken).ConfigureAwait(true);

            // The user may have turned the bridge off or changed the mode in another window while this one waited, or may have a dialog open that no run counts.
            guard.RequireOpen(request.CommandId);

            if (guard._isUserBusy())
                throw new AgentCallRefusedException(guard._busyText());

            AgentApprovalDecision decision = await inner.AskAsync(request, cancellationToken).ConfigureAwait(true);

            // ... or while the user read the question, which can take a minute: an answer of yes counts only when the file still opens the command.
            if (decision is not AgentApprovalDecision.Deny)
                guard.RequireOpen(request.CommandId);

            return decision;
        }
    }
}

/// <summary>The exception that refuses a call of an agent: the gate throws it while the user is busy or the command is closed, and the approval prompt while the command is closed.</summary>
public sealed class AgentCallRefusedException : InvalidOperationException
{
    /// <summary>Initializes a new instance of the <see cref="AgentCallRefusedException"/> class.</summary>
    /// <param name="message">The reason. The agent reads it after the prefix of the library when the gate throws; only the log has it when the prompt throws.</param>
    public AgentCallRefusedException(string message)
        : base(message)
    { }
}
