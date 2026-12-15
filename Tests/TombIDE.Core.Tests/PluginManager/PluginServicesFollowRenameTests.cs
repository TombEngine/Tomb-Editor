using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Sessions;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.PluginManager;

/// <summary>
/// The plugin services work on the project of the session as it is when the work starts (plan step 7.1, the rule of the phase 5 checkpoint): a service that is given a function for the project asks
/// it again when the files are about to be written, so a rename of the project that moved its folder meanwhile does not send the plugin into the old folder, and a plugin that the list read before
/// the move is still found. The recycle bin is a recorder.
/// </summary>
[TestClass]
public class PluginServicesFollowRenameTests
{
	private readonly ProjectDocumentWriter _documents = new(EngineCatalog.BuiltIn);

	private FixtureWorkspace _workspace = null!;
	private ProjectSessionManager _manager = null!;
	private FakeRecycler _recycler = null!;
	private PluginService _service = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_manager = new ProjectSessionManager(new ProjectOpener(EngineCatalog.BuiltIn), new ProjectLockService(), _documents);
		_recycler = new FakeRecycler();
		_service = new PluginService(new ToolkitArchiveExtractor(), _recycler, new PluginServiceOptions(_workspace.PathOf("ide/NGC"), _workspace.PathOf("ide/TRNG Plugins")));

		_ = Directory.CreateDirectory(_workspace.PathOf("ide/NGC"));
	}

	[TestCleanup]
	public void Delete()
	{
		_manager.DisposeAsync().AsTask().GetAwaiter().GetResult();
		_workspace.Dispose();
	}

	private async Task<(ProjectSession Session, Project Stale)> OpenRenamedAsync()
	{
		SessionOpenResult opened = await _manager.OpenAsync(_workspace.CreateProject(EngineIds.Trng, name: "Before Rename").TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open: " + opened.Status);
		Project stale = session.Project;

		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		Assert.IsFalse(Directory.Exists(stale.Root), "The rename moved the project folder.");
		Assert.AreNotEqual(stale.Root, session.Project.Root);

		return (session, stale);
	}

	private static string WritePlugin(Project project, string name, string? displayName = null)
	{
		string folder = Path.Combine(project.PluginsDirectory!, name);

		_ = FixtureProjects.WriteText(folder, name + ".dll", "library of " + name);

		if (displayName is not null)
			_ = FixtureProjects.WriteText(folder, name + ".btn", "NAME#" + displayName);

		return folder;
	}

	private string MakeZip(string name)
		=> Zips.Write(_workspace.PathOf("zips/" + name + ".zip"), [(name + ".dll", "library of " + name), (name + ".btn", "NAME#Lantern Light Effects"), (name + ".script", "script of " + name)]);

	[TestMethod]
	public async Task AnInstallThatLookedAtTheProjectBeforeARenameIsWrittenToTheRenamedProject()
	{
		(ProjectSession session, Project stale) = await OpenRenamedAsync();
		int calls = 0;

		PluginInstallResult result = await _service.InstallAsync(() => calls++ == 0 ? stale : session.Project, new PluginSource(MakeZip("plugin_lanterns"), PluginSourceKind.Archive));

		string pluginFolder = Path.Combine(session.Project.PluginsDirectory!, "plugin_lanterns");

		Assert.AreEqual(pluginFolder, result.Plugin.FolderPath);
		Assert.IsTrue(File.Exists(Path.Combine(pluginFolder, "plugin_lanterns.dll")));
		Assert.IsTrue(File.Exists(Path.Combine(session.Project.EngineRoot, "plugin_lanterns.dll")), "The library is deployed into the engine folder of the renamed project.");
		Assert.IsTrue(result.Plugin.IsDeployed);
		Assert.IsNull(result.DeployWarning);
		Assert.IsFalse(Directory.Exists(stale.Root), "The install did not bring the old folder back.");
		Assert.AreEqual("plugin_lanterns", result.Script.PluginName);
	}

	[TestMethod]
	public async Task TheListTheInitializationAndTheDeployFollowARenameToo()
	{
		(ProjectSession session, Project stale) = await OpenRenamedAsync();

		_ = WritePlugin(session.Project, "plugin_zebra", "Zebra Crossing");
		_ = WritePlugin(session.Project, "plugin_ant");

		int calls = 0;
		IReadOnlyList<PluginInfo> listed = await _service.ListAsync(() => calls++ == 0 ? stale : session.Project);

		CollectionAssert.AreEqual(new[] { "plugin_ant.dll", "Zebra Crossing" }, listed.Select(static plugin => plugin.Name).ToArray());

		calls = 0;

		PluginDeployResult deployed = await _service.DeployAsync(() => calls++ == 0 ? stale : session.Project);

		CollectionAssert.AreEquivalent(new[] { "plugin_ant.dll", "plugin_zebra.dll" }, deployed.DeployedLibraries.ToArray());
		Assert.IsTrue(File.Exists(Path.Combine(session.Project.EngineRoot, "plugin_zebra.dll")));

		// The initialization asks for the project once, when it starts, and works on that one.
		PluginMigrationResult migrated = await _service.InitializeAsync(() => session.Project);

		Assert.IsFalse(migrated.HasPlugins, "A plugins folder that has files is left alone.");
		Assert.IsFalse(Directory.Exists(stale.Root), "Nothing was brought back into the old folder.");
	}

	[TestMethod]
	public async Task APluginThatTheListReadBeforeTheFolderMovedIsRemovedFromTheRenamedProject()
	{
		SessionOpenResult opened = await _manager.OpenAsync(_workspace.CreateProject(EngineIds.Trng, name: "Before Rename").TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open.");

		_ = WritePlugin(session.Project, "plugin_lanterns", "Lantern Light Effects");

		PluginInfo staleInfo = (await _service.ListAsync(session.Project)).Single();

		_ = await _service.DeployAsync(session.Project);
		_ = await session.RenameAsync(new ProjectRenamer(), "After Rename", renameFolder: true);

		Assert.IsFalse(Directory.Exists(staleInfo.FolderPath), "The list holds a folder that moved.");

		PluginRemoveResult removed = await _service.RemoveAsync(() => session.Project, staleInfo);

		Assert.AreEqual("Lantern Light Effects", removed.RemovedName);
		Assert.IsFalse(Directory.Exists(Path.Combine(session.Project.PluginsDirectory!, "plugin_lanterns")));
		Assert.IsFalse(File.Exists(Path.Combine(session.Project.EngineRoot, "plugin_lanterns.dll")), "The deployed library of the renamed project goes too.");
		CollectionAssert.AreEquivalent(
			new[] { Path.Combine(session.Project.EngineRoot, "plugin_lanterns.dll"), Path.Combine(session.Project.PluginsDirectory!, "plugin_lanterns") },
			_recycler.Recycled);
	}

	[TestMethod]
	public async Task AFolderThatOnlyHasTheNameOfAPluginIsNotTakenForIt()
	{
		(ProjectSession session, Project stale) = await OpenRenamedAsync();

		_ = WritePlugin(session.Project, "plugin_lanterns");

		// The record names the folder of a plugin that the renamed project has, with another library: it is not that plugin.
		var other = new PluginInfo(Path.Combine(stale.PluginsDirectory!, "plugin_lanterns", "plugin_other.dll"), Path.Combine(stale.PluginsDirectory!, "plugin_lanterns"), null, null, null, IsDeployed: false);

		PluginException exception = await Assert.ThrowsExceptionAsync<PluginException>(() => _service.RemoveAsync(() => session.Project, other));

		Assert.AreEqual(PluginProblem.RemoveFailed, exception.Problem);
		Assert.AreEqual(0, _recycler.Recycled.Count);
		Assert.IsTrue(Directory.Exists(Path.Combine(session.Project.PluginsDirectory!, "plugin_lanterns")));
	}

	[TestMethod]
	public async Task TheProgressSaysThatCancelingStopsTheInstallOnlyUntilTheFilesAreCopiedIntoTheProject()
	{
		SessionOpenResult opened = await _manager.OpenAsync(_workspace.CreateProject(EngineIds.Trng, name: "Progress").TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open.");
		var reports = new List<PluginProgress>();

		_ = await _service.InstallAsync(() => session.Project, new PluginSource(MakeZip("plugin_lanterns"), PluginSourceKind.Archive), new ImmediateProgress<PluginProgress>(reports.Add));

		Assert.IsTrue(reports.Count >= 3);
		Assert.AreEqual(PluginStep.Reading, reports[0].Step);
		Assert.IsTrue(reports[0].CanCancel);

		// The copy into the staging folder ends at 0.8, and the copy into the project starts there: the last report at that fraction is the one that says canceling is off.
		PluginProgress committed = reports.Last(static report => report is { Step: PluginStep.Copying, Fraction: >= 0.8 });

		Assert.IsFalse(committed.CanCancel, "From the copy into the project on the token is not looked at.");
		Assert.IsTrue(reports.Where(static report => report.Fraction < 0.8).All(static report => report.CanCancel));
		Assert.IsTrue(reports.Where(static report => report.Step == PluginStep.Deploying).All(static report => !report.CanCancel));
		Assert.AreEqual(1.0, reports[^1].Fraction, 0.0001);
	}

	[TestMethod]
	public async Task APluginWhosePathsAreLongerThanTheLimitOfTheOldApisIsInstalledOrRefusedWithoutChangingTheProject()
	{
		SessionOpenResult opened = await _manager.OpenAsync(_workspace.CreateProject(EngineIds.Trng, name: "Long Paths").TrprojPath);
		ProjectSession session = opened.Session ?? throw new AssertFailedException("The project did not open.");
		string deep = string.Join('/', new string('a', 90), new string('b', 90), new string('c', 90), "readme.txt");
		string zip = Zips.Write(_workspace.PathOf("zips/plugin_deep.zip"), [("plugin_deep.dll", "library"), ("docs/" + deep, "text")]);
		string pluginFolder = Path.Combine(session.Project.PluginsDirectory!, "plugin_deep");

		Assert.IsTrue(Path.Combine(pluginFolder, "docs", deep).Length > 260, "The path inside the project is longer than MAX_PATH.");

		PluginInstallResult installed;

		try
		{
			installed = await _service.InstallAsync(() => session.Project, new PluginSource(zip, PluginSourceKind.Archive));
		}
		catch (PluginException exception)
		{
			// Where the system cannot hold the path the install is refused as a whole, names the problem, and leaves the project as it was.
			Assert.AreEqual(PluginProblem.InstallFailed, exception.Problem);
			Assert.IsFalse(Directory.Exists(pluginFolder) && Directory.EnumerateFileSystemEntries(pluginFolder).Any(), "A refused install leaves no half-written plugin folder.");

			return;
		}

		Assert.IsTrue(File.Exists(Path.Combine(pluginFolder, "docs", deep)), "The whole plugin was copied.");
		Assert.IsTrue(installed.Plugin.IsDeployed);
	}
}
