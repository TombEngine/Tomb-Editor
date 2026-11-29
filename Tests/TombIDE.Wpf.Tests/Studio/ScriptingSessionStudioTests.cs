using System.Windows;
using System.Windows.Controls;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Studio;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Wpf.Studio;
using TombIDE.Wpf.Tests.Infrastructure;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Wpf.Tests.Studio;

/// <summary>
/// The studio of a session as the shell sees it (plan step 8.1), over a recording studio host: it starts the studio, mounts it into the surface that the view offers, takes it out of a surface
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
			Studio = new ScriptingSessionStudio(Session, Services, Host, parts.Host, parts.StatusBar, parts.Text, WpfTestHost.Dispatcher);
		}

		public TombIDE.Core.Sessions.ProjectSession Session { get; }

		public RecordingHost Host { get; }

		public DisposeCounter Services { get; }

		public ScriptingSessionStudio Studio { get; }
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

		public bool IsMounted => MountedInto is not null;

		public void RaiseExit()
			=> ExitRequested?.Invoke(this, EventArgs.Empty);

		public void RaiseExternalContentChanged()
			=> ExternalContentChanged?.Invoke(this, EventArgs.Empty);

		public void Start()
			=> StartCalls++;

		public void Mount(System.Windows.Forms.Control hostContainer, System.Windows.Forms.Form ownerForm)
			=> throw new NotSupportedException("The new IDE uses the WPF mount.");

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

		public ValueTask DisposeAsync()
			=> ValueTask.CompletedTask;

		Task<TombLib.Scripting.Integration.LevelScriptStatus> IScriptingStudioRequests.GetLevelStatusAsync(string levelName, CancellationToken cancellationToken)
			=> Task.FromResult(new TombLib.Scripting.Integration.LevelScriptStatus(false, false));

		Task IScriptingStudioRequests.RegisterLevelAsync(TombLib.Scripting.Integration.LevelRegistration level, CancellationToken cancellationToken)
			=> Task.CompletedTask;

		Task IScriptingStudioRequests.RenameLevelAsync(string oldName, string newName, CancellationToken cancellationToken)
		{
			RequestCalls.Add($"rename {oldName} {newName}");

			return Task.CompletedTask;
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
