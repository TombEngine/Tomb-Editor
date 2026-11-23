namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// How an attempt to start the agent bridge ended.
/// </summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Message">
/// The technical detail (an exception message) of an outcome that has one, or <see langword="null"/>. It is not text for the user: the
/// studio words the sentence from the <paramref name="Outcome"/> through its string table (T3).
/// </param>
public sealed record AgentBridgeStartResult(AgentBridgeStartOutcome Outcome, string? Message = null)
{
    /// <summary>Gets a value indicating whether the bridge serves its pipe now.</summary>
    public bool IsRunning => Outcome is AgentBridgeStartOutcome.Started or AgentBridgeStartOutcome.AlreadyRunning;
}
