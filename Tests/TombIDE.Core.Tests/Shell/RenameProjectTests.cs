using TombIDE.Core.Projects;
using TombIDE.Core.Recents;
using TombIDE.Presentation.Rename;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Switcher;
using TombIDE.Presentation.StartPage;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The Rename Project dialog and its flow (plan step 5.4, [FLOW-RENAME-PROJECT]): validation, the rename of an open and of a closed project, the list of projects following the new file,
/// and the restart of the studio when the project folder moves.
/// </summary>
[TestClass]
public class RenameProjectTests
{
	private ShellParts _parts = null!;

	private FakeDialogService _dialogs => _parts.Dialogs;

	[TestInitialize]
	public void CreateShell()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void DeleteShell()
		=> _parts.Dispose();

	private async Task<ProjectSessionViewModel> OpenAsync(string name)
		=> await _parts.OpenAsync(name);

	[TestMethod]
	public async Task TheDialogOpensWithTheCurrentNameAndTheFolderOptionOnWhenTheFolderHasThatName()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");

		_ = await _parts.Shell.RenameProjectAsync(session.ProjectFile);

		ProjectRenameDialogViewModel dialog = _dialogs.RenameDialogs.Single();
		RenameOptionViewModel folder = dialog.Sections.Single().Options.Single();

		Assert.AreEqual("TombIDE.Shell.Rename.Project.Title", dialog.Title);
		Assert.AreEqual("Sunken Archive", dialog.Name);
		Assert.IsTrue(folder.IsChecked, "The folder is named after the project, so it follows the project.");
		Assert.IsFalse(dialog.CanAccept, "Nothing would change.");
		Assert.IsFalse(dialog.HasError);
		Assert.AreEqual("TombIDE.Shell.Rename.Project.Help", dialog.Line);
	}

	[TestMethod]
	public async Task TheFolderOptionIsOffWhenTheFolderHasAnotherName()
	{
		string file = _parts.CreateProject("Folder Name");
		string renamedFolder = _parts.Workspace.PathOf("Another Name");

		Directory.Move(Path.GetDirectoryName(file)!, renamedFolder);

		_ = await _parts.Shell.RenameProjectAsync(Path.Combine(renamedFolder, Path.GetFileName(file)));

		Assert.IsFalse(_dialogs.RenameDialogs.Single().Sections.Single().Options.Single().IsChecked);
	}

	[TestMethod]
	public async Task TheDialogShowsTheFileAndFolderThatFollowTheName()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			Assert.IsTrue(dialog.CanAccept);
			Assert.AreEqual("TombIDE.Shell.Rename.Project.FileLine(Sunken Archive.trproj|Sunken Vault.trproj)", dialog.Sections.Single().Lines.Single().Text);
			Assert.AreEqual(
				"TombIDE.Shell.Rename.Project.FolderPreview(" + session.Root + "|" + Path.Combine(Path.GetDirectoryName(session.Root)!, "Sunken Vault") + ")",
				dialog.Sections.Single().Options.Single().Preview);

			return false;
		};

		_ = await _parts.Shell.RenameProjectAsync(session.ProjectFile);
	}

	[TestMethod]
	[DataRow("", "TombIDE.Shell.Rename.Project.ErrorEmpty")]
	[DataRow("   ", "TombIDE.Shell.Rename.Project.ErrorEmpty")]
	[DataRow("Engine", "TombIDE.Shell.Rename.Project.ErrorReserved(Engine)")]
	[DataRow("engine", "TombIDE.Shell.Rename.Project.ErrorReserved(engine)")]
	public async Task AnInvalidNameIsAnErrorInPlaceOfTheHelpAndOkIsDisabled(string name, string expectedError)
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = name;

			Assert.IsTrue(dialog.HasError);
			Assert.AreEqual(expectedError, dialog.Line);
			Assert.IsFalse(dialog.CanAccept);

			return false;
		};

		_ = await _parts.Shell.RenameProjectAsync(session.ProjectFile);
	}

	[TestMethod]
	public async Task ANameWhoseFolderExistsIsRefusedWithTheFolderOptionOnAndAllowedWithItOff()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		string parent = Path.GetDirectoryName(session.Root)!;

		Directory.CreateDirectory(Path.Combine(parent, "Taken"));

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Taken";

			Assert.IsTrue(dialog.HasError);
			Assert.AreEqual("TombIDE.Shell.Rename.Project.ErrorFolderExists(Taken|" + parent + ")", dialog.Line);
			Assert.IsFalse(dialog.CanAccept);

			dialog.Sections.Single().Options.Single().IsChecked = false;

			Assert.IsFalse(dialog.HasError, "Without the folder rename the name is fine.");
			Assert.IsTrue(dialog.CanAccept);

			return false;
		};

		_ = await _parts.Shell.RenameProjectAsync(session.ProjectFile);
	}

	[TestMethod]
	public async Task ANameThatGivesAnExistingProjectFileIsRefused()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");

		File.WriteAllText(Path.Combine(session.Root, "Taken.trproj"), "{}");

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Taken";

			Assert.AreEqual("TombIDE.Shell.Rename.Project.ErrorFileExists(Taken.trproj)", dialog.Line);
			Assert.IsFalse(dialog.CanAccept);

			return false;
		};

		_ = await _parts.Shell.RenameProjectAsync(session.ProjectFile);
	}

	[TestMethod]
	public async Task ACanceledDialogChangesNothing()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		string file = session.ProjectFile;

		bool renamed = await _parts.Shell.RenameProjectAsync(file);

		Assert.IsFalse(renamed);
		Assert.AreEqual(file, session.ProjectFile);
		Assert.IsTrue(File.Exists(file));
	}

	[TestMethod]
	public async Task RenamingAnOpenProjectByNameOnlyRenamesTheFileAndKeepsTheStudioRunning()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		FakeStudio studio = _parts.Studios.Created.Single();
		string folder = session.Root;

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Sections.Single().Options.Single().IsChecked = false;
			dialog.Name = "Sunken Vault";

			return true;
		};

		bool renamed = await _parts.Shell.RenameProjectAsync(session.ProjectFile);

		Assert.IsTrue(renamed);
		Assert.AreEqual("Sunken Vault", session.Name);
		Assert.AreEqual(folder, session.Root, "The folder keeps its name.");
		Assert.AreEqual(Path.Combine(folder, "Sunken Vault.trproj"), session.ProjectFile);
		Assert.IsFalse(File.Exists(Path.Combine(folder, "Sunken Archive.trproj")));
		Assert.AreEqual(0, studio.CloseRequests, "No path of the studio changed.");
		Assert.AreEqual(0, studio.Stops);
		Assert.AreEqual(1, _parts.Studios.Created.Count);
		Assert.AreEqual("Sunken Vault - TombIDE.Shell.Title", _parts.Shell.WindowTitle);
	}

	[TestMethod]
	public async Task RenamingTheFolderOfAnOpenProjectStartsItsStudioAgainOverTheNewPaths()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		FakeStudio first = _parts.Studios.Created.Single();
		string oldRoot = session.Root;
		string newRoot = Path.Combine(Path.GetDirectoryName(oldRoot)!, "Sunken Vault");

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		bool renamed = await _parts.Shell.RenameProjectAsync(session.ProjectFile);

		Assert.IsTrue(renamed);
		Assert.AreEqual(newRoot, session.Root);
		Assert.IsTrue(Directory.Exists(newRoot));
		Assert.IsFalse(Directory.Exists(oldRoot));
		Assert.AreEqual(1, first.CloseRequests, "The studio is asked about its unsaved documents first.");
		Assert.AreEqual(1, first.Stops, "It lets go of its files before the folder moves.");
		Assert.AreEqual(2, _parts.Studios.Created.Count);

		FakeStudio second = _parts.Studios.Created[1];

		Assert.AreSame(second, session.Studio);
		Assert.AreEqual(1, second.Starts, "The new studio runs over the renamed project.");
		Assert.AreEqual(0, second.Stops);
	}

	[TestMethod]
	public async Task AStudioThatCannotBeMadeAgainDoesNotUndoTheRename()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		string newRoot = Path.Combine(Path.GetDirectoryName(session.Root) ?? string.Empty, "Sunken Vault");

		_parts.Studios.Configure = static _ => throw new InvalidOperationException("The studio cannot be made.");
		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		Assert.IsTrue(await _parts.Shell.RenameProjectAsync(session.ProjectFile), "The rename is done and reported as done.");
		Assert.AreEqual(newRoot, session.Root);
		Assert.IsNull(session.Studio, "The session goes on without a studio.");
		Assert.AreEqual(0, _parts.Prompts.Errors.Count);
	}

	[TestMethod]
	public async Task ARenameWhoseFolderKeepsItsNameLeavesTheStudioRunning()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		FakeStudio studio = _parts.Studios.Created.Single();
		string root = session.Root;

		// The trailing dot is not part of a folder name, so the folder already has the name that it would get.
		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Archive.";

			return true;
		};

		Assert.IsTrue(await _parts.Shell.RenameProjectAsync(session.ProjectFile));

		Assert.AreEqual("Sunken Archive.", session.Name);
		Assert.AreEqual(root, session.Root);
		Assert.AreEqual(0, studio.CloseRequests, "Nothing that the studio has open moves.");
		Assert.AreEqual(0, studio.Stops);
		Assert.AreSame(studio, session.Studio);
	}

	[TestMethod]
	public async Task TheNewStudioMountsIntoTheContainerThatTheViewOffered()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		var container = new object();

		session.AttachStudioContainer(container);

		Assert.AreSame(container, _parts.Studios.Created[0].MountedInto);

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		_ = await _parts.Shell.RenameProjectAsync(session.ProjectFile);

		Assert.AreSame(container, _parts.Studios.Created[1].MountedInto, "The view did not change: the new studio is shown in its place.");
	}

	[TestMethod]
	public async Task AStudioThatKeepsItsUnsavedWorkCancelsTheRename()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		FakeStudio studio = _parts.Studios.Created.Single();
		string oldRoot = session.Root;

		studio.AgreesToClose = false;

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		bool renamed = await _parts.Shell.RenameProjectAsync(session.ProjectFile);

		Assert.IsFalse(renamed);
		Assert.AreEqual(oldRoot, session.Root);
		Assert.AreEqual("Sunken Archive", session.Name);
		Assert.AreEqual(0, studio.Stops, "The studio keeps running with its documents.");
		Assert.AreSame(studio, session.Studio);
		Assert.AreEqual(1, _parts.Studios.Created.Count);
	}

	[TestMethod]
	public async Task AProjectWithUnsavedWorkComesToTheFrontBeforeItsStudioAsks()
	{
		ProjectSessionViewModel first = await OpenAsync("Sunken Archive");
		ProjectSessionViewModel second = await OpenAsync("Copper Mines");
		FakeStudio studio = _parts.Studios.Studios["Sunken Archive"];

		studio.HasUnsavedWork = true;
		studio.AgreesToClose = false;

		bool? frontWhenAsked = null;

		studio.WhenAsked = () => frontWhenAsked = first.IsActive;

		Assert.IsTrue(second.IsActive);

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		_ = await _parts.Shell.RenameProjectAsync(first.ProjectFile);

		Assert.AreEqual(true, frontWhenAsked, "The question is asked over the text that it is about.");
	}

	[TestMethod]
	public async Task ARenameThatFailsAfterTheDialogTellsTheUserAndStartsTheStudioAgain()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		string oldRoot = session.Root;
		string target = Path.Combine(Path.GetDirectoryName(oldRoot)!, "Sunken Vault");

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			// Another program makes the folder while the dialog is open.
			_ = Directory.CreateDirectory(target);

			return true;
		};

		bool renamed = await _parts.Shell.RenameProjectAsync(session.ProjectFile);

		Assert.IsFalse(renamed);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.Rename.Project.ErrorFolderExists");
		Assert.AreEqual(oldRoot, session.Root);
		Assert.AreEqual("Sunken Archive", session.Name);
		Assert.AreEqual(2, _parts.Studios.Created.Count, "The project is not left without a studio.");
		Assert.AreSame(_parts.Studios.Created[1], session.Studio);
	}

	[TestMethod]
	public async Task TheListOfProjectsFollowsTheRenamedProjectFile()
	{
		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");
		string oldFile = session.ProjectFile;

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		_ = await _parts.Shell.RenameProjectAsync(oldFile);

		RecentProject entry = (await _parts.Recents.LoadAsync()).Single();

		Assert.AreEqual(session.ProjectFile, entry.ProjectFile);
		Assert.IsNotNull(entry.LastOpenedUtc, "The time of the last opening is kept.");
	}

	[TestMethod]
	public async Task AProjectThatIsOnlyOnTheListIsRenamedWithoutOpeningIt()
	{
		string file = _parts.CreateProject("Sunken Archive");

		_ = await _parts.Recents.AddAsync(file);

		string oldRoot = Path.GetDirectoryName(file)!;
		string newRoot = Path.Combine(Path.GetDirectoryName(oldRoot)!, "Sunken Vault");

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		bool renamed = await _parts.Shell.RenameProjectAsync(file);

		Assert.IsTrue(renamed);
		Assert.AreEqual(0, _parts.Shell.Sessions.Count, "The project stays closed.");
		Assert.AreEqual(0, _parts.Manager.Sessions.Count, "The session that did the rename ended.");
		Assert.IsTrue(File.Exists(Path.Combine(newRoot, "Sunken Vault.trproj")));
		Assert.AreEqual(Path.Combine(newRoot, "Sunken Vault.trproj"), (await _parts.Recents.LoadAsync()).Single().ProjectFile);

		// Nothing holds the folder any more: the lock ended with the session.
		Directory.Move(newRoot, oldRoot);
		Assert.IsTrue(Directory.Exists(oldRoot));
	}

	[TestMethod]
	public async Task TheRowsOfTheSwitcherAndTheStartPageFollowAProjectThatIsRenamedOnTheList()
	{
		ProjectSessionViewModel first = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		await _parts.OpenAsync("Copper Mines", EngineIds.Trng);

		string oldFile = first.ProjectFile;
		string newRoot = Path.Combine(Path.GetDirectoryName(first.Root)!, "Sunken Vault");

		_ = await _parts.Shell.CloseSessionAsync(first);

		await _parts.Switcher.RefreshRecentsAsync();
		await _parts.StartPage.RefreshAsync();

		Assert.AreEqual(oldFile, SwitcherRecentRows().Single().ProjectFile);

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		Assert.IsTrue(await _parts.Shell.RenameProjectAsync(oldFile));

		string newFile = Path.Combine(newRoot, "Sunken Vault.trproj");

		// The list of the logo button is not opened again: the row follows the list of projects by itself.
		await WaitAsync(() => SwitcherRecentRows().SingleOrDefault()?.ProjectFile == newFile);

		SwitcherRecentViewModel recent = SwitcherRecentRows().Single();

		Assert.AreEqual("Sunken Vault", recent.Name);
		Assert.AreEqual(newRoot, recent.Folder);
		Assert.AreEqual(Path.Combine(newRoot, "PLAY.exe"), recent.LauncherPath);
		Assert.IsTrue(File.Exists(recent.LauncherPath));

		await WaitAsync(() => StartPageRows().Any(candidate => !candidate.IsOpen && candidate.ProjectFile == newFile));

		StartPageProjectRow row = StartPageRows().Single(static candidate => !candidate.IsOpen);

		Assert.AreEqual("Sunken Vault", row.Name);
		Assert.AreEqual(Path.Combine(newRoot, "PLAY.exe"), row.LauncherPath);
		Assert.AreEqual(newFile, (await _parts.Recents.LoadAsync()).Single(static entry => entry.ProjectFile.Contains("Sunken", StringComparison.Ordinal)).ProjectFile);
	}

	// The rows are rebuilt on a pool thread continuation, so a read that meets the rebuild reads again.
	private StartPageProjectRow[] StartPageRows()
		=> Read(() => _parts.StartPage.Items.OfType<StartPageProjectRow>().ToArray());

	private SwitcherRecentViewModel[] SwitcherRecentRows()
		=> Read(() => _parts.Switcher.Entries.OfType<SwitcherRecentViewModel>().ToArray());

	private static T[] Read<T>(Func<T[]> read)
	{
		for (int attempt = 0; attempt < 10; attempt++)
		{
			try
			{
				return read();
			}
			catch (Exception exception) when (exception is InvalidOperationException or IndexOutOfRangeException or ArgumentException)
			{
				Thread.Sleep(5);
			}
		}

		return [];
	}

	private static async Task WaitAsync(Func<bool> condition)
	{
		for (int attempt = 0; attempt < 200 && !condition(); attempt++)
			await Task.Delay(20);

		Assert.IsTrue(condition(), "The list did not get there.");
	}

	[TestMethod]
	public async Task ARenameThatChangesOnlyTheCaseIsFollowedByTheList()
	{
		string file = _parts.CreateProject("Quiet Harbor");

		_ = await _parts.Recents.AddAsync(file);

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "quiet harbor";

			return true;
		};

		Assert.IsTrue(await _parts.Shell.RenameProjectAsync(file));

		string listed = (await _parts.Recents.LoadAsync()).Single().ProjectFile;

		Assert.AreEqual("quiet harbor.trproj", Path.GetFileName(listed));
		Assert.AreEqual("quiet harbor", Path.GetFileName(Path.GetDirectoryName(listed)));
	}

	[TestMethod]
	public async Task OpeningAProjectWhileItIsRenamedWithoutAWindowSaysThatItIsBusy()
	{
		string file = _parts.CreateProject("Busy Archive");

		// The rename of a project that is only on the list holds a session without a window for as long as it runs.
		_ = await _parts.Manager.OpenAsync(file);

		ShellOpenOutcome outcome = await _parts.Shell.OpenProjectAsync(file);

		Assert.AreEqual(ShellOpenStatus.Busy, outcome.Status);
		Assert.IsFalse(outcome.IsOpen);
		Assert.AreEqual(0, _parts.Shell.Sessions.Count);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		StringAssert.StartsWith(_parts.Prompts.Errors[0], "TombIDE.Shell.Open.Busy");
	}

	[TestMethod]
	public async Task AProjectThatAnotherProcessHasOpenCannotBeRenamed()
	{
		string file = _parts.CreateProject("Sunken Archive");

		_ = await _parts.Recents.AddAsync(file);

		using var holder = new ProjectLockHolder(_parts.Locks, Path.GetDirectoryName(file)!);

		_dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Sunken Vault";

			return true;
		};

		bool renamed = await _parts.Shell.RenameProjectAsync(file);

		Assert.IsFalse(renamed);
		Assert.AreEqual(1, _parts.Prompts.Errors.Count);
		Assert.IsTrue(File.Exists(file));
	}

	[TestMethod]
	public async Task TheCommandOfTheCommandCenterRenamesTheProjectInFront()
	{
		Assert.IsFalse(_parts.Shell.RenameProjectCommand.CanExecute(null), "There is no project in front on the start page.");

		ProjectSessionViewModel session = await OpenAsync("Sunken Archive");

		Assert.IsTrue(_parts.Shell.RenameProjectCommand.CanExecute(null));

		ShellCommand command = _parts.Shell.Commands.Find(ShellCommandIds.RenameProject) ?? throw new AssertFailedException("The command is not in the catalog.");

		Assert.AreEqual("TombIDE.Shell.Commands.RenameProject", command.TitleKey);
		Assert.AreEqual(ShellCommandCategories.Project, command.Category);

		command.Command.Execute(null);

		await _parts.Shell.RenameProjectCommand.ExecutionTask!;

		Assert.AreEqual(1, _dialogs.RenameDialogs.Count);
		Assert.AreEqual(session.Name, _dialogs.RenameDialogs[0].Name);
	}
}

/// <summary>Holds the lock of a project folder the way another process does, until it is disposed.</summary>
internal sealed class ProjectLockHolder : IDisposable
{
	private readonly Core.Sessions.ProjectLock? _lock;

	public ProjectLockHolder(Core.Sessions.ProjectLockService locks, string folder)
		=> _lock = locks.TryAcquire(folder).Lock;

	public void Dispose()
		=> _lock?.Dispose();
}
