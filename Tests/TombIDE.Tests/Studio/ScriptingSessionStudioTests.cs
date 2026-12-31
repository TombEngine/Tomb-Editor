using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.QuickPick;
using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Navigation;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Studio;

/// <summary>
/// The studio of a session as the shell sees it, over a recording studio host: it starts the studio, mounts it into the surface that the view offers, takes it out of a surface
/// that went away and not out of a newer one, answers File &gt; Exit and the silent changes of the studio, and ends the services of the project with the studio.
/// </summary>
[TestClass]
public class ScriptingSessionStudioTests
{
	private static Fixture CreateFixture(ShellParts parts)
		=> new(parts);

	[TestMethod]
	public void StartRunsTheStudioOnce_AndNothingStartsAfterItStopped() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		fixture.Studio.Start();
		fixture.Studio.Start();

		Assert.AreEqual(2, fixture.Host.StartCalls, "The adapter forwards every call; the host is the one that starts once.");

		WpfTestHost.Await(fixture.Studio.StopAsync());

		fixture.Studio.Start();

		Assert.AreEqual(2, fixture.Host.StartCalls, "A studio that stopped starts nothing.");
	});

	[TestMethod]
	public void Mount_PutsTheStudioIntoTheSurfaceOfTheViewWithItsWindow_AndTellsTheStudioThatItsPlaceIsActive() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		StudioHostTarget target = NewTarget();

		fixture.Studio.Mount(target);

		Assert.AreSame(target.Surface, fixture.Host.MountedInto);
		Assert.AreSame(target.Owner, fixture.Host.MountedOwner);
		Assert.AreEqual(1, fixture.Host.TabActivations);
		Assert.IsTrue(fixture.Studio.IsMounted);
	});

	[TestMethod]
	public void AContainerThatIsNotAStudioTarget_IsRefused() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		Assert.ThrowsException<ArgumentException>(() => fixture.Studio.Mount(new object()));
	});

	[TestMethod]
	public void Unmount_TakesTheStudioOutOfTheContainerThatWentAway_AndIgnoresAnOlderOne() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		StudioHostTarget old = NewTarget();
		StudioHostTarget fresh = NewTarget();

		fixture.Studio.Mount(old);
		fixture.Studio.Mount(fresh);

		fixture.Studio.Unmount(old);

		Assert.AreEqual(0, fixture.Host.UnmountCalls, "The old view went away after the studio moved to the new one.");
		Assert.IsTrue(fixture.Studio.IsMounted);

		fixture.Studio.Unmount(fresh);

		Assert.AreEqual(1, fixture.Host.UnmountCalls);
		Assert.IsFalse(fixture.Studio.IsMounted);
	});

	[TestMethod]
	public void FileExitOfTheStudio_ClosesTheApplication_WhichAsksEveryProject() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		fixture.Host.RaiseExit();

		Assert.AreEqual(1, parts.Host.Exits);
	});

	[TestMethod]
	public void ASilentChangeOfTheStudio_IsReportedInTheStatusBarWithTheNameOfTheProject() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		fixture.Host.RaiseExternalContentChanged();

		StringAssert.Contains(parts.StatusBar.Message, "TombIDE.Shell.Studio.ExternalChange");
		StringAssert.Contains(parts.StatusBar.Message, fixture.Session.DisplayName);
	});

	[TestMethod]
	public void ASilentChangeOfTheStudio_IsPublishedToTheMessengerWithItsSession() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var listener = new ContentListener();

		parts.Messenger.Register<StudioContentChangedMessage>(listener);

		fixture.Host.RaiseExternalContentChanged();

		Assert.AreEqual(1, listener.Received.Count);
		Assert.AreSame(fixture.Session, listener.Received[0].Session, "The message names the session, so that the shell finds the project that the news is about.");
	});

	[TestMethod]
	public void TheFontOfTheEditorsReachesTheSessionWhenItChanges() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		int raised = 0;

		fixture.Studio.EditorFontChanged += (_, _) => raised++;

		Assert.AreEqual(new EditorFont("Consolas", 16.0), fixture.Studio.EditorFont);

		fixture.Host.ChangeEditorSettings(new StudioEditorFont("Consolas", 16.0));

		Assert.AreEqual(0, raised, "Another setting of the editors changed.");

		fixture.Host.ChangeEditorSettings(new StudioEditorFont("Courier New", 18.0));

		Assert.AreEqual(1, raised);
		Assert.AreEqual(new EditorFont("Courier New", 18.0), fixture.Studio.EditorFont);
	});

	[TestMethod]
	public void TheWindowGoingForwardAndBack_ReachesTheStudioAsAFocusChange() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		fixture.Studio.NotifyWindowActivated();
		fixture.Studio.NotifyWindowDeactivated();

		CollectionAssert.AreEqual(new[] { true, false }, fixture.Host.FocusChanges);
	});

	[TestMethod]
	public void TheCloseQuestionAndTheUnsavedWork_AreThoseOfTheStudio() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		Assert.IsFalse(fixture.Studio.HasUnsavedWork);

		fixture.Host.HasUnsavedWork = true;
		fixture.Host.AgreesToClose = false;

		Assert.IsTrue(fixture.Studio.HasUnsavedWork);
		Assert.IsFalse(WpfTestHost.Await(fixture.Studio.RequestCloseAsync()));

		fixture.Host.AgreesToClose = true;

		Assert.IsTrue(WpfTestHost.Await(fixture.Studio.RequestCloseAsync()));
	});

	[TestMethod]
	public void Stop_StopsTheHost_EndsTheServicesOfTheProject_AndTheStudioAnswersNothingAfterwards() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		StudioHostTarget target = NewTarget();
		var listener = new ContentListener();

		parts.Messenger.Register<StudioContentChangedMessage>(listener);

		fixture.Studio.Mount(target);

		Assert.AreNotSame(NoScriptRequests.Instance, fixture.Studio.ScriptRequests);

		WpfTestHost.Await(fixture.Studio.StopAsync());
		WpfTestHost.Await(fixture.Studio.StopAsync());

		Assert.AreEqual(1, fixture.Host.StopCalls, "Stopping twice stops once.");
		Assert.AreEqual(1, fixture.Services.Disposals, "The services of the project end with its studio.");
		Assert.AreSame(NoScriptRequests.Instance, fixture.Studio.ScriptRequests, "A request after the stop changes nothing instead of reaching a disposed scope.");

		fixture.Studio.Unmount(target);
		fixture.Studio.Mount(NewTarget());
		fixture.Host.RaiseExit();
		fixture.Host.RaiseExternalContentChanged();

		Assert.AreEqual(0, fixture.Host.UnmountCalls, "Nothing is taken out of a studio that stopped.");
		Assert.AreEqual(1, fixture.Host.MountCalls, "Nothing is mounted after the stop.");
		Assert.AreEqual(0, parts.Host.Exits, "The events of a stopped studio are not listened to.");
		Assert.AreEqual(0, listener.Received.Count, "A studio that stopped tells the messenger nothing.");
	});

	[TestMethod]
	public void TheRequestsOfASession_AreMappedOverItsOwnHost() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture first = CreateFixture(parts);
		Fixture second = CreateFixture(parts);

		WpfTestHost.Await(first.Studio.ScriptRequests.RenameLevelAsync("A", "B"));

		CollectionAssert.AreEqual(new[] { "rename A B" }, first.Host.RequestCalls);
		Assert.AreEqual(0, second.Host.RequestCalls.Count, "The studio of another session is not reached.");
	});

	[TestMethod]
	public void TheStudioIsGivenTheShellBeforeItStarts_SoItMakesNoPaletteAndNoHistoryOfItsOwn() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		Assert.IsNotNull(fixture.Host.ShellLink);
		Assert.AreEqual(0, fixture.Host.StartCalls, "The link is attached in the constructor, before the studio starts or mounts.");
	});

	[TestMethod]
	public void ABuildOfTheStudio_IsRefusedWhileAnOperationWorksInTheProject() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		ProjectSessionViewModel session = parts.Shell.ActiveSession ?? throw new AssertFailedException("No project.");

		Assert.IsNull(fixture.Host.ShellLink?.RefuseBuild());

		using (session.BeginOperation("Update Engine"))
		{
			string expected = $"TombIDE.Shell.Busy.Message({session.Name}|Update Engine)";

			Assert.AreEqual(expected, fixture.Host.ShellLink?.RefuseBuild());
			Assert.AreEqual(expected, parts.StatusBar.Message, "The user reads why nothing was built.");
		}

		Assert.IsNull(fixture.Host.ShellLink?.RefuseBuild());
	});

	[TestMethod]
	public void ThePaletteCommandsOfTheStudio_OpenTheQuickPickOfTheShell() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		fixture.Host.ShellLink?.OpenQuickPick("@");
		fixture.Host.ShellLink?.OpenQuickPick(":42");

		CollectionAssert.AreEqual(new[] { "@", ":42" }, fixture.OpenedQuickPicks);
	});

	[TestMethod]
	public void TheModesOfTheStudio_ReachTheShellAndAreNoneAfterTheStop() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var mode = new QuickPickMode(new PrefixOnlyProvider(">"), ">");

		Assert.AreEqual(0, fixture.Studio.QuickPickModes.Count);

		fixture.Host.QuickPickModes = [mode];

		Assert.AreSame(mode, fixture.Studio.QuickPickModes.Single());

		WpfTestHost.Await(fixture.Studio.StopAsync());

		Assert.AreEqual(0, fixture.Studio.QuickPickModes.Count);
	});

	[TestMethod]
	public void APlaceThatTheStudioReports_ReachesTheShellWithItsToken_AndNothingAfterTheStop() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var token = new object();
		var reported = new List<NavigationLocation>();

		fixture.Studio.PlaceChanged += (_, e) => reported.Add(e.Place);
		fixture.Host.ShellLink?.ReportPlace(new StudioPlace("C:\\a.lua", 12, token));

		Assert.AreEqual(1, reported.Count);
		Assert.AreEqual("C:\\a.lua", reported[0].Document);
		Assert.AreEqual(12, reported[0].Line);
		Assert.AreSame(token, reported[0].Token);

		WpfTestHost.Await(fixture.Studio.StopAsync());

		fixture.Host.ShellLink?.ReportPlace(new StudioPlace("C:\\a.lua", 20));

		Assert.AreEqual(1, reported.Count, "A studio that stopped says nothing.");
	});

	[TestMethod]
	public void AskedToShowAPlace_TheStudioGetsTheTokenAndAnswersThePlaceAsShown() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var token = new object();

		fixture.Host.ResolvePlace = place => place with { Line = place.Line + 5 };

		NavigationLocation? shown = WpfTestHost.Await(fixture.Studio.ShowPlaceAsync(new NavigationLocation("C:\\a.lua", 10, token)));

		Assert.AreEqual(new StudioPlace("C:\\a.lua", 10, token), fixture.Host.ShownPlaces.Single());
		Assert.AreEqual(new NavigationLocation("C:\\a.lua", 15, token), shown);

		fixture.Host.ResolvePlace = static _ => null;

		Assert.IsNull(WpfTestHost.Await(fixture.Studio.ShowPlaceAsync(new NavigationLocation("C:\\gone.lua", 1))), "A place that cannot be shown is answered with nothing.");

		WpfTestHost.Await(fixture.Studio.StopAsync());

		Assert.IsNull(WpfTestHost.Await(fixture.Studio.ShowPlaceAsync(new NavigationLocation("C:\\a.lua", 10))));
		Assert.AreEqual(2, fixture.Host.ShownPlaces.Count, "A studio that stopped is not asked.");
	});

	[TestMethod]
	public void WhileAPlaceIsBeingShown_WhatTheStudioReportsIsNotAMoveOfTheUser() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var gate = new TaskCompletionSource<StudioPlace?>();
		var reported = new List<NavigationLocation>();

		fixture.Studio.PlaceChanged += (_, e) => reported.Add(e.Place);
		fixture.Host.ShowHandler = _ => gate.Task;

		Task<NavigationLocation?> show = fixture.Studio.ShowPlaceAsync(new NavigationLocation("C:\\a.lua", 10));

		fixture.Host.ShellLink?.ReportPlace(new StudioPlace("C:\\b.lua", 3));

		Assert.AreEqual(0, reported.Count, "The place that the studio goes through on its way is not recorded.");

		gate.SetResult(new StudioPlace("C:\\a.lua", 10));
		_ = WpfTestHost.Await(show);

		fixture.Host.ShellLink?.ReportPlace(new StudioPlace("C:\\b.lua", 3));

		Assert.AreEqual(1, reported.Count, "After the show the studio is reported again.");
	});

	[TestMethod]
	public void AShowThatFailsStillEndsTheSuppression() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var reported = new List<NavigationLocation>();

		fixture.Studio.PlaceChanged += (_, e) => reported.Add(e.Place);
		fixture.Host.ShowHandler = static _ => Task.FromException<StudioPlace?>(new InvalidOperationException("The file could not be opened."));

		Assert.ThrowsException<InvalidOperationException>(() => WpfTestHost.Await(fixture.Studio.ShowPlaceAsync(new NavigationLocation("C:\\a.lua", 10))));

		fixture.Host.ShellLink?.ReportPlace(new StudioPlace("C:\\b.lua", 3));

		Assert.AreEqual(1, reported.Count);
	});

	[TestMethod]
	public void ThePlaceCommitOfTheShellReachesTheStudio_AndNothingAfterTheStop() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);

		fixture.Studio.CommitPlace();

		Assert.AreEqual(1, fixture.Host.Commits);

		WpfTestHost.Await(fixture.Studio.StopAsync());

		fixture.Studio.CommitPlace();

		Assert.AreEqual(1, fixture.Host.Commits);
	});

	[TestMethod]
	public void TheTokenOfAPlaceTellsTheShellWhereThePlaceIsNow_AndTheStudioGetsItsOwnTokenBack() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Fixture fixture = CreateFixture(parts);
		var token = new StudioToken { Line = 12 };
		var reported = new List<NavigationLocation>();

		fixture.Studio.PlaceChanged += (_, e) => reported.Add(e.Place);
		fixture.Host.ShellLink?.ReportPlace(new StudioPlace("C:\\a.lua", 12, token));

		token.Line = 40;

		Assert.AreEqual(40, reported[0].Line, "Lines were added above the place; the history shows where it is now.");

		_ = WpfTestHost.Await(fixture.Studio.ShowPlaceAsync(reported[0]));

		Assert.AreSame(token, fixture.Host.ShownPlaces.Single().Token, "The studio is given the token that it made, not the shell's wrapper.");
	});

	[TestMethod]
	public void TheKeysOfBackAndForwardFallThroughTheStudio_BecauseTheStudioHasNoHistoryOfItsOwn()
	{
		Assert.IsTrue(StudioFocus.KeepsKeyInStudio(ShellCommandIds.NavigateBack));
		Assert.IsTrue(StudioFocus.KeepsKeyInStudio(ShellCommandIds.NavigateForward));
		Assert.IsTrue(StudioFocus.KeepsKeyInStudio(ShellCommandIds.LaunchGame));
		Assert.IsTrue(StudioFocus.KeepsKeyInStudio(ShellCommandIds.SwitchProject));
		Assert.IsFalse(StudioFocus.KeepsKeyInStudio(ShellCommandIds.GoToAnything), "Ctrl+P is the palette command of the studio, which opens the Quick Pick of the shell.");
	}

	private static StudioHostTarget NewTarget()
		=> new(new Border(), new Window());

	/// <summary>One studio over a recording host, for a project that the shell fixtures make.</summary>
	private sealed class Fixture
	{
		public Fixture(ShellParts parts)
		{
			Session = WpfTestHost.Await(parts.OpenAsync("Studio " + Guid.NewGuid().ToString("N")[..6], EngineIds.Ten)).Session;
			Host = new RecordingHost();
			Services = new DisposeCounter();
			OpenedQuickPicks = [];
			Studio = new ScriptingSessionStudio(Session, Services, Host, parts.Host, parts.StatusBar, parts.Text, WpfTestHost.Dispatcher, OpenedQuickPicks.Add, parts.Messenger);
		}

		public TombIDE.Core.Sessions.ProjectSession Session { get; }

		public RecordingHost Host { get; }

		public DisposeCounter Services { get; }

		public ScriptingSessionStudio Studio { get; }

		public List<string> OpenedQuickPicks { get; }
	}

	internal sealed class ContentListener : IRecipient<StudioContentChangedMessage>
	{
		public List<StudioContentChangedMessage> Received { get; } = [];

		public void Receive(StudioContentChangedMessage message)
			=> Received.Add(message);
	}

	private sealed class StudioToken : IStudioPlaceToken
	{
		public int Line { get; set; }

		public int CurrentLine => Line;
	}

	private sealed class PrefixOnlyProvider(string prefix) : IQuickPickProvider
	{
		public string Prefix => prefix;

		public string Name => prefix;

		public string Placeholder => prefix;

		public Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
			=> Task.FromResult<IReadOnlyList<QuickPickItem>>([]);

		public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
			=> Task.CompletedTask;
	}

	private sealed class DisposeCounter : IAsyncDisposable
	{
		public int Disposals { get; private set; }

		public ValueTask DisposeAsync()
		{
			Disposals++;

			return ValueTask.CompletedTask;
		}
	}

	private sealed class RecordingHost : IScriptingStudioHost, IScriptingStudioRequests
	{
		public event EventHandler? ExitRequested;

		public event EventHandler? ExternalContentChanged;

		public event EventHandler? EditorFontChanged;

		public StudioEditorFont EditorFont { get; private set; } = new("Consolas", 16.0);

		public void ChangeEditorSettings(StudioEditorFont font)
		{
			EditorFont = font;

			EditorFontChanged?.Invoke(this, EventArgs.Empty);
		}

		public int StartCalls { get; private set; }

		public int MountCalls { get; private set; }

		public int UnmountCalls { get; private set; }

		public int StopCalls { get; private set; }

		public int TabActivations { get; private set; }

		public bool AgreesToClose { get; set; } = true;

		public bool HasUnsavedWork { get; set; }

		public Decorator? MountedInto { get; private set; }

		public Window? MountedOwner { get; private set; }

		public List<bool> FocusChanges { get; } = [];

		public List<string> RequestCalls { get; } = [];

		public IScriptingStudioRequests Requests => this;

		public event EventHandler? Started
		{
			add { }
			remove { }
		}

		public event EventHandler<StudioEditorMenuEventArgs>? EditorMenuOpening
		{
			add { }
			remove { }
		}

		public event EventHandler<StudioScriptBuiltEventArgs>? ScriptBuilt
		{
			add { }
			remove { }
		}

		public bool HasStarted => StartCalls > 0;

		public IStudioProblems Problems => throw new NotSupportedException("The recording host has no problems.");

		public IStudioPanes Panes => throw new NotSupportedException("The recording host has no panes.");

		public IStudioScripts Scripts => throw new NotSupportedException("The recording host has no scripts.");

		public Task<bool> StartAndWaitAsync(CancellationToken cancellationToken = default)
		{
			Start();

			return Task.FromResult(true);
		}

		public IScriptingStudioShellLink? ShellLink { get; private set; }

		public IReadOnlyList<QuickPickMode> QuickPickModes { get; set; } = [];

		public List<StudioPlace> ShownPlaces { get; } = [];

		public Func<StudioPlace, StudioPlace?>? ResolvePlace { get; set; }

		public void AttachShell(IScriptingStudioShellLink link)
			=> ShellLink = link;

		public Func<StudioPlace, Task<StudioPlace?>>? ShowHandler { get; set; }

		public int Commits { get; private set; }

		public void CommitPlace()
			=> Commits++;

		public Task<StudioPlace?> ShowPlaceAsync(StudioPlace place, CancellationToken cancellationToken = default)
		{
			ShownPlaces.Add(place);

			if (ShowHandler is { } handler)
				return handler(place);

			return Task.FromResult(ResolvePlace is null ? place : ResolvePlace(place));
		}

		public bool IsMounted => MountedInto is not null;

		public void RaiseExit()
			=> ExitRequested?.Invoke(this, EventArgs.Empty);

		public void RaiseExternalContentChanged()
			=> ExternalContentChanged?.Invoke(this, EventArgs.Empty);

		public void Start()
			=> StartCalls++;

		public void Mount(Decorator hostContainer, Window ownerWindow)
		{
			MountCalls++;
			MountedInto = hostContainer;
			MountedOwner = ownerWindow;
		}

		public void Unmount()
		{
			UnmountCalls++;
			MountedInto = null;
		}

		public Task<bool> RequestCloseAsync()
			=> Task.FromResult(AgreesToClose);

		public Task StopAsync()
		{
			StopCalls++;

			return Task.CompletedTask;
		}

		public void NotifyMainWindowFocusChanged(bool isFocused)
			=> FocusChanges.Add(isFocused);

		public void NotifyHostTabActivated()
			=> TabActivations++;

		public Task<IStudioTextEditor> CreateTextEditorAsync(CancellationToken cancellationToken = default)
			=> throw new NotSupportedException("The recording host makes no editor.");

		public Task<ScriptBuildReport> BuildScriptAsync(CancellationToken cancellationToken = default)
			=> throw new NotSupportedException("The recording host builds nothing.");

		public ValueTask DisposeAsync()
			=> ValueTask.CompletedTask;

		Task<TombLib.Scripting.Integration.LevelScriptStatus> IScriptingStudioRequests.GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
			=> Task.FromResult(new TombLib.Scripting.Integration.LevelScriptStatus(false, false));

		Task<bool> IScriptingStudioRequests.RegisterLevelAsync(TombLib.Scripting.Integration.LevelRegistration level, CancellationToken cancellationToken)
			=> Task.FromResult(true);

		Task<(bool CanRename, bool CanRemove)> IScriptingStudioRequests.CheckLevelChangesAsync(string levelName, CancellationToken cancellationToken)
			=> Task.FromResult((true, true));

		Task<bool> IScriptingStudioRequests.RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
		{
			RequestCalls.Add($"rename {oldName} {newName}");

			return Task.FromResult(true);
		}

		Task<bool> IScriptingStudioRequests.RemoveLevelAsync(string levelName, CancellationToken cancellationToken)
		{
			RequestCalls.Add("remove " + levelName);

			return Task.FromResult(true);
		}

		Task IScriptingStudioRequests.AddPluginEntryAsync(string pluginName, CancellationToken cancellationToken)
			=> Task.CompletedTask;

		Task IScriptingStudioRequests.AddNgStringAsync(string text, CancellationToken cancellationToken)
			=> Task.CompletedTask;

		Task IScriptingStudioRequests.PluginsChangedAsync(CancellationToken cancellationToken)
			=> Task.CompletedTask;

		Task<bool> IScriptingStudioRequests.ChangeTextAsync(string file, Func<string, IReadOnlyList<ScriptTextChange>?> compute, string description, CancellationToken cancellationToken)
		{
			RequestCalls.Add("change text " + file);

			return Task.FromResult(true);
		}

		Task<bool> IScriptingStudioRequests.OpenAtAsync(string file, int line, int column, CancellationToken cancellationToken)
		{
			RequestCalls.Add("open at " + file + ":" + line + ":" + column);

			return Task.FromResult(true);
		}
	}
}
