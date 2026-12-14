using CommunityToolkit.Mvvm.Messaging;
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
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts(static self => self.StandardPages());

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private static async Task<bool> HappenedAsync(TaskCompletionSource happened)
		=> await Task.WhenAny(happened.Task, Task.Delay(TimeSpan.FromSeconds(30))) == happened.Task;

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
	public async Task TheLevelListReadsTheProjectAgainWhenItsSessionChangesAndIgnoresAnotherSession()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		ProjectSessionViewModel other = await _parts.OpenAsync("Sunken Archive");
		var page = (LevelManagerPageViewModel)session.GetPage(ShellPageIds.Levels)!;

		await page.Loaded;

		var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		page.List.LevelsChanged += (_, _) => read.TrySetResult();

		_ = await other.Session.UpdateDocumentAsync(static document => document with { Name = "Sunken Archive Two" });

		await Task.Delay(100);

		Assert.IsFalse(read.Task.IsCompleted, "A change of another project is none of this list.");

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Verdant Temple Two" });

		Assert.IsTrue(await HappenedAsync(read), "The list read the project again.");
	}

	[TestMethod]
	public async Task TheGamePageRefreshesItsNamesAndFoldersWhenItsSessionChanges()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Game));

		var page = (GamePageViewModel)session.GetPage(ShellPageIds.Game)!;
		int refreshed = 0;

		page.Project.PropertyChanged += (_, e) =>
		{
			if (string.IsNullOrEmpty(e.PropertyName))
				refreshed++;
		};

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Verdant Temple Two" });

		Assert.AreEqual(1, refreshed);
	}

	[TestMethod]
	public async Task ThePluginListReadsThePluginsAgainWhenItsSessionChanges()
	{
		_ = Directory.CreateDirectory(_parts.Workspace.PathOf("ide/NGC"));

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Plugins));

		var page = (PluginManagerPageViewModel)session.GetPage(ShellPageIds.Plugins)!;

		await page.Loaded;

		var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		page.List.PluginsChanged += (_, _) => read.TrySetResult();

		_ = await session.Session.UpdateDocumentAsync(static document => document with { Name = "Sunken Archive Two" });

		Assert.IsTrue(await HappenedAsync(read), "The list read the plugins again.");
	}

	[TestMethod]
	public async Task TheMessengerLetsGoOfThePagesWhenTheSessionEnds()
	{
		_ = Directory.CreateDirectory(_parts.Workspace.PathOf("ide/NGC"));

		ProjectSessionViewModel session = await _parts.OpenAsync("Sunken Archive", EngineIds.Trng);

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Plugins));

		await ((PluginManagerPageViewModel)session.CurrentPage!).Loaded;

		Assert.IsTrue(session.NavigateTo(ShellPageIds.Game));

		var levels = (LevelManagerPageViewModel)session.GetPage(ShellPageIds.Levels)!;
		var plugins = (PluginManagerPageViewModel)session.GetPage(ShellPageIds.Plugins)!;
		var game = (GamePageViewModel)session.GetPage(ShellPageIds.Game)!;

		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(levels.List));
		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(plugins.List));
		Assert.IsTrue(_parts.Messenger.IsRegistered<SessionChangedMessage>(game));

		Assert.IsTrue(await _parts.Shell.CloseSessionAsync(session));

		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(levels.List), "A strong messenger would keep the list alive.");
		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(plugins.List));
		Assert.IsFalse(_parts.Messenger.IsRegistered<SessionChangedMessage>(game));
	}

	[TestMethod]
	public async Task DisposingAListUnregistersIt()
	{
		ProjectSessionViewModel session = await _parts.OpenAsync("Verdant Temple");
		var page = (LevelManagerPageViewModel)session.GetPage(ShellPageIds.Levels)!;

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
