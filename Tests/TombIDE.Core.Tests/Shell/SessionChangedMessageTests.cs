using CommunityToolkit.Mvvm.Messaging;
using TombIDE.Presentation.EngineUpdate;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// <see cref="SessionChangedMessage"/>: the shell publishes it when the project of a session changed, the pages of the session (the levels, the plugins, the Game page) read the project again
/// when they get it, and the messenger lets go of them when the session ends.
/// </summary>
[TestClass]
public class SessionChangedMessageTests
{
	private readonly ShellParts _parts = new(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	// The wait has a limit only so that a test that never gets its event fails and does not hang.
	private static async Task<bool> HappenedAsync(TaskCompletionSource happened)
	{
		try
		{
			await happened.Task.WaitAsync(TimeSpan.FromSeconds(30));

			return true;
		}
		catch (TimeoutException)
		{
			return false;
		}
	}

	private async Task<ProjectSessionViewModel> OpenPluginSessionAsync(string name)
	{
		_ = Directory.CreateDirectory(_parts.Workspace.PathOf("ide/NGC"));

		ProjectSessionViewModel session = await _parts.OpenAsync(name, EngineIds.Trng);

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Plugins));

		await session.PageOf<PluginManagerPageViewModel>(ShellPageIds.Plugins).Loaded;

		return session;
	}

	[TestMethod]
	public async Task AChangeOfTheProjectIsPublishedWithItsSession()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		ProjectSessionViewModel other = await _parts.OpenAsync("Sunken Archive");
		var seen = new Listener();

		_parts.Messenger.Register<SessionChangedMessage>(seen);

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Verdant Temple Two" });

		Assert.AreEqual(1, seen.Received.Count, "One change, one notice.");
		Assert.AreSame(session.Session, seen.Received[0].Session);
		Assert.AreEqual("Verdant Temple Two", session.Name, "The properties of the session are new when the notice comes.");
		Assert.AreNotSame(other.Session, seen.Received[0].Session);
	}

	[TestMethod]
	public async Task TheLevelListReadsTheProjectAgainWhenItsSessionChanges()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		var page = session.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels);

		await page.Loaded;

		var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		page.List.LevelsChanged += (_, _) => read.TrySetResult();

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Verdant Temple Two" });

		Assert.IsTrue(await HappenedAsync(read), "The list read the project again.");
	}

	[TestMethod]
	public async Task TheLevelListIgnoresTheChangeOfAnotherSession()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		ProjectSessionViewModel other = await _parts.OpenAsync("Sunken Archive");
		var page = session.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels);
		var otherPage = other.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels);

		await page.Loaded;
		await otherPage.Loaded;

		int reads = 0;
		var otherRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		page.List.LevelsChanged += (_, _) => reads++;
		otherPage.List.LevelsChanged += (_, _) => otherRead.TrySetResult();

		_ = await other.Session.UpdateDocumentAsync(static document => document with { Name = "Sunken Archive Two" });

		// Both lists would read at once if the change were for both; when the list of the other project has finished, the one of this project would have too.
		Assert.IsTrue(await HappenedAsync(otherRead), "The list of the other project read its project again.");
		Assert.AreEqual(0, reads, "The change of another project is none of this list.");
	}

	[TestMethod]
	public async Task TheGamePageRefreshesItsNamesAndFoldersWhenItsSessionChangesAndNotForAnother()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		ProjectSessionViewModel other = await _parts.OpenAsync("Sunken Archive");

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Game));

		var page = session.PageOf<GamePageViewModel>(ShellPageIds.Game);
		int refreshed = 0;

		page.Project.PropertyChanged += (_, e) =>
		{
			if (string.IsNullOrEmpty(e.PropertyName))
				refreshed++;
		};

		_ = await other.Session.UpdateDocumentAsync(static document => document with { Name = "Sunken Archive Two" });

		Assert.AreEqual(0, refreshed, "The change of another project is none of this page.");

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Verdant Temple Two" });

		Assert.AreEqual(1, refreshed);
	}

	[TestMethod]
	public async Task ThePluginListReadsThePluginsAgainWhenItsSessionChangesAndNotForAnother()
	{
		ProjectSessionViewModel session = await OpenPluginSessionAsync("Sunken Archive");
		ProjectSessionViewModel other = await _parts.OpenAsync("Salt Cellar", EngineIds.Trng);
		var page = session.PageOf<PluginManagerPageViewModel>(ShellPageIds.Plugins);
		int listed = _parts.Plugins.ListCalls;

		_ = await other.Session.UpdateDocumentAsync(static document => document with { Name = "Salt Cellar Two" });

		Assert.AreEqual(listed, _parts.Plugins.ListCalls, "The change of another project is none of this list: it does not list the plugins.");

		var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		page.List.PluginsChanged += (_, _) => read.TrySetResult();

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Sunken Archive Two" });

		Assert.IsTrue(await HappenedAsync(read), "The list read the plugins again.");
		Assert.IsTrue(_parts.Plugins.ListCalls > listed);
	}

	[TestMethod]
	public async Task TheMessengerLetsGoOfThePagesWhenTheSessionEnds()
	{
		ProjectSessionViewModel session = await OpenPluginSessionAsync("Sunken Archive");

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Game));

		var levels = session.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels);
		var plugins = session.PageOf<PluginManagerPageViewModel>(ShellPageIds.Plugins);
		var game = session.PageOf<GamePageViewModel>(ShellPageIds.Game);

		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(levels.List));
		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(plugins.List));
		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(game));

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(levels.List), "A strong messenger would keep the list alive.");
		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(plugins.List));
		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(game));
	}

	[TestMethod]
	public async Task ASessionThatEndedMakesNoPageThatTheMessengerWouldKeep()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		// A command that is asked after the session began to close (the title bar asks the Game page whether a command can run) must not make a page again.
		Assert.IsNull(session.GetPage(ShellPageIds.Game));
		Assert.IsNull(session.GetPage(ShellPageIds.Levels));
		Assert.IsNull(session.CurrentPage);
	}

	[TestMethod]
	public async Task APageThatIsMadeAgainForEachVisitEndsWhenTheSessionLeavesIt()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple", EngineIds.Ten);

		await session.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels).Loaded;

		Assert.IsTrue(session.NavigateTo(ShellPageIds.UpdateEngine));

		var update = session.CurrentPageAs<UpdateEnginePageViewModel>();

		Assert.IsTrue(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(update));

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Levels));

		Assert.IsFalse(_parts.Messenger.IsRegistered<BuildStateChangedMessage>(update), "The page was not kept, so the session lets go of it when it moves away.");
	}

	[TestMethod]
	public async Task DisposingAListUnregistersIt()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		var page = session.PageOf<LevelManagerPageViewModel>(ShellPageIds.Levels);

		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(page.List));

		page.Dispose();

		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(page.List));
	}

	internal sealed class Listener : IRecipient<SessionChangedMessage>
	{
		public List<SessionChangedMessage> Received { get; } = [];

		public void Receive(SessionChangedMessage message)
			=> Received.Add(message);
	}
}
