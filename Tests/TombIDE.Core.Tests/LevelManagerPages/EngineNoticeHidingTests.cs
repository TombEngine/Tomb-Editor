using TombIDE.Core.EnginePackages;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.Projects;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using TombLib.Scripting.State;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.LevelManagerPages;

/// <summary>
/// "Don't Show Again" on the engine update notice of the Level Manager (owner decision 2026-11-29): the notice is hidden for the version that it offered, in that project only; the item of the
/// status bar stays and opens the update; the answer is kept in the state folder of the project, so it stays when the project is opened again; a newer offered version shows the notice again.
/// </summary>
[TestClass]
public class EngineNoticeHidingTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static EngineUpdateStatus Available(Project project, string latest = "2.0.2.0")
		=> new(project.Engine, Version.Parse("1.9.1.0"), Version.Parse(latest), EngineUpdateState.Available, BlockReason: null, Package(project, latest), ["Engine/Bin/"]);

	private static EnginePackage Package(Project project, string version)
		=> new() { Engine = project.Engine.Id, Version = Version.Parse(version), FilePath = "TEN.zip", SourceName = "Bundled", SizeBytes = 7 * 1048576 };

	private async Task<(ProjectSessionViewModel Session, LevelManagerPageViewModel Page, SessionEngineStatus Engine)> OpenAsync(string path)
	{
		ShellOpenOutcome outcome = await _parts.Shell.OpenProjectAsync(path);

		Assert.IsTrue(outcome.IsOpen, outcome.Status.ToString());

		ProjectSessionViewModel session = outcome.Session ?? throw new AssertFailedException("No session.");
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		await page.Loaded;

		SessionEngineStatus engine = _parts.EngineStatus.For(session);

		await engine.RefreshAsync();

		return (session, page, engine);
	}

	private static string NoticeFileOf(ProjectSessionViewModel session)
		=> Path.Combine(ProjectStateFolder.GetPath(session.Session.Project.Root), ProjectStateFolder.StateFolderName, ProjectNoticeStore.FileName);

	[TestMethod]
	public async Task TheAvailableNoticeOffersDontShowAgainAfterTheUpdateButton()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(_, LevelManagerPageViewModel page, _) = await OpenAsync(_parts.CreateProject("Verdant Temple", EngineIds.Ten));

		EngineNoticeViewModel notice = page.EngineNotice ?? throw new AssertFailedException("The outdated engine has a notice.");

		CollectionAssert.AreEqual(new[] { "EngineNoticeAction", "EngineNoticeHide" }, notice.Actions.Select(static action => action.AutomationId).ToArray());
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Notice.DontShowAgain", notice.Actions[1].Label);
		Assert.IsTrue(notice.Actions[1].Command.CanExecute(null), "It is there even when the update cannot start, so that a blocked update can be hidden too.");
	}

	[TestMethod]
	public async Task DontShowAgainHidesTheNoticeButTheStatusBarKeepsTheUpdateAndOpensIt()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, LevelManagerPageViewModel page, SessionEngineStatus engine) = await OpenAsync(_parts.CreateProject("Verdant Temple", EngineIds.Ten));

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)page.EngineNotice!.Actions[1].Command).ExecuteAsync(null);

		Assert.IsNull(page.EngineNotice, "The notice is gone.");
		Assert.AreEqual(EngineStatusKind.UpdateAvailable, engine.Kind, "The engine is still outdated.");
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Available", _parts.StatusBar.EngineStateText, "The item of the status bar stays.");
		Assert.IsTrue(_parts.StatusBar.IsEngineStateWarning);
		Assert.IsTrue(_parts.StatusBar.EngineCommand.CanExecute(null));

		_parts.StatusBar.EngineCommand.Execute(null);

		Assert.AreEqual(ShellPageIds.UpdateEngine, session.Navigation.Current?.PageId, "Clicking the item still opens the update.");
	}

	[TestMethod]
	public async Task TheAnswerIsKeptInTheStateFolderOfTheProjectAndTheNoticeStaysGoneWhenTheProjectIsOpenedAgain()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		string path = _parts.CreateProject("Verdant Temple", EngineIds.Ten);
		(ProjectSessionViewModel session, LevelManagerPageViewModel page, _) = await OpenAsync(path);
		string file = NoticeFileOf(session);
		string projectFile = session.ProjectFile;

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)page.EngineNotice!.Actions[1].Command).ExecuteAsync(null);

		Assert.IsTrue(File.Exists(file), "The file is in .tide\\state of the project.");
		StringAssert.Contains(File.ReadAllText(file), "\"engine-update\": \"2.0.2.0\"");
		Assert.IsTrue(File.Exists(Path.Combine(ProjectStateFolder.GetPath(session.Session.Project.Root), ".gitignore")), "The store marks the state folder as it marks it for the studio.");

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		(_, LevelManagerPageViewModel again, SessionEngineStatus engine) = await OpenAsync(projectFile);

		Assert.AreEqual(EngineStatusKind.UpdateAvailable, engine.Kind);
		Assert.IsNull(again.EngineNotice, "The project is opened again and the notice stays hidden.");
		Assert.AreEqual("TombIDE.Shell.EngineUpdate.Item.Available", _parts.StatusBar.EngineStateText);
	}

	[TestMethod]
	public async Task ANewerOfferedVersionShowsTheNoticeAgainAndHidingItReplacesTheAnswer()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(ProjectSessionViewModel session, LevelManagerPageViewModel page, SessionEngineStatus engine) = await OpenAsync(_parts.CreateProject("Verdant Temple", EngineIds.Ten));

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)page.EngineNotice!.Actions[1].Command).ExecuteAsync(null);

		_parts.EngineUpdates.Status = project => Available(project, latest: "2.0.3.0");

		await engine.RefreshAsync();

		EngineNoticeViewModel notice = page.EngineNotice ?? throw new AssertFailedException("A newer version is a new offer.");

		StringAssert.Contains(notice.Message, "2.0.3.0");

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)notice.Actions[1].Command).ExecuteAsync(null);

		Assert.IsNull(page.EngineNotice);
		StringAssert.Contains(File.ReadAllText(NoticeFileOf(session)), "\"engine-update\": \"2.0.3.0\"");

		// The version that was hidden first is not offered again by a read: the answer is for the version that it was given for.
		_parts.EngineUpdates.Status = project => Available(project, latest: "2.0.2.0");

		await engine.RefreshAsync();

		Assert.IsNotNull(page.EngineNotice, "An answer for another version does not hide this one.");
	}

	[TestMethod]
	public async Task TheAnswerBelongsToTheProjectItWasGivenIn()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		(_, LevelManagerPageViewModel first, _) = await OpenAsync(_parts.CreateProject("Verdant Temple", EngineIds.Ten));

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)first.EngineNotice!.Actions[1].Command).ExecuteAsync(null);

		(_, LevelManagerPageViewModel second, _) = await OpenAsync(_parts.CreateProject("Sunken Vault", EngineIds.Ten));

		Assert.IsNotNull(second.EngineNotice, "Another project has its own answer.");
		Assert.IsNull(first.EngineNotice);
	}

	[TestMethod]
	public async Task AnAnswerThatCannotBeSavedHidesTheNoticeForTheSessionAndTheNoticeComesBackWithTheNextOpen()
	{
		_parts.EngineUpdates.Status = project => Available(project);

		string path = _parts.CreateProject("Verdant Temple", EngineIds.Ten);
		(ProjectSessionViewModel session, LevelManagerPageViewModel page, _) = await OpenAsync(path);

		// A file where the folder of the state should be: the write fails.
		string state = Path.Combine(ProjectStateFolder.GetPath(session.Session.Project.Root), ProjectStateFolder.StateFolderName);

		_ = Directory.CreateDirectory(ProjectStateFolder.GetPath(session.Session.Project.Root));
		File.WriteAllText(state, "in the way");

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)page.EngineNotice!.Actions[1].Command).ExecuteAsync(null);

		Assert.IsNull(page.EngineNotice, "It is hidden for this session whatever happened to the file.");

		File.Delete(state);

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		(_, LevelManagerPageViewModel again, _) = await OpenAsync(session.ProjectFile);

		Assert.IsNotNull(again.EngineNotice, "Nothing was saved, so the notice comes back.");
	}

	[TestMethod]
	public async Task AFileThatCannotBeReadShowsTheNoticeAndTheStoreReadsWhatItWrote()
	{
		var store = new ProjectNoticeStore();
		string root = Path.Combine(Path.GetTempPath(), "tombide-notices-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(root);

		try
		{
			Assert.IsNull(await store.GetHiddenAsync(root, ProjectNotices.EngineUpdate), "A project that was never asked has nothing hidden.");
			Assert.IsTrue(await store.HideAsync(root, ProjectNotices.EngineUpdate, "2.0.2.0"));
			Assert.IsTrue(await store.HideAsync(root, "other", "x"));
			Assert.AreEqual("2.0.2.0", await store.GetHiddenAsync(root, ProjectNotices.EngineUpdate), "The other notice did not replace it.");
			Assert.AreEqual("x", await store.GetHiddenAsync(root, "other"));

			File.WriteAllText(Path.Combine(root, ProjectStateFolder.Name, ProjectStateFolder.StateFolderName, ProjectNoticeStore.FileName), "{ this is not json");

			Assert.IsNull(await store.GetHiddenAsync(root, ProjectNotices.EngineUpdate), "A file that cannot be read shows the notice.");
			Assert.IsTrue(await store.HideAsync(root, ProjectNotices.EngineUpdate, "2.0.4.0"), "The next write replaces a damaged file.");
			Assert.AreEqual("2.0.4.0", await store.GetHiddenAsync(root, ProjectNotices.EngineUpdate));
		}
		finally
		{
			Directory.Delete(root, recursive: true);
		}
	}
}
