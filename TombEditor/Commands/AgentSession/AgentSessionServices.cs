#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>
/// The Query of the Agent session group (<see cref="IAgentSessionServices"/>): a filtered page over the journal of the session (<see cref="AgentSessionJournal{TChanges}"/>), which
/// <see cref="Agent.TombEditorAgentSteps"/> keeps. The service holds no state.
/// </summary>
/// <param name="journal">The journal of the agent session.</param>
public sealed class AgentSessionServices(AgentSessionJournal<UndoStepChanges> journal) : IAgentSessionServices
{
    /// <summary>The most rooms that the entry of one step lists.</summary>
    public const int MaxListedRooms = 20;

    /// <inheritdoc />
    public AgentSummaryResult Summary(AgentSummaryArguments arguments)
    {
        AgentSessionJournalSnapshot<UndoStepChanges> snapshot = journal.Read();
        AgentSessionStep<UndoStepChanges>[] matching = [.. snapshot.Steps.Where(step => Matches(step, arguments))];
        (IReadOnlyList<AgentSessionStep<UndoStepChanges>> page, int remaining) = AnswerPage.Take(matching, arguments.Offset, arguments.Limit);

        AgentSummaryResult result = new(
            snapshot.IsOpen,
            snapshot.Steps.Count,
            snapshot.Steps.Count(static step => step.State is AgentStepState.Applied),
            snapshot.Steps.Count(static step => step.State is AgentStepState.Undone),
            snapshot.DroppedCount,
            matching.Length,
            arguments.Offset,
            remaining,
            [.. page.Select(Entry)],
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static bool Matches(AgentSessionStep<UndoStepChanges> step, AgentSummaryArguments arguments)
    {
        if (arguments.State is { } state && step.State != state)
            return false;

        return arguments.Room is not { } slot || step.Changes.Rooms.Any(room => room.Slot == slot);
    }

    private static AgentStepEntry Entry(AgentSessionStep<UndoStepChanges> step)
    {
        IReadOnlyList<UndoStepRoom> rooms = step.Changes.Rooms;

        return new AgentStepEntry(
            step.Number,
            step.Title,
            step.CommandId,
            step.State,
            step.InUndoHistory,
            step.UndoCount,
            step.RedoCount,
            step.LastPlayedBy,
            [.. step.Changes.Counts.Select(static count => new AgentStepChange(count.Kind, count.Count))],
            [.. rooms.Take(MaxListedRooms).Select(static room => new AgentStepRoom(room.Slot, room.Name))],
            rooms.Count - Math.Min(rooms.Count, MaxListedRooms));
    }
}
