#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Sessions;
using TombEditor.Undo;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>
/// The Queries of the Agent session group (<see cref="IAgentSessionServices"/>): a filtered page over the journal of the session (<see cref="AgentSessionJournal{TChanges}"/>), which
/// <see cref="Agent.TombEditorAgentSteps"/> keeps, and one over the log of the changes since the last save (<see cref="LevelChangeLog"/>). The service holds no state.
/// </summary>
/// <param name="journal">The journal of the agent session.</param>
/// <param name="document">The level document, which tells whether the level is unsaved.</param>
/// <param name="changeLog">The log of the changes since the last save.</param>
public sealed class AgentSessionServices(AgentSessionJournal<UndoStepChanges> journal, ICurrent<ILevelDocument> document, ICurrent<LevelChangeLog> changeLog) : IAgentSessionServices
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

    /// <inheritdoc />
    public UnsavedChangesResult UnsavedChanges(UnsavedChangesArguments arguments)
    {
        LevelChangeLogSnapshot log = changeLog.Value.Read();
        LevelChangeRecord[] matching = [.. log.Changes.Reverse().Where(change => Matches(change, arguments))];
        (IReadOnlyList<LevelChangeRecord> page, int remaining) = AnswerPage.Take(matching, arguments.Offset, arguments.Limit);

        UnsavedChangesResult result = new(
            document.Value.HasUnsavedChanges,
            TimeText(log.Since),
            log.Changes.Count,
            log.DroppedCount,
            matching.Length,
            arguments.Offset,
            remaining,
            [.. page.Select(Entry)],
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static bool Matches(LevelChangeRecord change, UnsavedChangesArguments arguments)
    {
        if (arguments.Author is { } author && !change.Author.Equals(author, StringComparison.OrdinalIgnoreCase))
            return false;

        return arguments.Room is not { } slot || change.Rooms.Any(room => room.Slot == slot);
    }

    private static UnsavedChange Entry(LevelChangeRecord change)
    {
        return new UnsavedChange(
            change.Number,
            change.Title,
            change.Author,
            TimeText(change.Time),
            TimeText(change.LastTime),
            change.IsStep,
            change.CommandId,
            change.State,
            change.IsFromBefore,
            change.InUndoHistory,
            change.LastPlayedBy,
            ListCounts(change.Counts),
            ListRooms(change.Rooms),
            CountRoomsLeft(change.Rooms));
    }

    private static string TimeText(DateTimeOffset time)
        => time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static IReadOnlyList<AgentStepChange> ListCounts(IReadOnlyList<UndoChangeCount> counts)
        => [.. counts.Select(static count => new AgentStepChange(count.Kind, count.Count))];

    private static IReadOnlyList<AgentStepRoom> ListRooms(IReadOnlyList<UndoStepRoom> rooms)
        => [.. rooms.Take(MaxListedRooms).Select(static room => new AgentStepRoom(room.Slot, room.Name))];

    private static int CountRoomsLeft(IReadOnlyList<UndoStepRoom> rooms)
        => Math.Max(rooms.Count - MaxListedRooms, 0);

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
            ListCounts(step.Changes.Counts),
            ListRooms(rooms),
            CountRoomsLeft(rooms));
    }
}
