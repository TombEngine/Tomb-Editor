#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>What <c>edit.unsaved-changes</c> answers: a page of what changed in the level since it was saved or opened, the newest change first.</summary>
/// <param name="IsUnsaved">Whether the level is marked as unsaved.</param>
/// <param name="Since">When the level was saved or opened.</param>
/// <param name="ChangeCount">The number of changes that the log keeps.</param>
/// <param name="DroppedCount">The number of older changes that the log no longer keeps.</param>
/// <param name="Total">The number of changes that match the filter.</param>
/// <param name="Offset">The number of matching changes skipped before the page.</param>
/// <param name="Remaining">The number of matching changes after the page.</param>
/// <param name="Changes">The changes of the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record UnsavedChangesResult(
    [property: Description("Whether the level is marked as unsaved now. The mark stays when every change was undone: only a save removes it.")] bool IsUnsaved,
    [property: Description("When the level was last saved, or opened when it was not saved since: the list starts here. Local time of the user, as every time of the answer.")] string Since,
    [property: Description("The number of changes since then that the log keeps, whatever the filter.")] int ChangeCount,
    [property: Description("The number of older changes that are not listed any more, because the log keeps the newest 1000.")] int DroppedCount,
    [property: Description("The number of changes that match the filter, on every page.")] int Total,
    [property: Description("The number of matching changes skipped before this page.")] int Offset,
    [property: Description("The number of matching changes after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The changes of this page, the newest first.")] IReadOnlyList<UnsavedChange> Changes,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>One change of the level since it was saved or opened.</summary>
/// <param name="Number">The place of the change since the save.</param>
/// <param name="Title">What changed.</param>
/// <param name="Author">Who made the change.</param>
/// <param name="Time">When the change was made.</param>
/// <param name="LastTime">When the change last went on.</param>
/// <param name="IsUndoStep">Whether an undo step records the change.</param>
/// <param name="Command">The id of the command that made the step, or <see langword="null"/>.</param>
/// <param name="State">Whether the change is in the level now.</param>
/// <param name="MadeBeforeSave">Whether the step is older than the list, and only its undo or redo is not.</param>
/// <param name="InUndoHistory">Whether the step can still be undone or redone.</param>
/// <param name="LastPlayedBy">Who undid or redid the step last.</param>
/// <param name="Changes">The kinds of change with their counts.</param>
/// <param name="Rooms">The rooms that the change touched, at most <see cref="AgentSessionServices.MaxListedRooms"/>.</param>
/// <param name="RoomsLeft">The number of rooms that <paramref name="Rooms"/> does not list.</param>
public sealed record UnsavedChange(
    [property: Description("The place of the change since the level was saved: 1 for the first one, then 2 and on.")] int Number,
    [property: Description("What changed: the name of the undo step as the Edit menu of the user shows it, or for a change without an undo step a few English words.")] string Title,
    [property: Description("Who made the change: user or agent. A change that Tomb Editor makes by itself, such as loading a file again that changed on the disk, counts as the user's.")] string Author,
    [property: Description("When the change was made; for a step that was made before the save, when it was first undone or redone after it.")] string Time,
    [property: Description("When the change last went on: when the same thing changed again without an undo step, or when the step was undone or redone. Otherwise the same as time.")] string LastTime,
    [property: Description("Whether the change is an undo step. False for a change that Undo cannot take back, such as a favorite of the content browser or a texture file that was loaded again.")] bool IsUndoStep,
    [property: Description("The id of the command that made the step, such as rooms.add; null for a gesture, a window, and a change without an undo step.")] string? Command,
    [property: Description("applied when the change is in the level now, undone when an undo took it back. A change without an undo step is always applied.")] AgentStepState State,
    [property: Description("Whether the step was made before the level was saved (or is older than the list goes back) and only its undo or redo came after it. Its changes and rooms then tell what that undo or redo did.")] bool MadeBeforeSave,
    [property: Description("Whether the step is still in the undo history, so that it can be undone or redone.")] bool InUndoHistory,
    [property: Description("Who undid or redid the step last: user or agent; null when nobody did since the save.")] string? LastPlayedBy,
    [property: Description("What the change touched, by kind; the kinds are those of edit.session-summary.")] IReadOnlyList<AgentStepChange> Changes,
    [property: Description("The rooms that the change touched, in the order of their slots, at most 20.")] IReadOnlyList<AgentStepRoom> Rooms,
    [property: Description("The number of rooms that the change touched and that rooms does not list.")] int RoomsLeft);
