using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Game;
using TombIDE.Core.Tests.Shell;
using TombIDE.Core.Tests.Support;
using TombIDE.Fixtures;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.GamePage;

/// <summary>
/// The Game page on the real services of Core over a fixture project, with the pictures that an engine package ships generated and small (<see cref="GameWorkspace"/>), and the fakes of the
/// shell. The page is the one that the session keeps, so the tests use it the way the shell does.
/// </summary>
internal sealed class GamePageHarness : IDisposable
{
	public GamePageHarness()
	{
		Game = new GameWorkspace();

		// The default icons are the ones of the repository, since the generated templates have none.
		foreach (string icon in Directory.GetFiles(Path.Combine(RepositoryResources.TemplatesDirectory, "Defaults", "Game Icons")))
		{
			string target = Path.Combine(Game.TemplatesDirectory, "Defaults", "Game Icons", Path.GetFileName(icon));

			_ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);

			File.Copy(icon, target, overwrite: true);
		}

		Parts = new ShellParts(parts => parts.StandardPages(), Game.Resources);
	}

	public GameWorkspace Game { get; }

	public ShellParts Parts { get; }

	/// <summary>Where a test puts the files of the user: outside the project.</summary>
	public string UserFolder
	{
		get
		{
			string folder = Path.Combine(Game.Workspace.Root, "user files");

			_ = Directory.CreateDirectory(folder);

			return folder;
		}
	}

	public ProjectSessionViewModel Session { get; private set; } = null!;

	public GamePageViewModel Page { get; private set; } = null!;

	public Project Project => Session.Session.Project;

	/// <summary>
	/// Opens a fixture project of an engine as a session and waits for the page to read its files.
	/// </summary>
	/// <param name="engine">The id of the engine.</param>
	/// <param name="name">The name of the project.</param>
	/// <param name="realLauncher">Whether the launcher is the one that TombIDE ships, which has an icon to read and write; the fixture writes a stand-in that has none.</param>
	/// <returns>The page.</returns>
	public async Task<GamePageViewModel> OpenAsync(string engine, string name = "Game Project", bool realLauncher = true)
	{
		FixtureProject fixture = Game.CreateFixture(engine, name);

		string launcher = fixture.Absolute("PLAY.exe");

		// The launcher that TombIDE ships has no icon of its own: a new project gets the default icon of its engine, written into it.
		if (realLauncher && File.Exists(launcher))
		{
			File.Copy(Path.Combine(RepositoryResources.TemplatesDirectory, "Shared", "PLAY.exe"), launcher, overwrite: true);

			Project project = Documents.ProjectOf(fixture);

			_ = await new LauncherIconService(Game.Resources).ResetAsync(() => project);
		}

		return await OpenAsync(fixture);
	}

	/// <summary>
	/// Opens a project of the legacy structure: it has no launcher.
	/// </summary>
	/// <param name="engine">The id of the engine.</param>
	/// <returns>The page.</returns>
	public async Task<GamePageViewModel> OpenLegacyAsync(string engine = EngineIds.Trng)
	{
		FixtureProject fixture = Game.Workspace.CreateProject(engine, new FixtureOptions { LegacyStructure = true, WithExternalLevel = false }, "Old Layout");

		return await OpenAsync(fixture);
	}

	/// <summary>
	/// Opens a fixture project that the test made as a session and waits for the page to read its files.
	/// </summary>
	/// <param name="fixture">The project.</param>
	/// <returns>The page.</returns>
	public async Task<GamePageViewModel> OpenAsync(FixtureProject fixture)
	{
		ShellOpenOutcome outcome = await Parts.Shell.OpenProjectAsync(fixture.TrprojPath);

		Assert.IsTrue(outcome.IsOpen, outcome.Status.ToString());

		Session = outcome.Session ?? throw new AssertFailedException("No session.");
		Page = (GamePageViewModel)(Session.GetPage(ShellPageIds.Game) ?? throw new AssertFailedException("The session has no Game page."));

		await Page.Loaded;

		// The shell starts the session without awaiting it (its first step reports a converted project file in the status bar): wait for the end of the start,
		// as the user does behind the loading view, so a late report cannot replace the report of the action under test.
		for (int attempt = 0; attempt < 1500 && (Session.IsStarting || !Session.Startup.Loading.Steps.All(static step => step.IsDone)); attempt++)
			await Task.Delay(20);

		Assert.IsFalse(Session.IsStarting, "The session did not end its start.");

		return Page;
	}

	/// <summary>Writes a file of the user outside the project and gives its path.</summary>
	public string UserFile(string name, byte[] bytes)
	{
		string path = Path.Combine(UserFolder, name);

		File.WriteAllBytes(path, bytes);

		return path;
	}

	public ImageSlotViewModel Slot(string id)
		=> Page.Images.Find(id) ?? throw new AssertFailedException(Project.Engine.Id + " has no slot " + id + ".");

	public string EngineFile(string relativePath)
		=> GameWorkspace.Engine(Project, relativePath);

	/// <summary>Runs what the status bar offers as Undo and waits for it.</summary>
	public async Task UndoAsync()
	{
		Assert.IsTrue(Parts.StatusBar.HasAction, "The status bar offers no Undo.");

		int errors = Parts.Prompts.Errors.Count;

		Parts.StatusBar.ActionCommand.Execute(null);

		// The undo runs from a synchronous action; the files are written on a pool thread.
		for (int attempt = 0; attempt < 1500 && Parts.Prompts.Errors.Count == errors; attempt++)
		{
			await Task.Delay(20);

			if (!Page.Busy.IsBusy && Parts.StatusBar.Message.StartsWith("TombIDE.Shell.Game.Undone", StringComparison.Ordinal))
				return;
		}

		throw new AssertFailedException("The undo did not end: " + Parts.StatusBar.Message + " " + string.Join(" ", Parts.Prompts.Errors));
	}

	public void Dispose()
	{
		Parts.Dispose();
		Game.Dispose();
	}
}
