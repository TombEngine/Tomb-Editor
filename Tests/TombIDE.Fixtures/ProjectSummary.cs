namespace TombIDE.Fixtures;

/// <summary>
/// What a project reads as: the same shape for the legacy classes and for the current ones, so that one JSON file is the expected result of both.
/// Every path is relative to the project folder.
/// </summary>
public sealed record ProjectSummary(
	string Name,
	string Engine,
	string LevelsDirectory,
	string ScriptDirectory,
	string? PluginsDirectory,
	string DefaultLanguage,
	IReadOnlyList<string> Languages,
	IReadOnlyList<LevelSummary> Levels);

/// <summary>
/// A level of a <see cref="ProjectSummary"/>.
/// </summary>
public sealed record LevelSummary(string Name, string Folder, string? StartupFile);
