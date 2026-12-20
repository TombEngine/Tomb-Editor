using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.Studio;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Studio;

/// <summary>
/// The hosting contract of the Scripting Studio over a session: the engine id and the script profile come from the engine data of the project, the folders are the ones that the
/// project resolves, and the levels follow the project file while the session lives.
/// </summary>
[TestClass]
public class ProjectSessionScriptingSourceTests
{
	// The profile that the scripts of each engine are read with: what the table of the studio said before the contract carried it.
	private static readonly Dictionary<string, string> s_profiles = new()
	{
		[EngineIds.Ten] = "ten",
		[EngineIds.Trle] = "tr4",
		[EngineIds.Trng] = "trng",
		[EngineIds.Trngce] = "trngce",
		[EngineIds.Tr1x] = "trx",
		[EngineIds.Tr2x] = "trx",
		[EngineIds.Tr3x] = "trx",
		[EngineIds.Tr2Main] = "tr2",
		[EngineIds.Tomb3] = "tr3"
	};

	public static IEnumerable<object[]> AllEngines
		=> EngineIds.All.Select(static id => new object[] { id });

	[TestMethod]
	[DynamicData(nameof(AllEngines))]
	public void TheEngineIdAndTheScriptProfile_ComeFromTheEngineDataOfTheProject(string engineId)
	{
		using var parts = new ShellParts();
		ProjectSessionViewModel session = parts.OpenAsync("Profile " + engineId, engineId).GetAwaiter().GetResult();

		var source = new ProjectSessionScriptingSource(session.Session);

		Assert.AreEqual(engineId, source.EngineId);
		Assert.AreEqual(s_profiles[engineId], source.ScriptProfileId);
		Assert.AreEqual(session.Session.Project.Engine.ScriptProfile, source.ScriptProfileId, "The profile is the one that the engine record names.");
	}

	[TestMethod]
	[DynamicData(nameof(AllEngines))]
	public void TheFolders_AreTheOnesThatTheProjectResolves(string engineId)
	{
		using var parts = new ShellParts();
		ProjectSessionViewModel session = parts.OpenAsync("Folders " + engineId, engineId).GetAwaiter().GetResult();
		Project project = session.Session.Project;

		var source = new ProjectSessionScriptingSource(session.Session);

		Assert.AreEqual(project.Root, source.ProjectRoot);
		Assert.AreEqual(project.ScriptDirectory, source.ScriptFolder);
		Assert.AreEqual(project.EngineRoot, source.EngineFolder);
		Assert.AreEqual(project.FindEngineExecutable(), source.EngineExecutable);
		Assert.AreEqual(project.FindMainScript(), source.MainScriptFile);
		Assert.AreEqual(project.FindDefaultLanguageFile(), source.DefaultLanguageFile);
		Assert.AreEqual(project.Name, source.DisplayName);
		CollectionAssert.AreEqual(project.Document.Languages.ToArray(), source.GameLanguageNames.ToArray());
	}

	[TestMethod]
	public void OnlyAnEngineWithPluginsHasAPluginsFolder()
	{
		using var parts = new ShellParts();
		ProjectSessionViewModel withPlugins = parts.OpenAsync("With Plugins", EngineIds.Trng).GetAwaiter().GetResult();
		ProjectSessionViewModel without = parts.OpenAsync("Without Plugins", EngineIds.Ten).GetAwaiter().GetResult();

		var plugins = new ProjectSessionScriptingSource(withPlugins.Session);
		var none = new ProjectSessionScriptingSource(without.Session);

		Assert.IsNotNull(plugins.PluginsFolder);
		Assert.AreEqual(withPlugins.Session.Project.PluginsDirectory, plugins.PluginsFolder);
		Assert.IsNull(none.PluginsFolder, "An engine without plugins gives the studio no folder.");
	}

	[TestMethod]
	public void AnEngineVersionThatCannotBeRead_IsUnknownAndNeverThrows()
	{
		using var parts = new ShellParts();
		ProjectSessionViewModel session = parts.OpenAsync("No Version", EngineIds.Tr1x).GetAwaiter().GetResult();

		var source = new ProjectSessionScriptingSource(session.Session);

		Version? version = source.EngineVersion;

		Assert.IsTrue(version is null || version.Major > 0 || version.Minor > 0, "An unknown version is null, never 0.0.");
	}

	[TestMethod]
	public void TheSourceFollowsTheProjectOfTheSession_TheNameAndTheLevelsThatAreThere()
	{
		using var parts = new ShellParts();
		ProjectSessionViewModel session = parts.OpenAsync("Following", EngineIds.Trle).GetAwaiter().GetResult();
		Project project = session.Session.Project;
		var source = new ProjectSessionScriptingSource(session.Session);

		string temple = Path.Combine(project.LevelsDirectory, "Temple");

		_ = Directory.CreateDirectory(temple);

		_ = session.Session.UpdateDocumentAsync(document => document with
		{
			Name = "Following Renamed",
			Levels = [new LevelEntry("Temple", "Levels/Temple", null), new LevelEntry("Gone", "Levels/Gone", null)]
		}).GetAwaiter().GetResult();

		Assert.AreEqual("Following Renamed", source.DisplayName);
		string[] names = [.. source.Levels.Select(static level => level.Name)];

		CollectionAssert.Contains(names, "Temple");
		CollectionAssert.DoesNotContain(names, "Gone", "A level whose folder is gone is not a level for the scripts.");
		Assert.AreEqual(Path.TrimEndingDirectorySeparator(temple), Path.TrimEndingDirectorySeparator(source.Levels.Single(static level => level.Name == "Temple").DirectoryPath));
	}
}
