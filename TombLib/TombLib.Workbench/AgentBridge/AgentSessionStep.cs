using System.Collections.Generic;

namespace TombLib.Workbench.AgentBridge;

/// <summary>Whether the changes of an undo step are in the document now.</summary>
public enum AgentStepState
{
    /// <summary>The changes are in the document: the step was never undone, or it was redone after its last undo.</summary>
    Applied,

    /// <summary>The changes were taken back by an undo, and no redo came after it.</summary>
    Undone
}

/// <summary>One undo step that an agent made in its session, as <see cref="AgentSessionJournal{TChanges}"/> read it.</summary>
/// <typeparam name="TChanges">What the tool recorded about the changes of the step.</typeparam>
/// <param name="Number">The place of the step in the session, from 1 for its first step.</param>
/// <param name="Title">The name of the step, as the Edit menu shows it.</param>
/// <param name="CommandId">The id of the command whose run made the step, or <see langword="null"/> when it is not known.</param>
/// <param name="Changes">What the step changed when it was recorded.</param>
/// <param name="State">Whether the changes of the step are in the document now.</param>
/// <param name="UndoCount">How many times the step was undone since it was recorded.</param>
/// <param name="RedoCount">How many times the step was redone since it was recorded.</param>
/// <param name="LastPlayedBy">Who undid or redid the step last, or <see langword="null"/> when it was never played.</param>
/// <param name="InUndoHistory">Whether the step is still in the undo history, so it can be undone (when applied) or redone (when undone).</param>
public sealed record AgentSessionStep<TChanges>(
    int Number,
    string Title,
    string? CommandId,
    TChanges Changes,
    AgentStepState State,
    int UndoCount,
    int RedoCount,
    string? LastPlayedBy,
    bool InUndoHistory);

/// <summary>The steps of an agent session, as <see cref="AgentSessionJournal{TChanges}.Read"/> read them.</summary>
/// <typeparam name="TChanges">What the tool recorded about the changes of a step.</typeparam>
/// <param name="Steps">The steps that the journal keeps, oldest first.</param>
/// <param name="DroppedCount">How many older steps of the session the journal dropped to stay within its capacity.</param>
/// <param name="IsOpen">Whether the session is open; <see langword="false"/> after it ended, or before the first session.</param>
public sealed record AgentSessionJournalSnapshot<TChanges>(IReadOnlyList<AgentSessionStep<TChanges>> Steps, int DroppedCount, bool IsOpen);
