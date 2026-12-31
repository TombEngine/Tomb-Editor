namespace TombEditor.Modes;

/// <summary>
/// Sent on the messenger of the program after the mode of the editor changed (<see cref="IModeService.SwitchMode"/>). When it is sent, the reactions of the switch have run: the
/// tool of the new mode is selected, and the selected sectors are discarded when the settings ask for it.
/// </summary>
/// <param name="Previous">The mode before the change.</param>
/// <param name="Current">The mode after the change.</param>
public sealed record ModeChangedMessage(EditorMode Previous, EditorMode Current);
