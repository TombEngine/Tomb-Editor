#nullable enable

namespace TombEditor.Commands.AgentSession;

/// <summary>The ids of the Queries that read what changed in the level: what agents did in their session, and what anybody did since the level was opened. They change nothing.</summary>
public static class AgentSessionCommandIds
{
    /// <summary>Lists the undo steps that the agent made in this session, with what each changed and whether it is still applied (<see cref="AgentSummaryArguments"/>, answering <see cref="AgentSummaryResult"/>).</summary>
    public const string Summary = "edit.session-summary";

    /// <summary>Lists what the user and agents did to the level since it was opened, with each save (<see cref="LevelHistoryArguments"/>, answering <see cref="LevelHistoryResult"/>).</summary>
    public const string History = "edit.history";
}
