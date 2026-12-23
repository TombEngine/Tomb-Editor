#nullable enable

namespace WadTool.Editors;

/// <summary>
/// Sent on the messenger of an editor after its undo stack changed: a step was pushed, undone or redone, or the stack was cleared (the mesh editor clears it whenever another
/// mesh is selected). The window of the editor enables its Undo and Redo buttons from it.
/// </summary>
/// <param name="UndoPossible">Whether the stack holds a step to undo.</param>
/// <param name="RedoPossible">Whether the stack holds a step to redo.</param>
public sealed record UndoStackChangedMessage(bool UndoPossible, bool RedoPossible);
