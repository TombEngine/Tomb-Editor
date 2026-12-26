namespace TombIDE.Fixtures;

/// <summary>
/// What a project reads as, in the shape of the expected-results JSON files, which were first written from the legacy classes.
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
