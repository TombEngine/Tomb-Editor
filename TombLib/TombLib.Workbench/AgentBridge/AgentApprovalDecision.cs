namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// The answer of the user to an <see cref="AgentApprovalRequest"/>.
/// </summary>
public enum AgentApprovalDecision
{
    /// <summary>The agent may not run the command. The same command is not asked again for a short while.</summary>
    Deny = 0,

    /// <summary>The agent may run the command for this call only; the next call asks again.</summary>
    AllowOnce = 1,

    /// <summary>The agent may run the command, with any arguments, until it disconnects.</summary>
    AllowForSession = 2,

    /// <summary>
    /// The agent may run every command that the rule lists, with any arguments, without another question, until an agent connects or disconnects or the bridge stops.
    /// </summary>
    AllowAllForSession = 3
}
