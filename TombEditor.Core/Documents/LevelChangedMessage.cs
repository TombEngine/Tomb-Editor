namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program each time the level of the current level session is marked as changed (<see cref="ILevelDocument.MarkChanged"/>), whatever the change was and also when the
/// level had unsaved changes before. It comes often and says nothing about the change: who needs to know more listens to the messages of the changes (<see cref="ILevelChange"/>).
/// </summary>
/// <param name="IsChoice">Whether only a choice changed that the level keeps for the user (<see cref="ILevelDocument.MarkChoiceChanged"/>).</param>
public sealed record LevelChangedMessage(bool IsChoice = false);
