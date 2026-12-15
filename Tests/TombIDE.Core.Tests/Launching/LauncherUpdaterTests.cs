using TombIDE.Core.Engines;
using TombIDE.Core.Launching;
using TombIDE.Core.Projects;
using TombIDE.Fixtures;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Launching;

/// <summary>
/// The update of the launcher of a project when it opens ([START-LAUNCHER-UPDATE], plan step 4.7): only a launcher that TombIDE made, only when it is older than the bundled one, and a launcher that
/// cannot be replaced is left as it is. The files are a fake that tells the facts and records the replacement; the Windows implementation is looked at in the real window.
/// </summary>
[TestClass]
public class LauncherUpdaterTests
{
	// The order of the replacement and the shell notice, as they happened.
	private readonly List<string> _events = [];

	private sealed class FakeShell(List<string> events) : IShellChangeNotifier
	{
		public List<string> Notified { get; } = [];

		public Exception? Failure { get; set; }

		public void NotifyItemUpdated(string path)
		{
			events.Add("notify");
			Notified.Add(path);

			if (Failure is not null)
				throw Failure;
		}
	}

	private sealed class FakeLauncherFiles(List<string> events) : ILauncherFiles
	{
		public Dictionary<string, string?> OriginalNames { get; } = new(StringComparer.OrdinalIgnoreCase);

		public Dictionary<string, Version?> Versions { get; } = new(StringComparer.OrdinalIgnoreCase);

		public List<(string Launcher, string Bundled)> Replacements { get; } = [];

		public Exception? ReplaceFailure { get; set; }

		public string? GetOriginalFileName(string file)
			=> OriginalNames.TryGetValue(file, out string? name) ? name : null;

		public Version? GetProductVersion(string file)
			=> Versions.TryGetValue(file, out Version? version) ? version : null;

		public void ReplaceKeepingIcons(string launcher, string bundled)
		{
			if (ReplaceFailure is not null)
				throw ReplaceFailure;

			events.Add("replace");
			Replacements.Add((launcher, bundled));
		}
	}

	private FakeLauncherFiles _files = null!;
	private FakeShell _shell = null!;

	private FixtureWorkspace _workspace = null!;
	private IdeResources _resources = null!;
	private LauncherUpdater _updater = null!;

	[TestInitialize]
	public void Create()
	{
		_workspace = new FixtureWorkspace();
		_files = new FakeLauncherFiles(_events);
		_shell = new FakeShell(_events);

		string templates = Path.Combine(_workspace.Root, "templates");

		_ = Directory.CreateDirectory(Path.Combine(templates, "Shared"));

		_resources = new IdeResources(templates, Path.Combine(_workspace.Root, "assets"), Path.Combine(_workspace.Root, "api"));

		File.WriteAllText(_resources.LauncherFile, "bundled");

		_updater = new LauncherUpdater(_resources, _files, _shell);
	}

	[TestCleanup]
	public void Delete()
		=> _workspace.Dispose();

	private async Task<(Project Project, string Launcher)> OpenAsync()
	{
		FixtureProject fixture = _workspace.CreateProject(EngineIds.Ten);
		ProjectOpenResult result = await new ProjectOpener(EngineCatalog.BuiltIn).OpenAsync(fixture.TrprojPath);
		Project project = result.Project ?? throw new AssertFailedException("The project did not open: " + result.Status);

		return (project, project.FindLauncher() ?? throw new AssertFailedException("The fixture has no launcher."));
	}

	private void Describe(string launcher, string? originalName, Version? installed, Version? bundled)
	{
		_files.OriginalNames[launcher] = originalName;
		_files.Versions[launcher] = installed;
		_files.Versions[_resources.LauncherFile] = bundled;
	}

	[TestMethod]
	public async Task AnOlderLauncherOfTombIdeIsReplacedWithTheBundledOne()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 0, 0), new Version(1, 2, 0));

		LauncherUpdateResult result = await _updater.UpdateAsync(project);

		Assert.AreEqual(LauncherUpdateStatus.Updated, result.Status);
		Assert.AreEqual((launcher, _resources.LauncherFile), _files.Replacements.Single());
	}

	[TestMethod]
	public async Task ALauncherThatIsAsNewAsTheBundledOneIsLeftAlone()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 2, 0), new Version(1, 2, 0));

		LauncherUpdateResult result = await _updater.UpdateAsync(project);

		Assert.AreEqual(LauncherUpdateStatus.UpToDate, result.Status);
		Assert.AreEqual(0, _files.Replacements.Count);
	}

	[TestMethod]
	public async Task ANewerLauncherIsNotReplacedWithAnOlderOne()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(2, 0, 0), new Version(1, 2, 0));

		Assert.AreEqual(LauncherUpdateStatus.UpToDate, (await _updater.UpdateAsync(project)).Status);
		Assert.AreEqual(0, _files.Replacements.Count);
	}

	[TestMethod]
	public async Task AProgramThatTombIdeDidNotMakeIsNeverReplaced()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "mygame.exe", new Version(1, 0, 0), new Version(9, 0, 0));

		Assert.AreEqual(LauncherUpdateStatus.NotManaged, (await _updater.UpdateAsync(project)).Status);
		Assert.AreEqual(0, _files.Replacements.Count);
	}

	[TestMethod]
	public async Task ALauncherWithoutAReadableVersionIsLeftAlone()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", null, new Version(1, 2, 0));

		Assert.AreEqual(LauncherUpdateStatus.UpToDate, (await _updater.UpdateAsync(project)).Status);
		Assert.AreEqual(0, _files.Replacements.Count);
	}

	[TestMethod]
	public async Task AMissingBundledLauncherChangesNothing()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 0, 0), new Version(1, 2, 0));
		File.Delete(_resources.LauncherFile);

		Assert.AreEqual(LauncherUpdateStatus.NotManaged, (await _updater.UpdateAsync(project)).Status);
	}

	[TestMethod]
	public async Task ALauncherThatCannotBeReplacedIsReportedAndTheProjectStillOpens()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 0, 0), new Version(1, 2, 0));

		_files.ReplaceFailure = new IOException("in use");

		LauncherUpdateResult result = await _updater.UpdateAsync(project);

		Assert.AreEqual(LauncherUpdateStatus.Failed, result.Status);
		Assert.AreEqual("in use", result.Error?.Message);
	}

	[TestMethod]
	public async Task TheShellIsToldAboutTheNewLauncherAfterTheReplace()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 0, 0), new Version(1, 2, 0));

		_ = await _updater.UpdateAsync(project);

		Assert.AreEqual(launcher, _shell.Notified.Single());
		CollectionAssert.AreEqual(new[] { "replace", "notify" }, _events);
	}

	[TestMethod]
	public async Task TheShellIsNotToldWhenNothingChanged()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 2, 0), new Version(1, 2, 0));
		_ = await _updater.UpdateAsync(project);

		Describe(launcher, "launch.exe", new Version(1, 0, 0), new Version(1, 2, 0));
		_files.ReplaceFailure = new IOException("in use");
		_ = await _updater.UpdateAsync(project);

		Assert.AreEqual(0, _shell.Notified.Count);
	}

	[TestMethod]
	public async Task AShellThatCannotBeToldDoesNotFailTheUpdate()
	{
		(Project project, string launcher) = await OpenAsync();

		Describe(launcher, "launch.exe", new Version(1, 0, 0), new Version(1, 2, 0));

		_shell.Failure = new EntryPointNotFoundException("SHChangeNotify");

		Assert.AreEqual(LauncherUpdateStatus.Updated, (await _updater.UpdateAsync(project)).Status);
	}
}
