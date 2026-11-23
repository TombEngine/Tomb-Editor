namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// How an attempt to start the agent bridge ended.
/// </summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Message">A sentence for the user when the bridge did not start, or <see langword="null"/>.</param>
public sealed record AgentBridgeStartResult(AgentBridgeStartOutcome Outcome, string? Message = null)
{
    /// <summary>Gets a value indicating whether the bridge serves its pipe now.</summary>
    public bool IsRunning => Outcome is AgentBridgeStartOutcome.Started or AgentBridgeStartOutcome.AlreadyRunning;
}
