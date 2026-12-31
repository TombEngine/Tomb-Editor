namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program each time the level of the current level session is marked as changed (<see cref="ILevelDocument.MarkChanged"/>), whatever the change was and also when the
/// level had unsaved changes before. It comes often; who needs only one kind of change listens to the message of that change (<see cref="ILevelChange"/>).
/// </summary>
/// <param name="Change">The change that is announced next, or <see langword="null"/> when the level was only marked, as for its settings.</param>
/// <param name="IsChoice">Whether only a choice changed that the level keeps for the user (<see cref="ILevelDocument.MarkChoiceChanged"/>).</param>
public sealed record LevelChangedMessage(ILevelChange? Change = null, bool IsChoice = false);
