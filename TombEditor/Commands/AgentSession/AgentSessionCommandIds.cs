#nullable enable

namespace TombEditor.Commands.AgentSession;

/// <summary>The ids of the Queries that read what changed in the level: what agents did in their session, and what anybody did since the last save. They change nothing.</summary>
public static class AgentSessionCommandIds
{
    /// <summary>Lists the undo steps that the agent made in this session, with what each changed and whether it is still applied (<see cref="AgentSummaryArguments"/>, answering <see cref="AgentSummaryResult"/>).</summary>
    public const string Summary = "edit.session-summary";

    /// <summary>Lists what changed in the level since it was saved, by the user and by agents (<see cref="UnsavedChangesArguments"/>, answering <see cref="UnsavedChangesResult"/>).</summary>
    public const string UnsavedChanges = "edit.unsaved-changes";
}
