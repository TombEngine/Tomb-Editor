namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program after the user saved the level of the current level session. An automatic backup sends none.
/// </summary>
public sealed record LevelSavedMessage;
