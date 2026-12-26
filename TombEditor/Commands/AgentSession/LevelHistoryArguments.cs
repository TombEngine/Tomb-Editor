#nullable enable

using System.ComponentModel;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>The arguments of <c>edit.history</c>. An entry is answered when every filter that is given matches it.</summary>
/// <param name="Text">Only the entries that hold every word of this text, or <see langword="null"/> for every entry.</param>
/// <param name="Author">Only the entries of this author, or <see langword="null"/> for those of everybody.</param>
/// <param name="Room">Only the changes that touched the room in this slot, or <see langword="null"/> for every entry.</param>
/// <param name="SinceSave">Whether to answer only what happened since the last save.</param>
/// <param name="InUndoHistory">Whether to answer only the steps that can still be undone or redone.</param>
/// <param name="Offset">The number of matching entries to skip, for the next page.</param>
/// <param name="Limit">The most entries to answer.</param>
public sealed record LevelHistoryArguments(
    [property: Description("Only the entries that hold every word of this text, in any case and order, in the title, the id of the command, the names of the rooms or the kinds of change; without it every entry.")] string? Text = null,
    [property: Description("Only the entries of this author: user or agent; without it those of everybody.")] string? Author = null,
    [property: Description("Only the changes that touched the room in this slot (the slot it had when the change was made); without it every entry.")] int? Room = null,
    [property: Description("True for only what was changed, undone or redone since the last save, or since the level was opened when it was not saved since; false by default.")] bool SinceSave = false,
    [property: Description("True for only the undo steps that are in the undo history now, so that they can be undone or redone; false by default.")] bool InUndoHistory = false,
    [property: Description("The number of matching entries to skip, to read the next page: the offset of the answer plus the entries it listed.")] int Offset = 0,
    [property: Description("The most entries to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);
