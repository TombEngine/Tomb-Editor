namespace TombLib.Workbench.AgentBridge;

/// <summary>
/// What the user is asked before an agent runs a command.
/// </summary>
/// <param name="CommandId">The id of the command.</param>
/// <param name="Title">The title of the command, or its id when it has none.</param>
/// <param name="Description">What the command does, or <see langword="null"/> when it has no description.</param>
/// <param name="ClientName">The name the client gave itself: a claim, never proof of who asks.</param>
/// <param name="ArgumentsText">The arguments of the call as JSON text, shortened, or <see langword="null"/> when it has none.</param>
public sealed record AgentApprovalRequest(string CommandId, string Title, string? Description, string ClientName, string? ArgumentsText)
{
    /// <summary>Gets what this call would do now that the arguments do not say, one line for each fact (<see cref="AgentCallEffect.Text"/>), or <see langword="null"/> for nothing.</summary>
    public string? EffectText { get; init; }

    /// <summary>
    /// Gets the batch that holds the command, or <see langword="null"/> when the agent asked to run the command on its own. The answer covers every command of the batch, so the
    /// question shows them all and the bridge asks once for the batch.
    /// </summary>
    public AgentApprovalBatch? Batch { get; init; }
}
