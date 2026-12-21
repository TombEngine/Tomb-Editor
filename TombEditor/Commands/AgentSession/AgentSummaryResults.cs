#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>What <c>edit.session-summary</c> answers: a page of the undo steps of the agent session, oldest first, and the counts of the whole session.</summary>
/// <param name="SessionOpen">Whether an agent session is open.</param>
/// <param name="StepCount">The number of steps of the session that the journal keeps.</param>
/// <param name="AppliedCount">How many of them are applied.</param>
/// <param name="UndoneCount">How many of them are undone.</param>
/// <param name="DroppedCount">The number of older steps of the session that the journal no longer keeps.</param>
/// <param name="Total">The number of steps that match the filter.</param>
/// <param name="Offset">The number of matching steps skipped before the page.</param>
/// <param name="Remaining">The number of matching steps after the page.</param>
/// <param name="Steps">The steps of the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record AgentSummaryResult(
    [property: Description("Whether an agent session is open now. A session starts when the first agent connects and ends when the last one leaves; the steps of the session that ended stay listed until the next one starts.")] bool SessionOpen,
    [property: Description("The number of undo steps that agents made in this session and that the journal keeps, whatever the filter.")] int StepCount,
    [property: Description("How many steps of the session are applied: their changes are in the level now.")] int AppliedCount,
    [property: Description("How many steps of the session are undone: an undo took their changes back.")] int UndoneCount,
    [property: Description("The number of older steps of the session that are not listed any more, because the journal keeps the newest 1000; their numbers come before the first listed number.")] int DroppedCount,
    [property: Description("The number of steps that match the filter, on every page.")] int Total,
    [property: Description("The number of matching steps skipped before this page.")] int Offset,
    [property: Description("The number of matching steps after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The steps of this page, oldest first, in the order they were made.")] IReadOnlyList<AgentStepEntry> Steps,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes, such as when a step is undone.")] string Fingerprint);

/// <summary>One undo step that an agent made in this session.</summary>
/// <param name="Number">The place of the step in the session.</param>
/// <param name="Title">The name of the step.</param>
/// <param name="Command">The id of the command that made the step, or <c>run_batch</c> for a batch.</param>
/// <param name="State">Whether the changes of the step are in the level now.</param>
/// <param name="InUndoHistory">Whether the step can still be undone or redone.</param>
/// <param name="UndoCount">How many times the step was undone.</param>
/// <param name="RedoCount">How many times the step was redone.</param>
/// <param name="LastPlayedBy">Who undid or redid the step last.</param>
/// <param name="Changes">The kinds of change of the step with their counts.</param>
/// <param name="Rooms">The rooms that the step changed, at most <see cref="AgentSessionServices.MaxListedRooms"/>.</param>
/// <param name="RoomsLeft">The number of rooms that <paramref name="Rooms"/> does not list.</param>
public sealed record AgentStepEntry(
    [property: Description("The place of the step in the session: 1 for the first step an agent made in it, then 2 and on, in the order they were made.")] int Number,
    [property: Description("The name of the step as the Edit menu of the user shows it: \"Agent: \" and the title of its command, or of its batch.")] string Title,
    [property: Description("The id of the command that made the step, such as rooms.add; run_batch for a batch, which holds the edits of every command of the batch; null when it is not known.")] string? Command,
    [property: Description("applied when the changes of the step are in the level now (never undone, or redone after its last undo), undone when an undo took them back.")] AgentStepState State,
    [property: Description("Whether the step is still in the undo history: an applied step can then be undone (edit.undo-own takes it back while it and the steps after it are yours), an undone one redone by the user. False when it left the history: the level was replaced or its history cleared, the step became older than the undo depth, a newer step ended the redo list that held it, or the level changed so that it could not be played back.")] bool InUndoHistory,
    [property: Description("How many times the step was undone since it was made, by the user or by an agent.")] int UndoCount,
    [property: Description("How many times the step was redone since it was made.")] int RedoCount,
    [property: Description("Who undid or redid the step last: user or agent; null when it was never undone.")] string? LastPlayedBy,
    [property: Description("What the step changed, by kind, as it was made: geometry (rooms whose floors, ceilings, walls or face textures changed), roomProperties (rooms whose flags, light, name, flip group or portal opacity changed), roomsAdded, roomsMoved, roomsRestructured (rooms deleted, split, merged, cropped, transformed or flipped), objectsAdded, objectsDeleted (objects and triggers), objectsMoved, objectsChanged, levelSettings, eventSets, luaNames and other. Kinds that the step did not change are left out.")] IReadOnlyList<AgentStepChange> Changes,
    [property: Description("The rooms that the step changed, in the order of their slots, at most 20.")] IReadOnlyList<AgentStepRoom> Rooms,
    [property: Description("The number of rooms that the step changed and that rooms does not list.")] int RoomsLeft);

/// <summary>A kind of change of a step, with its count.</summary>
/// <param name="Kind">The kind of change.</param>
/// <param name="Count">The number of things changed.</param>
public sealed record AgentStepChange(
    [property: Description("The kind of change.")] UndoChangeKind Kind,
    [property: Description("How many things the step changed of this kind: rooms for the kinds of rooms, objects and triggers for the kinds of objects (one per change the step recorded), 1 for levelSettings, eventSets and luaNames.")] int Count);

/// <summary>A room that a step changed, as it was when the step was made.</summary>
/// <param name="Slot">The slot of the room, or <see langword="null"/> when the step deleted it.</param>
/// <param name="Name">The name of the room.</param>
public sealed record AgentStepRoom(
    [property: Description("The slot of the room when the step was made, or null when the room was not in the level after the step (the step deleted it or merged it away). A later step can move rooms to other slots: read rooms.list for the slots of now.")] int? Slot,
    [property: Description("The name of the room when the step was made.")] string Name);
