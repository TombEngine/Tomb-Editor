#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Undo;

/// <summary>One entry of the history of a level, as <see cref="LevelChangeLog"/> keeps it: an undo step, a change that no undo step records, or a save.</summary>
/// <param name="Number">The place of the entry in the log, from 1.</param>
/// <param name="Time">When the change or the save was made.</param>
/// <param name="LastTime">When the change last went on: another change of the same kind without a step, or an undo or a redo of the step.</param>
/// <param name="Title">The name of the undo step as the Edit menu shows it, or what happened without one.</param>
/// <param name="Author">Who made the change or the save (<see cref="AgentRunOrigin"/>).</param>
/// <param name="CommandId">The id of the command whose run made the step, or <see langword="null"/>.</param>
/// <param name="Kind">What the entry is.</param>
/// <param name="State">Whether the change is in the level now; a change without a step always is.</param>
/// <param name="IsUnsaved">Whether the file lacks the change, or holds one that was undone since.</param>
/// <param name="IsSinceSave">Whether the change was made, went on, or was undone or redone since the last save.</param>
/// <param name="InUndoHistory">Whether the step can still be undone or redone.</param>
/// <param name="LastPlayedBy">Who undid or redid the step last, or <see langword="null"/>.</param>
/// <param name="Rooms">The rooms that the change touched.</param>
/// <param name="Counts">The kinds of change with their counts.</param>
public sealed record LevelChangeRecord(
    int Number,
    DateTimeOffset Time,
    DateTimeOffset LastTime,
    string Title,
    string Author,
    string? CommandId,
    LevelHistoryEntryKind Kind,
    AgentStepState State,
    bool IsUnsaved,
    bool IsSinceSave,
    bool InUndoHistory,
    string? LastPlayedBy,
    IReadOnlyList<UndoStepRoom> Rooms,
    IReadOnlyList<UndoChangeCount> Counts);

/// <summary>What a level went through since it was opened (<see cref="LevelChangeLog.Read"/>).</summary>
/// <param name="Start">When the level was opened.</param>
/// <param name="LastSave">The last save, or <see langword="null"/> when the level was not saved since it was opened.</param>
/// <param name="Entries">The entries, oldest first.</param>
/// <param name="DroppedCount">The number of entries that the log no longer keeps.</param>
public sealed record LevelChangeLogSnapshot(DateTimeOffset Start, LevelChangeRecord? LastSave, IReadOnlyList<LevelChangeRecord> Entries, int DroppedCount);
