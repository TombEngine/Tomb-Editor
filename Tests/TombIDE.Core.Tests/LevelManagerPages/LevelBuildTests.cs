using CommunityToolkit.Mvvm.Messaging;
using TombIDE.Core.Build;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The build output of the Level Manager: Re-build Level and Re-build All Levels over the build service, the build state of the rows, the lines of the Output
/// pane and its Problems, the status bar, Cancel Build and the queue, and what is disabled while a build runs. The build service is a fake that reports what the test scripts.
/// </summary>
[TestClass]
public class LevelBuildTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page)> OpenAsync(string engineId = EngineIds.Ten)
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", engineId);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return (session, page);
	}

	private static LevelRowViewModel Row(LevelManagerPageViewModel page, string name)
		=> page.List.Items.Single(row => row.Name == name);

	[TestMethod]
	public async Task RebuildLevelBuildsTheFileOfTheLevelAndMarksTheRow()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();
		LevelRowViewModel moss = Row(page, "Moss Garden");

		page.List.SelectedRow = moss;

		await page.List.RebuildCommand.ExecuteAsync(null);
		await page.Build.WhenIdleAsync();

		BuildRequest request = _parts.Builder.Requests.Single();

		CollectionAssert.AreEqual(new[] { Path.Combine(moss.Level.Directory, "Moss Garden.prj2") }, request.Prj2Files.ToArray());
		Assert.AreEqual(LevelBuildState.Succeeded, moss.BuildState);
		Assert.IsTrue(page.Build.IsVisible, "The pane opens with the first build.");
		Assert.IsFalse(page.Build.IsBuilding);
		Assert.AreEqual(0.0, page.Build.Progress);
		Assert.IsTrue(page.Build.Lines.Any(static line => line.Kind == BuildLineKind.Success && line.Text.StartsWith("TombIDE.Shell.LevelManager.Build.Output.Built(Moss Garden|", StringComparison.Ordinal)));
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Summary.SucceededOne(TombIDE.Shell.LevelManager.Build.Strip.Level(Moss Garden)|1)", _parts.StatusBar.Message);
		Assert.AreEqual(1, page.Build.Problems.Count, "The warning of the level is a problem.");
		Assert.IsTrue(page.Build.Problems[0].IsWarning);
	}

	[TestMethod]
	public async Task OfTwoLevelsInOneFolderEachIsBuiltFromItsOwnFileAndMarksItsOwnRow()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		string folder = Row(page, "Moss Garden").Level.Directory;

		File.Copy(Path.Combine(folder, "Moss Garden.prj2"), Path.Combine(folder, "Pepper.prj2"));
		_ = await session.Session.UpdateDocumentAsync(static document => document with
		{
			Levels = [document.Levels[0] with { StartupFile = "Moss Garden.prj2" }, .. document.Levels.Skip(1), new LevelEntry("Pepper", document.Levels[0].Folder, "Pepper.prj2")]
		});
		await page.List.ReloadAsync();

		_ = await page.Build.BuildLevelAsync(Row(page, "Pepper"));

		Assert.AreEqual(Path.Combine(folder, "Pepper.prj2"), _parts.Builder.Requests[^1].Prj2Files.Single());
		Assert.AreEqual(LevelBuildState.Succeeded, Row(page, "Pepper").BuildState);
		Assert.AreEqual(LevelBuildState.None, Row(page, "Moss Garden").BuildState);

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		Task<BuildResult> both = page.Build.BuildLevelsAsync([folder]);

		Assert.AreEqual((LevelBuildState.Running, LevelBuildState.Queued), (Row(page, "Moss Garden").BuildState, Row(page, "Pepper").BuildState));
		_parts.Builder.Gate.SetResult();
		_ = await both;

		CollectionAssert.AreEqual(new[] { Path.Combine(folder, "Moss Garden.prj2"), Path.Combine(folder, "Pepper.prj2") }, _parts.Builder.Requests[^1].Prj2Files.ToArray());
		Assert.AreEqual((LevelBuildState.Succeeded, LevelBuildState.Succeeded), (Row(page, "Moss Garden").BuildState, Row(page, "Pepper").BuildState));
	}

	[TestMethod]
	[DataRow(false)]
	[DataRow(true)]
	public async Task ALevelThatTheListHasNotReadYetIsBuiltToo(bool isInAnotherFolder)
	{
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		GatedScanner? scanner = null;
		using var parts = new ShellParts(self => [new LevelManagerPageFactory(self.LevelServices with { Scanner = scanner = new GatedScanner(self.LevelServices.Scanner) })]);
		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		LevelRowViewModel salt = Row(page, "Salt Cellar");

		scanner!.Gate = gate.Task;

		// The list reads a big new level while the project gets the new name.
		Task refresh = page.List.RefreshCommand.ExecuteAsync(null);
		LevelRenameResult renamed = await parts.LevelServices.Renamer.RenameAsync(() => session.Session.Project, salt.Level, new LevelRenameRequest("Pepper", isInAnotherFolder, RenameScriptEntries: false));
		Task follow = page.List.ReloadFromAsync(renamed.Project, renamed.Level);

		Assert.AreEqual("Salt Cellar", salt.Name);
		Assert.AreEqual(BuildOutcome.Succeeded, (await page.Build.BuildAllAsync()).Outcome);

		BuildRequest request = parts.Builder.Requests.Single();

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Pepper", "Harbor Vault" }, request.Levels.Select(static level => level.Name).ToArray());
		Assert.AreEqual(3, request.Prj2Files.Count);
		Assert.AreEqual(isInAnotherFolder ? LevelBuildState.None : LevelBuildState.Succeeded, salt.BuildState);

		// The row of the old name builds the level that it has become.
		if (!isInAnotherFolder)
		{
			Assert.AreEqual(BuildOutcome.Succeeded, (await page.Build.BuildLevelAsync(salt)).Outcome);
			Assert.AreEqual("Pepper", parts.Builder.Requests[^1].Levels.Single().Name);
		}

		gate.SetResult();
		await refresh;
		await follow;

		CollectionAssert.AreEqual(new[] { "Moss Garden", "Pepper", "Harbor Vault" }, page.List.Items.Select(static row => row.Name).ToArray());
		Assert.AreEqual(LevelBuildState.Succeeded, Row(page, "Pepper").BuildState);
	}

	[TestMethod]
	[DataRow(true)]
	[DataRow(false)]
	public async Task ALevelThatIsBuiltBeforeTheListHasReadItIsMarkedOnceItIsThere(bool isFirstRead)
	{
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		GatedScanner? scanner = null;
		using var parts = new ShellParts(self => [new LevelManagerPageFactory(self.LevelServices with { Scanner = scanner = new GatedScanner(self.LevelServices.Scanner) { Gate = isFirstRead ? gate.Task : Task.CompletedTask } })]);
		ProjectSessionViewModel session = await parts.OpenAsync("Verdant Temple", EngineIds.Ten);
		var page = (LevelManagerPageViewModel)session.CurrentPage!;
		Task read = page.Loaded;

		// A level that joins the project while Refresh List reads.
		if (!isFirstRead)
		{
			await page.Loaded;

			scanner!.Gate = gate.Task;
			read = page.List.RefreshCommand.ExecuteAsync(null);
			_ = Directory.CreateDirectory(Path.Combine(session.Session.Project.LevelsDirectory, "Fern"));
			File.Copy(Path.Combine(Row(page, "Moss Garden").Level.Directory, "Moss Garden.prj2"), Path.Combine(session.Session.Project.LevelsDirectory, "Fern", "Fern.prj2"));
			_ = await session.Session.UpdateDocumentAsync(static document => document with { Levels = [new LevelEntry("Fern", "Levels/Fern", null), .. document.Levels] });
		}

		parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		await page.RebuildAllLevelsCommand.ExecuteAsync(null);
		gate.SetResult();
		await read;
		await page.List.ReloadAsync();

		Assert.AreEqual(isFirstRead ? 3 : 4, page.List.AllRows.Count);
		Assert.IsTrue(page.List.AllRows.All(static row => row.IsBuilding));

		page.List.SelectedRow = page.List.AllRows[0];

		Assert.AreEqual((false, false, false), (page.List.DeleteCommand.CanExecute(null), page.List.RenameCommand.CanExecute(null), page.List.RebuildCommand.CanExecute(null)));

		parts.Builder.Gate.SetResult();
		_ = await page.Build.WhenIdleAsync();

		Assert.IsTrue(page.List.AllRows.All(static row => row.BuildState == LevelBuildState.Succeeded));
		Assert.IsTrue(page.List.DeleteCommand.CanExecute(null));
	}

	// Starts the scan when the gate opens.
	private sealed class GatedScanner(ILevelFolderScanner inner) : ILevelFolderScanner
	{
		public Task Gate { get; set; } = Task.CompletedTask;

		public Task<LevelScanResult> ScanAsync(Project project, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default)
			=> ScanAsync(() => project, updateGameSettings, progress, cancellationToken);

		public async Task<LevelScanResult> ScanAsync(Func<Project> currentProject, bool updateGameSettings = true, IProgress<LevelScanProgress>? progress = null, CancellationToken cancellationToken = default)
		{
			await Gate;

			return await inner.ScanAsync(currentProject, updateGameSettings, progress, cancellationToken);
		}
	}

	[TestMethod]
	public async Task TheEndOfTheBuildsTellsHowTheOneThatWasAskedForLastEnded()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		Assert.IsNull(await page.Build.WhenIdleAsync(), "Nothing was built.");

		await page.Build.RebuildAllAsync();
		Assert.AreEqual(BuildOutcome.Succeeded, (await page.Build.WhenIdleAsync())?.Outcome);

		using (session.BeginOperation("Update"))
			await page.Build.RebuildAllAsync();

		Assert.IsNull(await page.Build.WhenIdleAsync(), "The project is busy, so the build did not start.");

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		await page.Build.RebuildLevelAsync(Row(page, "Moss Garden"));
		await page.Build.RebuildLevelAsync(Row(page, "Salt Cellar"));

		Task<BuildResult?> end = page.Build.WhenIdleAsync();

		page.Build.CancelBuildCommand.Execute(null);
		Assert.AreEqual(BuildOutcome.Canceled, (await end)?.Outcome);
		Assert.IsFalse(page.Build.IsBuilding);

		File.Delete(Path.Combine(Row(page, "Moss Garden").Level.Directory, "Moss Garden.prj2"));
		await page.Build.RebuildLevelAsync(Row(page, "Moss Garden"));
		Assert.AreEqual(BuildOutcome.NothingToBuild, (await page.Build.WhenIdleAsync())?.Outcome);
	}

	[TestMethod]
	public async Task RebuildAllBuildsEveryLevelInTheOrderOfTheList()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		await page.RebuildAllLevelsCommand.ExecuteAsync(null);
		await page.Build.WhenIdleAsync();

		BuildRequest request = _parts.Builder.Requests.Single();

		CollectionAssert.AreEqual(new[] { "Moss Garden.prj2", "Salt Cellar.prj2", "Harbor Vault.prj2" }, request.Prj2Files.Select(Path.GetFileName).ToArray());
		Assert.IsTrue(page.List.AllRows.All(static row => row.BuildState == LevelBuildState.Succeeded));
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Summary.Succeeded(TombIDE.Shell.LevelManager.Heading.RebuildAll|3)", _parts.StatusBar.Message);
		Assert.IsFalse(_parts.StatusBar.HasProgress, "The mini bar goes when the build is done.");
	}

	[TestMethod]
	public async Task ALevelThatFailsIsMarkedListedAsAProblemAndOffersItsLinks()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.FailingFiles.Add("Salt Cellar.prj2");

		await page.RebuildAllLevelsCommand.ExecuteAsync(null);
		await page.Build.WhenIdleAsync();

		LevelRowViewModel salt = Row(page, "Salt Cellar");

		Assert.AreEqual(LevelBuildState.Failed, salt.BuildState);
		Assert.AreEqual(LevelBuildState.Succeeded, Row(page, "Moss Garden").BuildState, "The levels before and after the failure are built.");
		Assert.AreEqual(LevelBuildState.Succeeded, Row(page, "Harbor Vault").BuildState);

		BuildOutputLine failed = page.Build.Lines.Single(static line => line.Kind == BuildLineKind.Error && line.HasLevelActions);

		Assert.AreSame(salt, failed.Row);
		StringAssert.Contains(failed.Text, "A wad must be loaded.");
		Assert.IsTrue(page.Build.Problems.Any(static problem => !problem.IsWarning && problem.Level == "Salt Cellar"));
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Status.Failed(1)", _parts.StatusBar.ProblemText);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Summary.Failed(TombIDE.Shell.LevelManager.Heading.RebuildAll|2|1)", _parts.StatusBar.Message);

		// The failure count of the status bar goes with the output that showed it.
		page.Build.ClearCommand.Execute(null);

		Assert.IsFalse(_parts.StatusBar.HasProblem);

		// The links select the level.
		page.List.SelectedRow = null;
		page.Build.ShowSettingsCommand.Execute(failed);

		Assert.AreSame(salt, page.List.SelectedRow);
		Assert.IsFalse(page.Details.IsResourcesTab, "Level settings shows the Settings tab.");

		page.List.SelectedRow = null;
		page.Build.OpenInEditorCommand.Execute(failed);

		Assert.AreEqual(1, _parts.Starter.Programs.Count, "Open in Tomb Editor starts the level editor with the file of the level.");
	}

	[TestMethod]
	public async Task WhileABuildRunsTheCommandsThatWouldChangeTheListAreDisabled()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		LevelRowViewModel moss = Row(page, "Moss Garden");

		page.List.SelectedRow = moss;
		_ = page.List.RebuildCommand.ExecuteAsync(null);

		Assert.IsTrue(page.Build.IsBuilding);
		Assert.AreEqual(LevelBuildState.Running, moss.BuildState);
		Assert.IsFalse(page.RebuildAllLevelsCommand.CanExecute(null));
		Assert.IsFalse(page.List.CreateCommand.CanExecute(null));
		Assert.IsFalse(page.List.ImportCommand.CanExecute(null));
		Assert.IsFalse(page.List.RebuildCommand.CanExecute(null), "Re-build Level is disabled for the level that is building.");
		Assert.IsFalse(page.List.RenameCommand.CanExecute(null), "The level that Tomb Editor reads is not renamed under it.");
		Assert.IsFalse(page.List.DeleteCommand.CanExecute(null), "The level that Tomb Editor reads is not removed under it.");
		Assert.IsFalse(page.PublishCommand.CanExecute(null), "An archive would take the compiled level half written.");
		Assert.IsTrue(_parts.StatusBar.HasProgress);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Status.Building(Moss Garden)", _parts.StatusBar.Message);

		page.List.SelectedRow = Row(page, "Salt Cellar");

		Assert.IsTrue(page.List.RebuildCommand.CanExecute(null), "Another level can be queued.");
		Assert.IsTrue(page.List.RenameCommand.CanExecute(null), "A level that is not part of the build can be renamed.");
		Assert.IsTrue(page.List.DeleteCommand.CanExecute(null));

		_ = page.List.RebuildCommand.ExecuteAsync(null);

		Assert.AreEqual(LevelBuildState.Queued, Row(page, "Salt Cellar").BuildState);
		Assert.IsFalse(page.List.RenameCommand.CanExecute(null), "A queued level keeps the files that its request names.");
		Assert.IsFalse(page.List.DeleteCommand.CanExecute(null));

		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();

		Assert.IsTrue(page.RebuildAllLevelsCommand.CanExecute(null));
		Assert.IsTrue(page.PublishCommand.CanExecute(null));
		Assert.IsTrue(page.List.RenameCommand.CanExecute(null));
		Assert.IsTrue(page.List.DeleteCommand.CanExecute(null));
		Assert.IsTrue(page.List.CreateCommand.CanExecute(null));
		Assert.IsTrue(page.List.RebuildCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task ALevelThatIsRebuiltWhileAnotherBuildsWaitsInTheQueue()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		LevelRowViewModel moss = Row(page, "Moss Garden");
		LevelRowViewModel salt = Row(page, "Salt Cellar");

		_ = page.Build.RebuildLevelAsync(moss);
		_ = page.Build.RebuildLevelAsync(salt);

		Assert.AreEqual(LevelBuildState.Running, moss.BuildState);
		Assert.AreEqual(LevelBuildState.Queued, salt.BuildState);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Queued", salt.BuildText);
		Assert.IsTrue(salt.IsBuilding, "A queued level counts as building: Re-build Level is disabled for it.");

		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(2, _parts.Builder.Requests.Count);
		Assert.AreEqual("Salt Cellar.prj2", Path.GetFileName(_parts.Builder.Requests[1].Prj2Files.Single()));
		Assert.AreEqual(LevelBuildState.Succeeded, moss.BuildState);
		Assert.AreEqual(LevelBuildState.Succeeded, salt.BuildState);
	}

	[TestMethod]
	public async Task ALevelWhoseFileIsChosenWhileItBuildsShowsTheEndOfItsBuild()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		File.WriteAllText(Path.Combine(Row(page, "Moss Garden").Level.Directory, "Moss Garden night.prj2"), "level project");

		page.List.SelectedRow = Row(page, "Moss Garden");
		_ = page.List.RebuildCommand.ExecuteAsync(null);

		await page.Details.ChooseFileAsync("Moss Garden night.prj2");

		LevelRowViewModel moss = Row(page, "Moss Garden");

		Assert.AreEqual("~/Moss Garden night.prj2", moss.FileText);
		Assert.AreEqual("Moss Garden night.prj2", moss.Level.StartupFile);
		Assert.AreEqual(LevelBuildState.Running, moss.BuildState);
		Assert.IsFalse(page.List.RebuildCommand.CanExecute(null));

		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(LevelBuildState.Succeeded, moss.BuildState, "The build reports to the row that the list shows.");
		Assert.IsTrue(page.List.RebuildCommand.CanExecute(null));
		Assert.IsTrue(page.List.RenameCommand.CanExecute(null));
		Assert.IsTrue(page.List.DeleteCommand.CanExecute(null));
	}

	[TestMethod]
	public async Task CancelBuildStopsTheBuildAndEmptiesTheQueue()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		LevelRowViewModel moss = Row(page, "Moss Garden");
		LevelRowViewModel salt = Row(page, "Salt Cellar");

		_ = page.Build.RebuildLevelAsync(moss);
		_ = page.Build.RebuildLevelAsync(salt);

		Assert.IsTrue(page.Build.CancelBuildCommand.CanExecute(null));

		page.Build.CancelBuildCommand.Execute(null);

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(1, _parts.Builder.Canceled);
		Assert.AreEqual(1, _parts.Builder.Requests.Count, "The queued level is never started.");
		Assert.AreEqual(LevelBuildState.None, moss.BuildState);
		Assert.AreEqual(LevelBuildState.None, salt.BuildState);
		Assert.IsFalse(page.Build.IsBuilding);
		Assert.IsFalse(page.Build.CancelBuildCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Summary.Canceled(TombIDE.Shell.LevelManager.Build.Strip.Level(Moss Garden))", page.Build.Lines[^1].Text);
	}

	[TestMethod]
	public async Task AnEditorThatCannotBeStartedIsAnErrorLineAndLeavesTheRowsAsTheyWere()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Result = new BuildResult(BuildOutcome.EditorUnavailable, ExitCode: null, [], "Tomb Editor is not at 'x'.");

		LevelRowViewModel moss = Row(page, "Moss Garden");

		await page.Build.RebuildLevelAsync(moss);
		await page.Build.WhenIdleAsync();

		Assert.AreEqual(LevelBuildState.None, moss.BuildState);
		Assert.IsTrue(page.Build.Lines.Any(static line => line.Kind == BuildLineKind.Error && line.Text.Contains("Tomb Editor is not at", StringComparison.Ordinal)));
		Assert.IsFalse(page.Build.IsBuilding);
	}

	[TestMethod]
	public async Task ALevelWithNoFileIsRefusedWithoutStartingTheEditor()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		LevelRowViewModel moss = Row(page, "Moss Garden");

		foreach (string file in Directory.EnumerateFiles(moss.Level.Directory, "*.prj2"))
			File.Delete(file);

		await page.Build.RebuildLevelAsync(moss);

		Assert.AreEqual(0, _parts.Builder.Requests.Count);
		Assert.IsFalse(page.Build.IsBuilding);
		Assert.AreEqual("TombIDE.Shell.LevelManager.Build.Output.NoFile(Moss Garden)", page.Build.Lines.Single().Text);
		Assert.AreEqual(session.Name, "Verdant Temple");
	}

	[TestMethod]
	public async Task ClosingTheProjectCancelsItsBuild()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		_ = page.Build.RebuildAllAsync();

		Assert.IsTrue(page.Build.IsBuilding);

		_ = await _parts.Shell.CloseSessionAsync(session);

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(1, _parts.Builder.Canceled);
	}

	[TestMethod]
	public async Task OnlyTheProjectInFrontShowsItsBuildInTheStatusBar()
	{
		(ProjectSessionViewModel first, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		_ = page.Build.RebuildAllAsync();

		Assert.IsTrue(_parts.StatusBar.HasProgress);

		ProjectSessionViewModel second = await _parts.OpenAsync("Second Project", EngineIds.Ten);

		Assert.IsTrue(second.IsActive);
		Assert.IsFalse(first.IsActive);

		_parts.StatusBar.ReportProgress(null, null);
		_parts.Builder.Gate.SetResult();

		await page.Build.WhenIdleAsync();

		Assert.IsFalse(_parts.StatusBar.HasProblem, "A build of a project in the background leaves the status bar to the project in front.");
		Assert.AreEqual(LevelBuildState.Succeeded, page.List.AllRows[0].BuildState);
	}

	[TestMethod]
	public async Task TheCommandOfTheRegistryRebuildsEveryLevelFromTheLevelManager()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		ShellCommand rebuildAll = _parts.Shell.Commands.Find("levels.rebuildAll") ?? throw new AssertFailedException("The command is in the catalog.");

		Assert.IsTrue(rebuildAll.Command.CanExecute(null));

		rebuildAll.Command.Execute(null);

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(1, _parts.Builder.Requests.Count);
	}

	[TestMethod]
	public async Task ABuildThatACallerWaitsFor_EndsWithItsResult_AndShowsLikeABuildOfTheUser()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_parts.Builder.FailingFiles.Add("Salt Cellar.prj2");

		Task<BuildResult> all = page.Build.BuildAllAsync();

		Assert.IsTrue(page.Build.IsBuilding, "The build shows in the Output pane.");
		Assert.IsFalse(all.IsCompleted, "The answer waits for the end of the build.");

		_parts.Builder.Gate.SetResult();

		BuildResult result = await all;

		Assert.AreEqual(BuildOutcome.LevelsFailed, result.Outcome);
		Assert.AreEqual(3, result.Levels.Count);
		Assert.AreEqual(LevelBuildState.Failed, Row(page, "Salt Cellar").BuildState);

		BuildResult one = await page.Build.BuildLevelAsync(Row(page, "Moss Garden"));

		Assert.AreEqual(BuildOutcome.Succeeded, one.Outcome);
		Assert.AreEqual("Moss Garden.prj2", Path.GetFileName(_parts.Builder.Requests[^1].Prj2Files.Single()));
	}

	[TestMethod]
	public async Task ABuildThatACallerWaitsFor_IsQueuedBehindTheBuildThatRuns_AndEndsCanceledWhenTheQueueIsEmptied()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		Task<BuildResult> running = page.Build.BuildLevelAsync(Row(page, "Moss Garden"));
		Task<BuildResult> waiting = page.Build.BuildAllAsync();

		Assert.AreEqual(1, _parts.Builder.Requests.Count, "Re-build All waits for the level that builds.");
		Assert.AreEqual(LevelBuildState.Running, Row(page, "Moss Garden").BuildState, "The level that builds keeps showing its build.");
		Assert.AreEqual(LevelBuildState.Queued, Row(page, "Salt Cellar").BuildState);

		page.Build.CancelBuildCommand.Execute(null);

		Assert.AreEqual(BuildOutcome.Canceled, (await waiting).Outcome, "The build that waited never starts.");
		Assert.AreEqual(BuildOutcome.Canceled, (await running).Outcome);

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(1, _parts.Builder.Requests.Count);
	}

	[TestMethod]
	public async Task ChosenLevelsAreBuiltTogether_AndTheEndIsTold()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		List<LevelsBuiltMessage> told = [];

		session.Messenger.Register<LevelsBuiltMessage>(this, (_, message) => told.Add(message));

		string[] folders = [Row(page, "Salt Cellar").Level.Directory, Row(page, "Moss Garden").Level.Directory];
		BuildResult result = await page.Build.BuildLevelsAsync(folders);

		Assert.AreEqual(BuildOutcome.Succeeded, result.Outcome);
		Assert.AreEqual(1, _parts.Builder.Requests.Count, "Tomb Editor starts once for all of them.");
		CollectionAssert.AreEquivalent(folders, _parts.Builder.Requests[0].Levels.Select(static level => level.Directory).ToArray());

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(1, told.Count);
		Assert.AreSame(session.Session, told[0].Session);
		Assert.AreSame(result, told[0].Result);

		Assert.AreEqual(BuildOutcome.NothingToBuild, (await page.Build.BuildLevelsAsync(["No level"])).Outcome);
	}

	[TestMethod]
	public async Task ACallerCancelsItsOwnBuild_AndNoOtherOne()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel page) = await OpenAsync();
		List<LevelsBuiltMessage> told = [];

		session.Messenger.Register<LevelsBuiltMessage>(this, (_, message) => told.Add(message));

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		using var cancellation = new CancellationTokenSource();

		Task<BuildResult> running = page.Build.BuildLevelAsync(Row(page, "Moss Garden"));
		Task<BuildResult> waiting = page.Build.BuildLevelsAsync([Row(page, "Salt Cellar").Level.Directory], cancellation.Token);

		cancellation.Cancel();
		_parts.Builder.Gate.SetResult();

		Assert.AreEqual(BuildOutcome.Succeeded, (await running).Outcome);
		Assert.AreEqual(BuildOutcome.Canceled, (await waiting).Outcome);

		await page.Build.WhenIdleAsync();

		Assert.AreEqual(LevelBuildState.None, Row(page, "Salt Cellar").BuildState);
		Assert.AreEqual(1, told.Count, "The other build never ran.");
	}

	[TestMethod]
	public async Task ABuildThatIsCanceledWhileItWaits_EndsAtOnce_AndLeavesTheRowsOfTheOthers()
	{
		(_, LevelManagerPageViewModel page) = await OpenAsync();

		_parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		using var cancellation = new CancellationTokenSource();

		Task<BuildResult> running = page.Build.BuildLevelsAsync([Row(page, "Moss Garden").Level.Directory, Row(page, "Salt Cellar").Level.Directory]);
		Task<BuildResult> canceled = page.Build.BuildLevelsAsync([.. page.List.AllRows.Select(static row => row.Level.Directory)], cancellation.Token);

		Assert.AreEqual(LevelBuildState.Queued, Row(page, "Harbor Vault").BuildState);
		cancellation.Cancel();

		Assert.AreEqual(BuildOutcome.Canceled, (await canceled.WaitAsync(TimeSpan.FromSeconds(20))).Outcome);
		Assert.IsFalse(running.IsCompleted, "The first build still runs.");
		Assert.AreEqual(LevelBuildState.Running, Row(page, "Moss Garden").BuildState);
		Assert.AreEqual(LevelBuildState.Queued, Row(page, "Salt Cellar").BuildState, "The first build comes to it.");
		Assert.AreEqual(LevelBuildState.None, Row(page, "Harbor Vault").BuildState);

		Task<BuildResult> later = page.Build.BuildLevelAsync(Row(page, "Harbor Vault"));

		_parts.Builder.Gate.SetResult();

		Assert.AreEqual(BuildOutcome.Succeeded, (await running).Outcome);
		Assert.AreEqual(BuildOutcome.Succeeded, (await later).Outcome);
		Assert.AreEqual(2, _parts.Builder.Requests.Count);
	}
}
