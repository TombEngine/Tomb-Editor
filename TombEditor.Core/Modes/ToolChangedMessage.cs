namespace TombEditor.Modes;

/// <summary>
/// Sent on the messenger of the program after the tool of the editor changed (<see cref="IModeService.SelectTool"/>, or a switch of the mode that brought back the tool of
/// that mode).
/// </summary>
/// <param name="Previous">The tool before the change.</param>
/// <param name="Current">The tool after the change.</param>
public sealed record ToolChangedMessage(EditorTool Previous, EditorTool Current);
