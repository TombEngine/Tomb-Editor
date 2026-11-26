using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Fixtures;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Turns a generated fixture project into the objects of Core, and into the shapes of the expected-results files.
/// </summary>
internal static class Documents
{
	/// <summary>
	/// The document that a V1 project of the fixture migrates to: the same name, engine, levels folder and levels, with stored paths.
	/// </summary>
	public static ProjectDocument From(FixtureProject fixture)
	{
		EngineDefinition engine = EngineCatalog.BuiltIn.Get(fixture.EngineId);

		return new ProjectDocument
		{
			Name = fixture.Name,
			Engine = fixture.EngineId,
			LevelsFolder = fixture.Options.LevelsFolderName,
			ScriptFolder = engine.Script.AllowsCustomFolder ? fixture.ScriptFolder : null,
			PluginsFolder = engine.Features.PluginsFolder,
			LaunchFile = fixture.LauncherPath ?? Path.GetFileName(fixture.ExecutablePath),
			Levels = [.. fixture.Levels.Select(level => new LevelEntry(level.Name, StoredPath.From(fixture.Absolute(level.Folder), fixture.Root), level.StartupFile))]
		};
	}

	/// <summary>
	/// The project of a fixture, with the project file named after the sanitized project name.
	/// </summary>
	public static Project ProjectOf(FixtureProject fixture)
		=> new(fixture.Absolute(fixture.Name + ".trproj"), From(fixture), EngineCatalog.BuiltIn.Get(fixture.EngineId));

	/// <summary>
	/// What a project reads as, in the shape of the expected-results files: paths relative to the project folder.
	/// </summary>
	public static ProjectSummary Summarize(FixtureProject fixture, Project project) => new(
		project.Name,
		project.Document.Engine,
		fixture.Relative(project.LevelsDirectory),
		fixture.Relative(project.ScriptDirectory),
		project.PluginsDirectory is null ? null : fixture.Relative(project.PluginsDirectory),
		project.Document.DefaultLanguage,
		[.. project.Document.Languages],
		[.. project.ListLevels().Select(level => new LevelSummary(level.Name, fixture.Relative(level.Directory), level.StartupFile))]);
}
