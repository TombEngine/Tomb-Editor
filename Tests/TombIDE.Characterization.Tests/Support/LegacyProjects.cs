using TombIDE.Fixtures;
using TombIDE.Shared.NewStructure;

namespace TombIDE.Characterization.Tests.Support;

/// <summary>
/// Reads a legacy project into the shape of the expected-results files.
/// </summary>
internal static class LegacyProjects
{
	public static ProjectSummary Summarize(FixtureProject fixture, IGameProject project) => new(
		project.Name,
		LegacyEngines.IdOf(project),
		fixture.Relative(project.LevelsDirectoryPath),
		fixture.Relative(project.GetScriptRootDirectory()),
		project.PluginsDirectoryPath is null ? null : fixture.Relative(project.PluginsDirectoryPath),
		project.DefaultGameLanguageName,
		[.. project.GameLanguageNames],
		[.. project.GetAllValidLevelProjects().Select(level => new LevelSummary(level.Name, fixture.Relative(level.DirectoryPath), level.TargetPrj2FileName))]);

	public static ProjectLayout Layout(FixtureProject fixture, IGameProject project) => new(
		project.DataFileExtension,
		fixture.Relative(project.GetEngineExecutableFilePath()),
		project.EngineExecutableFileName,
		fixture.Relative(project.GetEngineRootDirectoryPath()),
		fixture.Relative(project.MainScriptFilePath),
		fixture.Relative(project.GetDefaultGameLanguageFilePath()),
		fixture.Relative(project.GetScriptRootDirectory()),
		project.SupportsCustomScriptPaths,
		project.SupportsPlugins,
		Path.GetFileName(project.GetTrprojFilePath()),
		fixture.Relative(project.GetLauncherFilePath()),
		project.IsValid(out _),
		project.GetCurrentEngineVersion().ToString());

	/// <summary>
	/// Opens the V1 project file of a fixture the way the application does.
	/// </summary>
	public static IGameProject Open(FixtureProject fixture)
		=> GameProjectBase.FromTrproj(fixture.TrprojPath);
}
