#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Undo;

/// <summary>One change of a level since it was saved, as <see cref="LevelChangeLog"/> keeps it: an undo step, or a change that no undo step records.</summary>
/// <param name="Number">The place of the change in the log, from 1.</param>
/// <param name="Time">When the change was made or, for a step that was made before the save, when it was first undone or redone after it.</param>
/// <param name="LastTime">When the change last went on: another change of the same kind without a step, or an undo or a redo of the step.</param>
/// <param name="Title">The name of the undo step as the Edit menu shows it, or what changed without one.</param>
/// <param name="Author">Who made the change (<see cref="AgentRunOrigin"/>).</param>
/// <param name="CommandId">The id of the command whose run made the step, or <see langword="null"/>.</param>
/// <param name="IsStep">Whether the change is an undo step.</param>
/// <param name="State">Whether the change is in the level now; a change without a step always is.</param>
/// <param name="IsFromBefore">Whether the step is older than the log, so that only its undo or redo is a change since the save.</param>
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
    bool IsStep,
    AgentStepState State,
    bool IsFromBefore,
    bool InUndoHistory,
    string? LastPlayedBy,
    IReadOnlyList<UndoStepRoom> Rooms,
    IReadOnlyList<UndoChangeCount> Counts);

/// <summary>What a level went through since it was saved or opened (<see cref="LevelChangeLog.Read"/>).</summary>
/// <param name="Since">When the level was saved or opened.</param>
/// <param name="Changes">The changes, oldest first.</param>
/// <param name="DroppedCount">The number of older changes that the log no longer keeps.</param>
public sealed record LevelChangeLogSnapshot(DateTimeOffset Since, IReadOnlyList<LevelChangeRecord> Changes, int DroppedCount);
