namespace TombIDE.Fixtures;

/// <summary>
/// What the project detection finds in a project folder. Every path is relative to the project folder.
/// </summary>
/// <param name="Engine">The engine id that the detection reports.</param>
/// <param name="EngineExecutable">The engine executable that it found.</param>
/// <param name="Launcher">The file that launches the game: the launcher, or the engine executable when there is none.</param>
/// <param name="ProjectName">The name of the project, which is the name of the project folder.</param>
/// <param name="LevelsDirectory">The levels folder.</param>
/// <param name="ScriptDirectory">The script folder.</param>
/// <param name="PluginsDirectory">The plugins folder, or <see langword="null"/> for an engine without plugins.</param>
/// <param name="KnownGap">When the result is wrong for the fixture's engine, a short note on why; the value is what the legacy code reported, and the tests of Core expect the corrected engine.</param>
public sealed record DetectionResult(
	string Engine,
	string EngineExecutable,
	string Launcher,
	string ProjectName,
	string LevelsDirectory,
	string ScriptDirectory,
	string? PluginsDirectory,
	string? KnownGap = null);
