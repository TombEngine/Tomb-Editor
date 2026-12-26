#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Undo;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>What <c>edit.history</c> answers: a page of the history of the level since it was opened, the newest entry first.</summary>
/// <param name="IsUnsaved">Whether the level is marked as unsaved.</param>
/// <param name="Opened">When the level was opened.</param>
/// <param name="LastSave">When the level was last saved, or <see langword="null"/>.</param>
/// <param name="LastSaveNumber">The number of the entry of the last save, or <see langword="null"/>.</param>
/// <param name="UnsavedCount">The number of changes in which the level differs from its file.</param>
/// <param name="UndoSteps">The number of steps that can be undone.</param>
/// <param name="RedoSteps">The number of steps that can be redone.</param>
/// <param name="EntryCount">The number of entries that the log keeps.</param>
/// <param name="DroppedCount">The number of entries that the log no longer keeps.</param>
/// <param name="Total">The number of entries that match the filter.</param>
/// <param name="Offset">The number of matching entries skipped before the page.</param>
/// <param name="Remaining">The number of matching entries after the page.</param>
/// <param name="Entries">The entries of the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LevelHistoryResult(
    [property: Description("Whether the level is marked as unsaved now. The mark stays when every change was undone: only a save removes it.")] bool IsUnsaved,
    [property: Description("When the level was opened or created: the history starts here. Local time of the user, as every time of the answer.")] string Opened,
    [property: Description("When the level was last saved; null when it was not saved since it was opened.")] string? LastSave,
    [property: Description("The number of the entry of the last save: every entry with a greater number is newer than the file. Null when the level was not saved since it was opened.")] int? LastSaveNumber,
    [property: Description("The number of changes in which the level differs from its file, whatever the filter: the entries with unsaved true.")] int UnsavedCount,
    [property: Description("The number of steps that Undo can take back now.")] int UndoSteps,
    [property: Description("The number of steps that Redo can bring back now.")] int RedoSteps,
    [property: Description("The number of entries of the history, whatever the filter.")] int EntryCount,
    [property: Description("The number of entries that are not listed any more, because the history keeps at most 2000. The oldest are dropped first, but never a step that can still be undone or redone.")] int DroppedCount,
    [property: Description("The number of entries that match the filter, on every page.")] int Total,
    [property: Description("The number of matching entries skipped before this page.")] int Offset,
    [property: Description("The number of matching entries after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The entries of this page, the newest first.")] IReadOnlyList<LevelHistoryEntry> Entries,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>One entry of the history of the level: an undo step, a change without one, or a save.</summary>
/// <param name="Number">The place of the entry in the history.</param>
/// <param name="Kind">What the entry is.</param>
/// <param name="Title">What happened.</param>
/// <param name="Author">Who did it.</param>
/// <param name="Time">When it happened.</param>
/// <param name="LastTime">When the change last went on.</param>
/// <param name="Command">The id of the command that made the step, or <see langword="null"/>.</param>
/// <param name="State">Whether the change is in the level now.</param>
/// <param name="Unsaved">Whether the level differs from its file in this change.</param>
/// <param name="InUndoHistory">Whether the step can still be undone or redone.</param>
/// <param name="LastPlayedBy">Who undid or redid the step last.</param>
/// <param name="Changes">The kinds of change with their counts.</param>
/// <param name="Rooms">The rooms that the change touched, at most <see cref="AgentSessionServices.MaxListedRooms"/>.</param>
/// <param name="RoomsLeft">The number of rooms that <paramref name="Rooms"/> does not list.</param>
public sealed record LevelHistoryEntry(
    [property: Description("The place of the entry in the history: 1 for the first one since the level was opened, then 2 and on. It stays the same.")] int Number,
    [property: Description("step for an undo step, change for a change that Undo cannot take back (such as a favorite of the content browser or a texture file that was loaded again), save for a save of the level.")] LevelHistoryEntryKind Kind,
    [property: Description("What happened: the name of the undo step as the Edit menu of the user shows it, or a few English words.")] string Title,
    [property: Description("Who did it: user or agent. A change that Tomb Editor makes by itself, such as loading a file again that changed on the disk, counts as the user's.")] string Author,
    [property: Description("When it happened.")] string Time,
    [property: Description("When the change last went on: when the same thing changed again without an undo step, or when the step was undone or redone. Otherwise the same as time.")] string LastTime,
    [property: Description("The id of the command that made the step, such as rooms.add; null for a gesture, a window, a change without an undo step and a save.")] string? Command,
    [property: Description("applied when the change is in the level now, undone when an undo took it back. A change without an undo step and a save are always applied.")] AgentStepState State,
    [property: Description("Whether the level differs from its file in this change: it was made or redone since the last save, or it is in the file and was undone since.")] bool Unsaved,
    [property: Description("Whether the step is still in the undo history, so that it can be undone or redone.")] bool InUndoHistory,
    [property: Description("Who undid or redid the step last: user or agent; null when nobody did.")] string? LastPlayedBy,
    [property: Description("What the change touched, by kind; the kinds are those of edit.session-summary.")] IReadOnlyList<AgentStepChange> Changes,
    [property: Description("The rooms that the change touched, in the order of their slots, at most 20.")] IReadOnlyList<AgentStepRoom> Rooms,
    [property: Description("The number of rooms that the change touched and that rooms does not list.")] int RoomsLeft);
