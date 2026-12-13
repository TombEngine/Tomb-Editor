using System.IO.Compression;
using TombIDE.Core;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Studio;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.PluginManagerPages;

/// <summary>
/// The plugins of a project are set up when the project opens (the files step of the start), not when the Plugins page is first shown: a plugin that was added or updated outside the IDE is
/// in the engine folder before the game starts. The real plugin service works on a TRNG project that was generated in a temporary folder.
/// </summary>
[TestClass]
public class PluginSetupAtStartTests
{
	private readonly RecordingScriptRequests _scripts = new();

	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
	{
		_parts = new ShellParts(static self => self.StandardPages());
		_parts.Studios.Configure = studio => studio.ScriptRequests = _scripts;

		_ = Directory.CreateDirectory(_parts.Workspace.PathOf("ide/NGC"));
	}

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private EngineProjectPreparation CreatePreparation()
	{
		var resources = new IdeResources(_parts.Workspace.PathOf("templates"), _parts.Workspace.PathOf("assets"), _parts.Workspace.PathOf("api"));

		return new EngineProjectPreparation(new EngineQuirkProvider(), resources, new PluginSetup(_parts.Plugins, _parts.StatusBar, _parts.Text));
	}

	private static string PluginsFolderOf(Project project)
		=> project.PluginsDirectory ?? throw new AssertFailedException("The project has no plugins folder.");

	private static string WritePlugin(Project project, string name, string dllText)
		=> FixtureProjects.WriteText(Path.Combine(PluginsFolderOf(project), name), name + ".dll", dllText);

	[TestMethod]
	public async Task APluginChangedOutsideTheIde_IsCopiedIntoTheEngineFolderWhenTheProjectStarts_WithoutTheirPluginsPage()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		Project project = session.Session.Project;
		string deployed = Path.Combine(project.EngineRoot, "plugin_lanterns.dll");

		_ = WritePlugin(project, "plugin_lanterns", "dll v1");

		await CreatePreparation().PrepareAsync(session.Session);

		Assert.AreEqual("dll v1", File.ReadAllText(deployed));

		// The plugin is updated by hand in the plugins folder, while the IDE is closed.
		File.WriteAllText(Path.Combine(PluginsFolderOf(project), "plugin_lanterns", "plugin_lanterns.dll"), "dll v2");

		await CreatePreparation().PrepareAsync(session.Session);

		Assert.AreEqual("dll v2", File.ReadAllText(deployed));
	}

	[TestMethod]
	public async Task AStartedSession_TellsTheStudioAboutThePlugins_AsThePageDoes()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		_scripts.Calls.Clear();

		Assert.IsTrue(await session.StartAsync());

		CollectionAssert.Contains(_scripts.Calls, "plugins changed");
	}

	[TestMethod]
	public async Task ThePluginsOfAnOlderInstall_AreTakenOnce_NotOverWhatTheUserChangedAfterwards()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		Project project = session.Session.Project;
		string archive = Path.Combine(project.EngineRoot, "plugins.parc");

		_ = FixtureProjects.WriteText(project.EngineRoot, "plugin_old.dll", "engine copy");

		using (ZipArchive zip = ZipFile.Open(archive, ZipArchiveMode.Create))
		{
			using var writer = new StreamWriter(zip.CreateEntry("plugin_old\\plugin_old.dll").Open());

			writer.Write("archive copy");
		}

		await CreatePreparation().PrepareAsync(session.Session);

		string taken = Path.Combine(PluginsFolderOf(project), "plugin_old", "plugin_old.dll");

		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Migration.One(1)");
		Assert.AreEqual("archive copy", File.ReadAllText(taken));

		File.WriteAllText(taken, "changed by the user");
		_parts.StatusBar.Report("cleared");

		await CreatePreparation().PrepareAsync(session.Session);

		Assert.AreEqual("changed by the user", File.ReadAllText(taken), "The archive is taken once: the plugins folder has files now.");
		Assert.AreEqual("cleared", _parts.StatusBar.Message, "Nothing was taken the second time.");
	}

	[TestMethod]
	public async Task AProjectOfAnEngineWithoutPlugins_RunsNothing()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		Assert.IsNull(session.Session.Project.PluginsDirectory);

		await CreatePreparation().PrepareAsync(session.Session);

		Assert.IsFalse(_parts.StatusBar.Message.Contains("PluginManager", StringComparison.Ordinal));
		Assert.IsFalse(Directory.Exists(_parts.Workspace.PathOf("ide/TRNG Plugins")));
	}

	[TestMethod]
	public async Task APluginThatCannotBeDeployed_IsReportedInTheStatusBar_AndTheProjectStillOpens()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		Project project = session.Session.Project;
		string deployed = Path.Combine(project.EngineRoot, "plugin_busy.dll");

		_ = WritePlugin(project, "plugin_busy", "new");
		File.WriteAllText(deployed, "in use");

		using (new FileStream(deployed, FileMode.Open, FileAccess.Read, FileShare.None))
			await CreatePreparation().PrepareAsync(session.Session);

		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Refresh.NotDeployed");
	}
}
