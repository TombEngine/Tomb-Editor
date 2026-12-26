using System.Collections.Concurrent;
using System.IO.Compression;
using TombIDE.Core;
using TombIDE.Core.Engines;
using TombIDE.Core.PluginManager;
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

		// The plugin is updated by hand in the plugins folder, while the IDE is closed. The update is dated later on purpose:
		// both texts have the same length, and two writes inside one tick of the file system clock (about 15 ms) get the same
		// time, which the deploy reads as "already deployed".
		string source = Path.Combine(PluginsFolderOf(project), "plugin_lanterns", "plugin_lanterns.dll");
		DateTime firstWrite = File.GetLastWriteTimeUtc(source);

		File.WriteAllText(source, "dll v2");
		File.SetLastWriteTimeUtc(source, firstWrite.AddSeconds(2.0));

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

	[TestMethod]
	public void TheStatusBarIsToldOnTheThreadOfTheCaller_NotOnThePoolThread()
	{
		ProjectSessionViewModel session = _parts.OpenAsync("Sunken Archive", EngineIds.Trng).GetAwaiter().GetResult();
		Project project = session.Session.Project;
		string archive = Path.Combine(project.EngineRoot, "plugins.parc");

		_ = FixtureProjects.WriteText(project.EngineRoot, "plugin_old.dll", "engine copy");

		using (ZipArchive zip = ZipFile.Open(archive, ZipArchiveMode.Create))
		{
			using var writer = new StreamWriter(zip.CreateEntry("plugin_old\\plugin_old.dll").Open());

			writer.Write("archive copy");
		}

		var threads = new ConcurrentBag<int>();
		int callerThread = 0;

		_parts.StatusBar.PropertyChanged += (_, e) =>
		{
			if (e.PropertyName == nameof(_parts.StatusBar.Message))
				threads.Add(Environment.CurrentManagedThreadId);
		};

		RunOnPumpThread(id =>
		{
			callerThread = id;

			return CreatePreparation().PrepareAsync(session.Session);
		});

		Assert.IsFalse(threads.IsEmpty, "The migration was reported.");
		Assert.IsTrue(threads.All(id => id == callerThread), "Every report came on the thread that started the project, not on the pool thread that copied the files.");
	}

	[TestMethod]
	public async Task AnyFailureOfTheSetUp_IsLoggedAndReported_AndNeverBlocksTheOpen()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		var setup = new PluginSetup(new ThrowingPlugins(_parts.Plugins, new InvalidOperationException("the engine folder is odd")), _parts.StatusBar, _parts.Text);

		await setup.RunAtStartAsync(session.Session.Project, session.Name);

		StringAssert.Contains(_parts.StatusBar.Message, "TombIDE.Shell.PluginManager.Error.Other");
	}

	[TestMethod]
	public async Task ACanceledStart_StillCancels()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);
		using var cancellation = new CancellationTokenSource();

		await cancellation.CancelAsync();

		_ = await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => new PluginSetup(_parts.Plugins, _parts.StatusBar, _parts.Text).RunAtStartAsync(session.Session.Project, session.Name, cancellation.Token));
	}

	// Runs the body on a thread of its own that has a synchronization context, as the UI thread has: what the body awaits continues on that thread.
	private static void RunOnPumpThread(Func<int, Task> body)
	{
		Exception? failure = null;
		var thread = new Thread(() =>
		{
			var context = new PumpContext();

			SynchronizationContext.SetSynchronizationContext(context);

			try
			{
				Task task = body(Environment.CurrentManagedThreadId);

				context.RunUntil(task);
				task.GetAwaiter().GetResult();
			}
			catch (Exception exception)
			{
				failure = exception;
			}
		});

		thread.Start();
		thread.Join();

		if (failure is not null)
			throw new AssertFailedException("The body failed: " + failure.Message, failure);
	}

	private sealed class PumpContext : SynchronizationContext
	{
		private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _queue = [];

		public override void Post(SendOrPostCallback d, object? state)
			=> _queue.Add((d, state));

		public void RunUntil(Task task)
		{
			while (!task.IsCompleted)
			{
				if (_queue.TryTake(out (SendOrPostCallback Callback, object? State) item, 20))
					item.Callback(item.State);
			}
		}
	}

	private sealed class ThrowingPlugins(IPluginService inner, Exception failure) : IPluginService
	{
		public Task<IReadOnlyList<PluginInfo>> ListAsync(Project project, CancellationToken cancellationToken = default)
			=> inner.ListAsync(project, cancellationToken);

		public Task<IReadOnlyList<PluginInfo>> ListAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
			=> inner.ListAsync(currentProject, cancellationToken);

		public Task<PluginMigrationResult> InitializeAsync(Project project, CancellationToken cancellationToken = default)
			=> Task.FromException<PluginMigrationResult>(failure);

		public Task<PluginMigrationResult> InitializeAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
			=> Task.FromException<PluginMigrationResult>(failure);

		public Task<PluginInstallResult> InstallAsync(Project project, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
			=> inner.InstallAsync(project, source, progress, cancellationToken);

		public Task<PluginInstallResult> InstallAsync(Func<Project> currentProject, PluginSource source, IProgress<PluginProgress>? progress = null, CancellationToken cancellationToken = default)
			=> inner.InstallAsync(currentProject, source, progress, cancellationToken);

		public Task<PluginDeployResult> DeployAsync(Project project, CancellationToken cancellationToken = default)
			=> inner.DeployAsync(project, cancellationToken);

		public Task<PluginDeployResult> DeployAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
			=> inner.DeployAsync(currentProject, cancellationToken);

		public Task<PluginRemoveResult> RemoveAsync(Project project, PluginInfo plugin, CancellationToken cancellationToken = default)
			=> inner.RemoveAsync(project, plugin, cancellationToken);

		public Task<PluginRemoveResult> RemoveAsync(Func<Project> currentProject, PluginInfo plugin, CancellationToken cancellationToken = default)
			=> inner.RemoveAsync(currentProject, plugin, cancellationToken);
	}
}
