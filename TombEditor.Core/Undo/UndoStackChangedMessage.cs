namespace TombEditor.Undo;

/// <summary>
/// Sent on the messenger of the program after the undo history of the current level changed: a step was recorded, undone, redone or dropped, the history was cleared or got
/// another depth, or undo was blocked or released. One message is sent for each such change, also when the values that it carries stay the same, as the menus and the toolbar
/// read the history again on every change. A history whose level session ended sends nothing.
/// </summary>
/// <param name="UndoPossible">Whether a step can be undone now (<see langword="false"/> while undo is blocked).</param>
/// <param name="RedoPossible">Whether a step can be redone now (<see langword="false"/> while undo is blocked).</param>
/// <param name="UndoReversible">Whether the step that an undo plays can be redone afterwards.</param>
/// <param name="RedoReversible">Whether the step that a redo plays can be undone again afterwards.</param>
public sealed record UndoStackChangedMessage(bool UndoPossible, bool RedoPossible, bool UndoReversible, bool RedoReversible);
