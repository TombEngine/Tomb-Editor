namespace TombEditor.Modes;

/// <summary>
/// Sent on the messenger of the program after the action that the user performs changed (<see cref="IModeService.SetAction"/>).
/// </summary>
/// <param name="Previous">The action before the change, or <see langword="null"/> for none.</param>
/// <param name="Current">The action after the change, or <see langword="null"/> for none.</param>
public sealed record ActionChangedMessage(IEditorAction? Previous, IEditorAction? Current);
