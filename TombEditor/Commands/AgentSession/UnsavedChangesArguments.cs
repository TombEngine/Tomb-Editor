#nullable enable

using System.ComponentModel;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Commands.AgentSession;

/// <summary>The arguments of <c>edit.unsaved-changes</c>.</summary>
/// <param name="Author">Only the changes of this author, or <see langword="null"/> for every change.</param>
/// <param name="Room">Only the changes that touched the room in this slot, or <see langword="null"/> for every change.</param>
/// <param name="Offset">The number of matching changes to skip, for the next page.</param>
/// <param name="Limit">The most changes to answer.</param>
public sealed record UnsavedChangesArguments(
    [property: Description("Only the changes of this author: user or agent; without it the changes of everybody.")] string? Author = null,
    [property: Description("Only the changes that touched the room in this slot (the slot it had when the change was made); without it every change.")] int? Room = null,
    [property: Description("The number of matching changes to skip, to read the next page: the offset of the answer plus the changes it listed.")] int Offset = 0,
    [property: Description("The most changes to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);
