namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program when what the program shows about the file of the level is read again: another level was opened, the level was saved in another file, the
/// settings of the level name another file, or a file left the list of recent files. The name is <c>LevelFilePath</c> of the settings of the level.
/// </summary>
/// <remarks>It is no change of the level (<see cref="ILevelChange"/>), so it leaves the level marked as saved.</remarks>
public sealed record LevelFileNameChangedMessage;
