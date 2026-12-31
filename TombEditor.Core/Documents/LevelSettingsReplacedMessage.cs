using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent on the messenger of the program last when new settings were applied to the level of the current level session (<see cref="ILevelDocument.UpdateLevelSettings"/>) and the
/// settings object of the level is another one: by an undo, by the level settings window or by the removal of resources. A tool that keeps a list of the settings drops it,
/// because the list belongs to the previous settings and edits of it do not reach the level. It is not sent when the level keeps its settings object.
/// </summary>
/// <param name="Previous">The settings object that the level had before.</param>
/// <param name="Current">The settings object that the level has now.</param>
public sealed record LevelSettingsReplacedMessage(LevelSettings Previous, LevelSettings Current);
