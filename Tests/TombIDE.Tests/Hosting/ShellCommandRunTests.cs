using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using TombIDE.Core.Build;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Fixtures;
using TombIDE.Hosting;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.Presentation.Shell.Pages;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The commands of the shell in the command host, which keys start and extensions run: which rules are for the keys alone, when a run ends, who is told that it failed, and when an extension has to wait.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ShellCommandRunTests
{
	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	private sealed class NoMessages : IExtensionMessages
	{
		public void Show(string message, MessageKind kind = MessageKind.Information) { }
	}

	private static IProgramCommands CreateCommands(ShellParts parts, CommandHost host)
	{
		var program = new ExtensionProgram(new ExtensionEnvironment("TombIDE", "TombIDE", parts.Workspace.Root, parts.Workspace.Root, static () => "en"), new ExtensionNotices(new NoMessages()));
		var none = new ExtensionCommands([]);

		program.AnnounceReady();

		return new ProgramCommands(program, () => host, () => none, activity: new ShellActivity(parts.Shell, parts.Text));
	}

	private static LevelManagerPageViewModel OpenLevels(ShellParts parts)
	{
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Ten));
		var page = (LevelManagerPageViewModel)session.CurrentPage!;

		WpfTestHost.Await(page.Loaded);
		page.List.SelectedRow = page.List.Items[0];

		return page;
	}

	private static GamePageViewModel OpenGame(ShellParts parts)
	{
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("Verdant Temple", EngineIds.Trng));
		var page = (GamePageViewModel)session.GetPage(ShellPageIds.Game)!;

		WpfTestHost.Await(page.Loaded);

		return page;
	}

	// The window that the dialog of the program is, which waits for the user while the action runs.
	private static void ShowModal(Action action)
	{
		var window = new Window { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowInTaskbar = false };

		// The window is modal once it is shown.
		_ = window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
		{
			try
			{
				action();
			}
			finally
			{
				window.Close();
			}
		});
		_ = window.ShowDialog();
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheFocusKeepsAKeyFromACommand_AndNotAnExtension() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		using var host = new CommandHost();
		string folder = Directory.CreateTempSubdirectory("tombide-command-keys-").FullName;
		var editor = new TextBox();
		var studio = new StudioSurface { Child = editor };
		DependencyObject? focused = editor;
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text, StudioFocus.Over(() => focused), PageKeyFocus.Over(() => focused));
		LevelManagerPageViewModel page = OpenLevels(parts);
		int renames = 0;

		parts.Dialogs.LevelRenameAnswer = _ =>
		{
			renames++;

			return false;
		};

		_ = host.Register(contributor);

		try
		{
			WorkbenchKeyBindings keys = WpfTestHost.Await(WorkbenchKeyBindings.CreateAsync(
				host, contributor.CreateKeyBindings(PrimaryModifierProfile.Windows), Path.Combine(folder, "keys.json"), new NoEditor()));
			IProgramCommands commands = CreateCommands(parts, host);
			var launch = new KeyStroke(KeyCode.F4, KeyModifiers.None);
			var rename = new KeyStroke(KeyCode.F2, KeyModifiers.None);

			Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(launch), "The studio has the key.");
			Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(rename));

			CommandOutcome outcome = WpfTestHost.Await(commands.RunAsync(ShellCommandIds.LaunchGame));

			Assert.AreEqual(CommandOutcomeKind.Done, outcome.Kind, outcome.Reason);
			Assert.AreEqual(1, parts.Starter.Programs.Count);

			focused = null;
			Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(rename), "The list of levels does not have the focus.");
			outcome = WpfTestHost.Await(commands.RunAsync(ShellCommandIds.LevelRename));
			Assert.AreEqual(CommandOutcomeKind.Done, outcome.Kind, outcome.Reason);
			Assert.AreEqual(1, renames);

			Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(launch));
			WpfTestHost.WaitUntil(() => parts.Starter.Programs.Count == 2, "the key launched the game");
			Assert.IsNotNull(page.List.SelectedRow);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}

		GC.KeepAlive(studio);
	});

	[TestMethod]
	[Timeout(120000)]
	public void ARunEndsWithTheBuild_AndNoOtherCommandRunsForAnExtensionBefore() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		using var host = new CommandHost();
		LevelManagerPageViewModel page = OpenLevels(parts);

		_ = host.Register(new ShellCommandContributor(parts.Shell, parts.Text));

		IProgramCommands commands = CreateCommands(parts, host);

		parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		Task<CommandOutcome> build = commands.RunAsync(ShellCommandIds.LevelRebuildAll);

		WpfTestHost.WaitUntil(() => page.Build.IsBuilding, "the build runs");
		WpfTestHost.Flush();
		Assert.IsFalse(build.IsCompleted);

		CommandOutcome launch = WpfTestHost.Await(commands.RunAsync(ShellCommandIds.LaunchGame));

		Assert.AreEqual(CommandOutcomeKind.Unavailable, launch.Kind);
		StringAssert.StartsWith(launch.Reason, "TombIDE.Shell.Extensions.Building(Verdant Temple");
		Assert.AreEqual(0, parts.Starter.Programs.Count);

		// The user can still do it, as with the button.
		Assert.IsFalse(host.CanRun(ShellCommandIds.LevelRebuildAll), "The build runs once.");
		host.Start(ShellCommandIds.LaunchGame);
		WpfTestHost.WaitUntil(() => parts.Starter.Programs.Count == 1, "the key launched the game");

		// The next command comes right after the build, as an extension that builds and launches runs it.
		Task<CommandOutcome> next = LaunchAfterAsync();

		parts.Builder.Gate.SetResult();
		launch = WpfTestHost.Await(next);
		Assert.AreEqual(CommandOutcomeKind.Done, WpfTestHost.Await(build).Kind);
		Assert.AreEqual(CommandOutcomeKind.Done, launch.Kind, launch.Reason);
		Assert.AreEqual(2, parts.Starter.Programs.Count);

		async Task<CommandOutcome> LaunchAfterAsync()
		{
			_ = await build;

			return await commands.RunAsync(ShellCommandIds.LaunchGame);
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void ACommandOfTheGamePageEndsWithItsWork_AndTheNextOneRunsRightAfterIt() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		using var host = new CommandHost();
		GamePageViewModel page = OpenGame(parts);

		_ = host.Register(new ShellCommandContributor(parts.Shell, parts.Text));

		IProgramCommands commands = CreateCommands(parts, host);

		parts.Dialogs.LauncherRenameAnswer = static dialog =>
		{
			dialog.Name = "Cool Game";

			return true;
		};

		CommandOutcome rename = WpfTestHost.Await(commands.RunAsync(GameCommandIds.RenameLauncher));

		Assert.AreEqual(CommandOutcomeKind.Done, rename.Kind, rename.Reason);
		Assert.AreEqual("Cool Game.exe", page.Project.LauncherFileName);
		Assert.IsFalse(page.Busy.IsBusy);

		CommandOutcome next = WpfTestHost.Await(commands.RunAsync(ShellCommandIds.ShowStartPage));

		Assert.AreEqual(CommandOutcomeKind.Done, next.Kind, next.Reason);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFailureOfACommandOfTheGamePageIsTheOutcome_AndNoBoxForTheUser() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		using var host = new CommandHost();
		int unhandled = 0;

		_ = OpenGame(parts);
		_ = host.Register(new ShellCommandContributor(parts.Shell, parts.Text));
		parts.Dialogs.LauncherRenameAnswer = static _ => throw new InvalidOperationException("The dialog fails.");
		Dispatcher.CurrentDispatcher.UnhandledException += Count;

		try
		{
			CommandOutcome outcome = WpfTestHost.Await(CreateCommands(parts, host).RunAsync(GameCommandIds.RenameLauncher));

			WpfTestHost.Flush();
			Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Failed) { Reason = "The dialog fails." }, outcome);
			Assert.AreEqual(0, unhandled);
		}
		finally
		{
			Dispatcher.CurrentDispatcher.UnhandledException -= Count;
		}

		void Count(object sender, DispatcherUnhandledExceptionEventArgs e)
		{
			unhandled++;
			e.Handled = true;
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void ABuildThatBuiltNotEveryLevelIsNotDone_AndTheUserIsToldNoMoreThanBefore() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts(static self => self.StandardPages());
		using var host = new CommandHost();
		LevelManagerPageViewModel page = OpenLevels(parts);
		var messages = new UnexpectedErrorReporterTests.HoldingMessages();
		var ended = new List<CommandRunOutcome>();

		_ = host.Register(new ShellCommandContributor(parts.Shell, parts.Text));
		host.CommandRunCompleted += (_, e) => ended.Add(e.Result.Outcome);
		new UnexpectedErrorReporter(messages, parts.Text, "log.txt").Follow(host);

		IProgramCommands commands = CreateCommands(parts, host);

		parts.Builder.Result = new BuildResult(BuildOutcome.LevelsFailed, 1, [], null);

		foreach (string id in new[] { ShellCommandIds.LevelRebuild, ShellCommandIds.LevelRebuildAll })
			Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "TombIDE.Shell.LevelManager.Build.NotBuilt" }, WpfTestHost.Await(commands.RunAsync(id)));

		string status = parts.StatusBar.Message;

		host.Start(ShellCommandIds.LevelRebuildAll);
		WpfTestHost.WaitUntil(() => ended.Count == 1, "the run of the key ends");
		Assert.AreEqual(CommandRunOutcome.Unavailable, ended.Single());
		Assert.AreEqual(status, parts.StatusBar.Message);

		// The same for a build that the user cancels, and one that ends because the project closes.
		parts.Builder.Result = null;
		parts.Builder.Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		foreach (bool closes in new[] { false, true })
		{
			Task<CommandOutcome> build = commands.RunAsync(ShellCommandIds.LevelRebuildAll);

			WpfTestHost.WaitUntil(() => page.Build.IsBuilding, "the build runs");

			if (closes)
				_ = parts.Shell.CloseSessionAsync(parts.Shell.ActiveSession!);
			else
				page.Build.CancelBuildCommand.Execute(null);

			Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Cancelled) { Reason = "TombIDE.Shell.LevelManager.Build.Canceled" }, WpfTestHost.Await(build));
		}

		Assert.AreEqual(0, messages.Shown.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void NoCommandRunsForAnExtensionWhileADialogIsOpenOrThePageWorks() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		using var host = new CommandHost();
		ProjectSessionViewModel session = WpfTestHost.Await(parts.OpenAsync("First"));

		_ = host.Register(new ShellCommandContributor(parts.Shell, parts.Text));

		IProgramCommands commands = CreateCommands(parts, host);
		CommandOutcome? close = null;

		parts.Dialogs.RenameAnswer = dialog =>
		{
			dialog.Name = "Second";
			ShowModal(() => close = WpfTestHost.Await(commands.RunAsync(ShellCommandIds.CloseProject)));

			return true;
		};

		CommandOutcome rename = WpfTestHost.Await(commands.RunAsync(ShellCommandIds.RenameProject));

		Assert.AreEqual(CommandOutcomeKind.Done, rename.Kind, rename.Reason);
		Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "TombIDE.Shell.Extensions.WindowOpen" }, close);
		Assert.AreEqual("Second", parts.Shell.ActiveSession?.Name);

		using (session.IsBackground ? null : parts.Shell.ActiveSession!.BeginOperation("Update"))
			StringAssert.StartsWith(WpfTestHost.Await(commands.RunAsync(ShellCommandIds.ShowStartPage)).Reason, "TombIDE.Shell.Busy.Message(Second");

		Assert.AreEqual(CommandOutcomeKind.Done, WpfTestHost.Await(commands.RunAsync(ShellCommandIds.CloseProject)).Kind);
		Assert.AreEqual(0, parts.Shell.Sessions.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AFailureOfAKeyIsToldAsTheOneOfItsButton_AndAnExtensionLearnsItFromTheOutcome() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		using var host = new CommandHost();
		var messages = new UnexpectedErrorReporterTests.HoldingMessages();

		_ = WpfTestHost.Await(parts.OpenAsync("First"));
		_ = host.Register(new ShellCommandContributor(parts.Shell, parts.Text));
		_ = host.Register("extension", [CommandDescriptor.CreateWithoutResult("extension.test.run", CommandKind.Action, static (_, _) => throw new InvalidOperationException("No luck.")).WithTitle("Run")]);
		new UnexpectedErrorReporter(messages, parts.Text, "log.txt").Follow(host);
		parts.Dialogs.RenameAnswer = static _ => throw new InvalidOperationException("The dialog fails.");

		CommandOutcome outcome = WpfTestHost.Await(CreateCommands(parts, host).RunAsync(ShellCommandIds.RenameProject));

		Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Failed) { Reason = "The dialog fails." }, outcome);
		host.Start("extension.test.run");
		WpfTestHost.Flush();
		Assert.AreEqual(0, messages.Shown.Count, "The failure of a command of an extension has another report.");

		host.Start(ShellCommandIds.RenameProject);
		WpfTestHost.WaitUntil(() => messages.Shown.Count == 1, "the box of the error");
		Assert.IsTrue(host.CanRun(ShellCommandIds.RenameProject), "The command can run again.");
		messages.CloseAll();
	});
}
