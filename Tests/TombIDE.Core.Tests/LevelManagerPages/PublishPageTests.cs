using System.IO.Compression;
using TombIDE.Core.Projects;
using TombIDE.Core.Publish;
using TombIDE.Core.Tests.Shell;
using TombIDE.Fixtures;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Publish;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// The Publish page of the Level Manager: the archive path and its checks, what the archive will contain, Generate Archive with its progress, Cancel and the question about
/// an archive that is there, the footer after success, and the failures. The service is the real one over generated game files, except where a test needs one that waits or fails.
/// </summary>
[TestClass]
public class PublishPageTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Levels)> OpenAsync()
	{
		FixtureProject fixture = _parts.Workspace.CreateProject(EngineIds.Ten, name: "Verdant Temple");

		FixtureContent.AddGameFiles(fixture);

		ShellOpenOutcome outcome = await _parts.Shell.OpenProjectAsync(fixture.TrprojPath);
		ProjectSessionViewModel session = outcome.Session ?? throw new AssertFailedException("The project did not open.");
		var levels = (LevelManagerPageViewModel)session.CurrentPage!;

		await levels.Loaded;

		return (session, levels);
	}

	private static async Task<PublishPageViewModel> OpenPageAsync(ProjectSessionViewModel session, LevelManagerPageViewModel levels)
	{
		await levels.PublishCommand.ExecuteAsync(null);

		var page = (PublishPageViewModel)session.CurrentPage!;

		await page.Loaded;

		return page;
	}

	[TestMethod]
	public async Task ThePublishButtonOpensThePageWithTheSuggestedArchiveInTheProjectFolder()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();

		Assert.IsTrue(levels.PublishCommand.CanExecute(null));

		PublishPageViewModel page = await OpenPageAsync(session, levels);

		Assert.AreEqual(Path.Combine(session.Root, "Verdant_Temple.zip"), page.ArchivePath);
		Assert.AreEqual("TombIDE.Shell.Publish.Title", page.Heading.Crumbs[1]);
		Assert.IsFalse(page.HasArchiveError);
		Assert.IsTrue(page.CanGenerate);
		Assert.AreEqual(string.Empty, page.ReadmeText);
	}

	[TestMethod]
	public async Task ThePageListsWhatTheArchiveWillContainAndItsSize()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		Assert.AreEqual(3, page.Lines.Count);
		Assert.AreEqual("TombIDE.Shell.Publish.Plan.Engine", page.Lines[0].Label);
		StringAssert.StartsWith(page.Lines[0].Value, "TombIDE.Shell.Publish.Plan.Files(");
		Assert.AreEqual("TombIDE.Shell.Publish.Plan.ReadmeNone", page.Lines[2].Value);
		Assert.IsTrue(page.EstimatedSize.Length > 0);

		page.ReadmeText = "Verdant Temple\r\nA jungle temple.";

		Assert.AreEqual("TombIDE.Shell.Publish.Plan.ReadmeFromText", page.Lines[2].Value);
	}

	[TestMethod]
	public async Task ThePathIsCheckedAsItIsTyped()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		page.ArchivePath = string.Empty;

		Assert.AreEqual("TombIDE.Shell.Publish.Error.PathEmpty", page.ArchiveError);
		Assert.IsFalse(page.CanGenerate);

		page.ArchivePath = Path.Combine(session.Root, "release.txt");

		Assert.AreEqual("TombIDE.Shell.Publish.Error.NotZip", page.ArchiveError);

		page.ArchivePath = Path.Combine(session.Root, "no such folder", "release.zip");

		StringAssert.StartsWith(page.ArchiveError, "TombIDE.Shell.Publish.Error.FolderMissing(");

		page.ArchivePath = "bad|name?.zip";

		Assert.IsTrue(page.HasArchiveError);

		page.ArchivePath = Path.Combine(session.Root, "release.zip");

		Assert.IsFalse(page.HasArchiveError);
		Assert.IsTrue(page.CanGenerate);
	}

	[TestMethod]
	public async Task BrowseAsksForTheFileAndPutsItsPathInTheBox()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);
		string picked = Path.Combine(session.Root, "Elsewhere.zip");

		_parts.Dialogs.PickedSaveFile = picked;

		await page.BrowseCommand.ExecuteAsync(null);

		Assert.AreEqual(picked, page.ArchivePath);
		Assert.AreEqual("Verdant_Temple.zip", _parts.Dialogs.LastSaveOptions?.InitialFileName);
		Assert.IsFalse(_parts.Dialogs.LastSaveOptions!.OverwritePrompt, "The page asks about an archive that is there.");

		_parts.Dialogs.PickedSaveFile = null;

		await page.BrowseCommand.ExecuteAsync(null);

		Assert.AreEqual(picked, page.ArchivePath, "A canceled picker changes nothing.");
	}

	[TestMethod]
	public async Task GenerateWritesTheArchiveWithTheReadmeAndTheFooterSaysSo()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		page.ReadmeText = "Verdant Temple\r\nInstall: unzip and run the launcher.";

		await page.GenerateCommand.ExecuteAsync(null);

		Assert.AreEqual(PublishPageState.Done, page.State);
		Assert.IsTrue(File.Exists(page.ArchivePath));
		StringAssert.StartsWith(page.DoneText, "TombIDE.Shell.Publish.Done.Text(Verdant_Temple.zip|");
		Assert.AreEqual(page.ArchivePath, page.CreatedPath);
		Assert.AreEqual("TombIDE.Shell.Publish.Status.Created(Verdant_Temple.zip)", _parts.StatusBar.Message);
		Assert.IsFalse(_parts.StatusBar.HasProgress);
		Assert.IsFalse(page.IsBusy);

		using ZipArchive archive = ZipFile.OpenRead(page.ArchivePath);

		Assert.IsTrue(archive.Entries.Any(static entry => entry.FullName == "README.txt"));
		Assert.IsTrue(archive.Entries.Any(static entry => entry.FullName.StartsWith("Engine/", StringComparison.Ordinal)));

		page.ShowInExplorerCommand.Execute(null);

		CollectionAssert.AreEqual(new[] { page.ArchivePath }, _parts.Starter.Revealed);

		page.GenerateAgainCommand.Execute(null);

		Assert.AreEqual(PublishPageState.Ready, page.State);
		Assert.IsTrue(page.CanGenerate);
	}

	[TestMethod]
	public async Task AnArchiveThatIsThereIsReplacedOnlyWhenTheUserSaysSo()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		File.WriteAllText(page.ArchivePath, "old archive");

		_parts.Prompts.ConfirmAnswer = false;

		await page.GenerateCommand.ExecuteAsync(null);

		Assert.AreEqual("old archive", File.ReadAllText(page.ArchivePath), "A refused question leaves the archive.");
		Assert.AreEqual(PublishPageState.Ready, page.State);
		StringAssert.StartsWith(_parts.Prompts.Confirmations.Single(), "TombIDE.Shell.Publish.Replace.Message(Verdant_Temple.zip");

		_parts.Prompts.ConfirmAnswer = true;

		await page.GenerateCommand.ExecuteAsync(null);

		Assert.AreEqual(PublishPageState.Done, page.State);
		Assert.AreNotEqual("old archive", File.ReadAllText(page.ArchivePath, System.Text.Encoding.Latin1));
	}

	[TestMethod]
	public async Task AFileThatComesAfterTheLookStays_AndThePageSaysThatNothingWasWritten()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		page.PropertyChanged += (_, change) =>
		{
			if (change.PropertyName == nameof(PublishPageViewModel.ProgressText) && page.ProgressText == "TombIDE.Shell.Publish.Progress.Start")
				File.WriteAllText(page.ArchivePath, "another file");
		};

		await page.GenerateCommand.ExecuteAsync(null);

		Assert.AreEqual("another file", File.ReadAllText(page.ArchivePath));
		Assert.AreEqual((PublishPageState.Ready, true, 0), (page.State, page.SummaryIsError, _parts.Prompts.Confirmations.Count));
	}

	[TestMethod]
	public async Task AnArchiveWithNoFileCannotBeGenerated()
	{
		_parts.Publisher.Inner = new WaitingPublishService { EmptyPlan = true };

		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		Assert.IsFalse(page.CanGenerate);
		Assert.IsTrue(page.SummaryIsError);
		Assert.AreEqual("TombIDE.Shell.Publish.Error.NothingToPublish", page.SummaryText);
	}

	[TestMethod]
	public async Task CancelStopsTheArchiveAndLeavesNoFile()
	{
		_parts.Publisher.Inner = new WaitingPublishService();

		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		Task running = page.GenerateCommand.ExecuteAsync(null);

		Assert.IsTrue(page.IsBusy);
		Assert.IsFalse(page.IsFormEnabled, "The form is disabled while the archive is written.");
		Assert.IsFalse(page.Heading.BackCommand.CanExecute(null));
		Assert.AreEqual("TombIDE.Shell.Publish.Progress.File(50|Engine\\TombEngine.exe)", page.ProgressText);
		Assert.IsTrue(_parts.StatusBar.HasProgress);

		page.CancelCommand.Execute(null);

		await running;

		Assert.AreEqual(PublishPageState.Ready, page.State);
		Assert.IsFalse(page.IsBusy);
		Assert.AreEqual("TombIDE.Shell.Publish.Status.Canceled", page.SummaryText);
		Assert.IsFalse(File.Exists(page.ArchivePath));
	}

	[TestMethod]
	public async Task AFailureIsAnErrorLineAboveTheFooter()
	{
		_parts.Publisher.Inner = new WaitingPublishService { Failure = new PublishException(PublishProblem.WriteFailed, "x.zip", "disk full") };

		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);

		await page.GenerateCommand.ExecuteAsync(null);

		Assert.AreEqual(PublishPageState.Ready, page.State);
		Assert.IsTrue(page.SummaryIsError);
		StringAssert.StartsWith(page.SummaryText, "TombIDE.Shell.Publish.Error.Write(x.zip|");
		Assert.AreEqual("TombIDE.Shell.Publish.Status.Failed", _parts.StatusBar.Message);
	}

	[TestMethod]
	public async Task ThePageAsksForTheProjectOfTheSessionWhenItWritesSoAFolderRenameDoesNotBreakIt()
	{
		(ProjectSessionViewModel session, LevelManagerPageViewModel levels) = await OpenAsync();
		PublishPageViewModel page = await OpenPageAsync(session, levels);
		string oldRoot = session.Root;

		_ = await session.RenameAsync(new ProjectRenamer(), "Verdant Temple Final", renameFolder: true);

		Assert.AreNotEqual(oldRoot, session.Root);

		// The path in the box still names the old folder: the user is told, and the project that is published is the one at its new place.
		page.ArchivePath = Path.Combine(session.Root, "after rename.zip");

		await page.GenerateCommand.ExecuteAsync(null);

		Assert.AreEqual(PublishPageState.Done, page.State);
		Assert.IsTrue(File.Exists(page.ArchivePath));
	}

	[TestMethod]
	public async Task TheCommandOfTheRegistryOpensThePage()
	{
		(ProjectSessionViewModel session, _) = await OpenAsync();

		ShellCommand publish = _parts.Shell.Commands.Find(ShellCommandIds.LevelPublish) ?? throw new AssertFailedException("Publish is a command of the registry.");

		Assert.IsTrue(publish.Command.CanExecute(null));

		publish.Command.Execute(null);

		Assert.IsInstanceOfType(session.CurrentPage, typeof(PublishPageViewModel));
	}

	// A service that writes nothing: it reports half way and waits for its cancellation, or fails as told.
	private sealed class WaitingPublishService : IPublishService
	{
		public Exception? Failure { get; init; }

		public bool EmptyPlan { get; init; }

		public string SuggestFileName(Project project)
			=> new PublishService().SuggestFileName(project);

		public Task<PublishPlan> PlanAsync(Project project, CancellationToken cancellationToken = default)
			=> PlanAsync(() => project, cancellationToken);

		public Task<PublishPlan> PlanAsync(Func<Project> currentProject, CancellationToken cancellationToken = default)
			=> Task.FromResult(new PublishPlan(EmptyPlan ? [] : [new PublishEntry("Engine/TombEngine.exe", "x", 1024), new PublishEntry("Engine/Data/a.ten", "x", 2048)]));

		public Task<PublishResult> PublishAsync(Project project, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
			=> PublishAsync(() => project, request, progress, cancellationToken);

		public async Task<PublishResult> PublishAsync(Func<Project> currentProject, PublishRequest request, IProgress<PublishProgress>? progress = null, CancellationToken cancellationToken = default)
		{
			if (Failure is { } failure)
				throw failure;

			progress?.Report(new PublishProgress("Engine/TombEngine.exe", 1, 2));

			await Task.Delay(Timeout.Infinite, cancellationToken);

			throw new InvalidOperationException("Not reached.");
		}
	}
}
