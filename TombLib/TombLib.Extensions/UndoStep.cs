namespace TombLib.Extensions;

/// <summary>
/// A step of the undo list of the open file.
/// </summary>
/// <param name="Title">The text of the step as the undo list shows it.</param>
/// <param name="IsOwn">Whether the step comes from the extension that asks: from a command, a tool or a group of it, or from one of its edits.</param>
public sealed record UndoStep(string Title, bool IsOwn);
