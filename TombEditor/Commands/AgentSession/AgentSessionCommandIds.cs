#nullable enable

namespace TombEditor.Commands.AgentSession;

/// <summary>The ids of the Queries that read what an agent did in its session. Each one reads the journal of the session and changes nothing.</summary>
public static class AgentSessionCommandIds
{
    /// <summary>Lists the undo steps that the agent made in this session, with what each changed and whether it is still applied (<see cref="AgentSummaryArguments"/>, answering <see cref="AgentSummaryResult"/>).</summary>
    public const string Summary = "edit.session-summary";
}
