using Microsoft.Extensions.DependencyInjection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using TombIDE.ScriptingStudio.Automation;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Integration;
using TombLib.WPF;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// The WPF mount of the hosting contract (plan step 8.1): the new TombIDE shows the studio as the child of a container of its window, and it must be able to take the studio out of that
/// container and put it into another one (a page that is shown again is a new view) without losing the studio, and to run the studios of several projects in one window.
/// </summary>
[TestClass]
public class WpfMountTests
{
	[TestMethod]
	public void Mount_MakesTheStudioTheChildOfTheContainer_AndRecordsTheHandleOfTheWindow() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		var container = new Border();

		fixture.Host.Mount(container, fixture.Window);

		Assert.IsNotNull(container.Child, "The placeholder is there until the workbench is built.");
		Assert.IsTrue(fixture.Host.IsMounted);
		Assert.AreEqual(new WindowInteropHelper(fixture.Window).Handle, fixture.Scope.OwnerHandle);
	});

	[TestMethod]
	public void Mount_StartsTheStudio_AndStartingItAgainOrMountingAgainStartsNothingTwice() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create(static services => services.AddScoped<IStudioStartupStep, CountingStep>());

		fixture.Host.Mount(new Border(), fixture.Window);
		fixture.Host.Start();
		fixture.Host.Mount(new Border(), fixture.Window);

		await fixture.Host.Startup;

		Assert.AreEqual(1, CountingStep.Starts);
	});

	[TestMethod]
	public void TheStudioThatIsMountedElsewhere_MovesToTheNewContainer_AndTheOldOneLetsGo() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		var first = new Border();
		var second = new Border();
		var content = new TextBlock { Text = "The workbench" };

		fixture.Host.Mount(first, fixture.Window);
		fixture.Scope.SetContent(content);

		Assert.AreSame(content, first.Child);

		// The new view offers its container before the old view said that it went away.
		fixture.Host.Mount(second, fixture.Window);

		Assert.IsNull(first.Child, "The old container lets go of the studio.");
		Assert.AreSame(content, second.Child, "The same content: nothing was built again.");
	});

	[TestMethod]
	public void Unmount_ReleasesTheContainer_KeepsTheStudio_AndMountingAgainShowsTheSameContent() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		var container = new Border();
		var content = new TextBlock { Text = "The workbench" };

		fixture.Host.Mount(container, fixture.Window);
		fixture.Scope.SetContent(content);
		fixture.Host.Unmount();

		Assert.IsNull(container.Child);
		Assert.IsFalse(fixture.Host.IsMounted);
		Assert.AreEqual(IntPtr.Zero, fixture.Scope.OwnerHandle, "The owner that the mount recorded is forgotten.");
		Assert.AreSame(content, fixture.Scope.Content, "The studio is not stopped by an unmount.");

		var again = new Border();

		fixture.Host.Mount(again, fixture.Window);

		Assert.AreSame(content, again.Child);
	});

	[TestMethod]
	public void ContentThatIsBuiltWhileNothingIsMounted_IsShownByTheNextMount() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		var content = new TextBlock { Text = "Built in the background" };

		// A started studio builds its workbench whether or not a container is there.
		fixture.Scope.SetContent(content);

		var container = new Border();

		fixture.Host.Mount(container, fixture.Window);

		Assert.AreSame(content, container.Child);
	});

	[TestMethod]
	public void Unmount_OfAStudioThatIsNotMounted_DoesNothing() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();

		fixture.Host.Unmount();
		fixture.Host.Unmount();

		Assert.IsFalse(fixture.Host.IsMounted);
	});

	[TestMethod]
	public void TheWpfMount_NeverRegistersTheWindowAsTheDialogOwner_AndAStudioThatStopsNeverForgetsOneThatTheHostRegistered() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		var shell = new Window { ShowInTaskbar = false };
		IntPtr shellHandle = new WindowInteropHelper(shell).EnsureHandle();

		try
		{
			// The host (the shell) registers its window once, for the dialogs of every studio.
			DialogOwner.Register(shellHandle);

			fixture.Host.Mount(new Border(), shell);

			Assert.AreEqual(shellHandle, DialogOwner.Handle, "The mount left the registration alone.");

			await fixture.Host.StopAsync();

			Assert.AreEqual(shellHandle, DialogOwner.Handle, "A studio that stops does not take the owner away from the others.");
		}
		finally
		{
			DialogOwner.Register(IntPtr.Zero);
			shell.Close();
		}
	});

	[TestMethod]
	public void TheWinFormsMount_StillRegistersItsFormAndForgetsItOnStop() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		using var form = new System.Windows.Forms.Form();
		using var container = new System.Windows.Forms.Panel();
		_ = form.Handle;

		fixture.Host.Mount(container, form);

		Assert.AreEqual(form.Handle, DialogOwner.Handle);

		await fixture.Host.StopAsync();

		Assert.AreEqual(IntPtr.Zero, DialogOwner.Handle);
	});

	[TestMethod]
	public void MountingIntoAWinFormsContainer_WhileMountedInAWpfOne_IsRefused_AndTheWpfOneCannotTakeAWinFormsStudio() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		using var form = new System.Windows.Forms.Form();
		using var panel = new System.Windows.Forms.Panel();
		_ = form.Handle;

		fixture.Host.Mount(new Border(), fixture.Window);

		Assert.ThrowsException<InvalidOperationException>(() => fixture.Host.Mount(panel, form));

		fixture.Host.Unmount();
		fixture.Host.Mount(panel, form);

		Assert.ThrowsException<InvalidOperationException>(() => fixture.Host.Mount(new Border(), fixture.Window));
	});

	[TestMethod]
	public void TheWinFormsMount_CanUnmountAndMountAgain() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		using var form = new System.Windows.Forms.Form();
		using var container = new System.Windows.Forms.Panel();
		_ = form.Handle;

		fixture.Host.Mount(container, form);

		Assert.AreEqual(1, container.Controls.Count);

		fixture.Host.Unmount();

		Assert.AreEqual(0, container.Controls.Count, "The ElementHost went with the mount.");

		fixture.Host.Mount(container, form);

		Assert.AreEqual(1, container.Controls.Count);
	});

	[TestMethod]
	public void AStudioThatNeverStarted_WritesNothingWhenItStops_AndAStartedOneRunsItsStopSteps() => WpfTestHost.RunAsync(async () =>
	{
		CountingStep.Reset();

		await using (Fixture idle = Fixture.Create(static services => services.AddScoped<IStudioStopStep, CountingStep>()))
			await idle.Host.StopAsync();

		Assert.AreEqual(0, CountingStep.Stops, "A studio that never ran has nothing to remember, and its stop steps would write an empty session over the one of the project.");

		await using Fixture started = Fixture.Create(static services =>
		{
			services.AddScoped<IStudioStartupStep, CountingStep>();
			services.AddScoped<IStudioStopStep, CountingStep>();
		});

		started.Host.Start();
		await started.Host.Startup;
		await started.Host.StopAsync();

		Assert.AreEqual(1, CountingStep.Stops);
	});

	[TestMethod]
	public void StoppingAMountedStudio_EmptiesItsContainer_AndTheWindowOutlivesIt() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create();
		var container = new Border();

		fixture.Host.Mount(container, fixture.Window);
		fixture.Scope.SetContent(new TextBlock());

		await fixture.Host.StopAsync();

		Assert.IsNull(container.Child);
		Assert.IsFalse(fixture.Host.IsMounted);
		Assert.AreNotEqual(IntPtr.Zero, new WindowInteropHelper(fixture.Window).Handle, "The window is the host's; the studio never closes it.");
	});

	[TestMethod]
	public void TwoStudiosInOneWindow_ShowOneAtATime_AndStoppingOneLeavesTheOtherMounted() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture first = Fixture.Create(source: new FakeProjectSource { DisplayName = "First" });
		await using Fixture second = Fixture.Create(source: new FakeProjectSource { DisplayName = "Second" });
		var region = new Border();
		var firstContent = new TextBlock { Text = "First" };
		var secondContent = new TextBlock { Text = "Second" };

		first.Scope.SetContent(firstContent);
		second.Scope.SetContent(secondContent);

		// The region of the window shows the studio of the project in front: the one that goes away is taken out first, as the view of a page does.
		first.Host.Mount(region, first.Window);

		Assert.AreSame(firstContent, region.Child);

		first.Host.Unmount();
		second.Host.Mount(region, first.Window);

		Assert.AreSame(secondContent, region.Child);

		second.Host.Unmount();
		first.Host.Mount(region, first.Window);

		Assert.AreSame(firstContent, region.Child, "The studio of the first project is as it was left.");

		await second.Host.StopAsync();

		Assert.AreSame(firstContent, region.Child, "Stopping the studio that is in the background changes nothing on screen.");
		Assert.IsTrue(first.Host.IsMounted);
	});

	[TestMethod]
	public void ARequestThatArrivesWhileTheStudioStarts_WaitsForTheStartup() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create(full: true);
		var gate = new TaskCompletionSource();

		fixture.Scope.SetStartup(gate.Task);

		var router = fixture.Services.GetRequiredService<ScriptRequestRouter>();
		Task<LevelScriptStatus> status = router.GetLevelStatusAsync("Temple");
		Task rename = router.RenameLevelAsync("Temple", "Palace");

		await Task.Delay(50);

		Assert.IsFalse(status.IsCompleted, "The settings that decide how a file is read are not loaded yet.");
		Assert.IsFalse(rename.IsCompleted);

		gate.SetResult();

		Assert.AreEqual(new LevelScriptStatus(false, false), await status);

		await rename;
	});

	[TestMethod]
	public void ARequestToAStudioThatNeverStarted_IsAnsweredAtOnce() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create(full: true);

		var router = fixture.Services.GetRequiredService<ScriptRequestRouter>();

		Assert.AreEqual(new LevelScriptStatus(false, false), await router.GetLevelStatusAsync("Temple"));
	});

	[TestMethod]
	public void ARequestThatIsCanceledWhileItWaits_IsCanceled() => WpfTestHost.RunAsync(async () =>
	{
		await using Fixture fixture = Fixture.Create(full: true);
		var gate = new TaskCompletionSource();
		using var cancellation = new CancellationTokenSource();

		fixture.Scope.SetStartup(gate.Task);

		var router = fixture.Services.GetRequiredService<ScriptRequestRouter>();
		Task<LevelScriptStatus> status = router.GetLevelStatusAsync("Temple", cancellation.Token);

		cancellation.Cancel();

		await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => status);
	});

	private sealed class CountingStep : IStudioStartupStep, IStudioStopStep
	{
		private static int s_starts;
		private static int s_stops;

		public static int Starts => Volatile.Read(ref s_starts);

		public static int Stops => Volatile.Read(ref s_stops);

		public StudioStage Stage => StudioStage.Load;

		public static void Reset()
		{
			s_starts = 0;
			s_stops = 0;
		}

		public Task StartAsync(CancellationToken cancellationToken)
		{
			_ = Interlocked.Increment(ref s_starts);

			return Task.CompletedTask;
		}

		public Task StopAsync(CancellationToken cancellationToken)
		{
			_ = Interlocked.Increment(ref s_stops);

			return Task.CompletedTask;
		}
	}

	/// <summary>One studio host over a plain service provider (the hosting slice only), with the window that the tests use as the host window.</summary>
	private sealed class Fixture : IAsyncDisposable
	{
		private readonly ServiceProvider _provider;
		private readonly AsyncServiceScope _scope;

		private Fixture(ServiceProvider provider, AsyncServiceScope scope, ScriptingStudioHost host, Window window)
		{
			_provider = provider;
			_scope = scope;
			Host = host;
			Window = window;
		}

		public ScriptingStudioHost Host { get; }

		public Window Window { get; }

		public IServiceProvider Services => _scope.ServiceProvider;

		public ProjectScope Scope => _scope.ServiceProvider.GetRequiredService<ProjectScope>();

		public static Fixture Create(Action<IServiceCollection>? configure = null, IScriptingStudioProjectSource? source = null, bool full = false)
		{
			CountingStep.Reset();

			var services = new ServiceCollection();

			services.AddSingleton<ILocalizationService, StubLocalization>();
			services.AddSingleton(WpfTestHost.Themes);

			// The whole studio composition for a test of the requests, the hosting slice alone for the others.
			if (full)
				_ = services.AddScriptingStudio(new UiDispatcherStub());
			else
				_ = services.AddStudioHosting().AddLogging();

			configure?.Invoke(services);

			ServiceProvider provider = services.BuildServiceProvider();
			var host = (ScriptingStudioHost)provider.GetRequiredService<IScriptingStudioHostFactory>().Create(source ?? new FakeProjectSource());

			// The scope is the host's own, and the tests look into it, as the other hosting tests do.
			AsyncServiceScope scope = ScopeOf(host);

			return new Fixture(provider, scope, host, new Window { ShowInTaskbar = false, Left = -10000, Top = -10000 });
		}

		public async ValueTask DisposeAsync()
		{
			await Host.StopAsync();
			await _provider.DisposeAsync();
			Window.Content = null;
			Window.Close();
		}

		private static AsyncServiceScope ScopeOf(IScriptingStudioHost host)
		{
			var field = typeof(ScriptingStudioHost).GetField("_scope", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

			return (AsyncServiceScope)field.GetValue(host)!;
		}
	}
}
