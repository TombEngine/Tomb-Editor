using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.KeyBindings;
using DarkUI.WPF;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TestSupport;
using TombIDE.Core.Hosting;
using TombIDE.Core.Settings;
using TombIDE.Core.Tests.Shell;
using TombIDE.ExtensionHosting;
using TombIDE.Extensions;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.Studio;
using TombIDE.Tests.Infrastructure;
using TombIDE.Tests.Views;
using TombIDE.Views;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Commands;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Input;
using TombLib.WPF.Services.Abstract;
using EngineIds = TombIDE.Fixtures.EngineIds;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// The extensions in TombIDE, over the composition of the program: their commands in the title bar, under keys and in the shortcut table, their messages, what they learn about the project in front,
/// and their dialog.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TombIdeExtensionTests
{
	private const string Commands = """
		public sealed class Entry(IExtensionMessages messages, IProgram program, IProgramCommands commands) : IExtension
		{
			public void Register(IExtensionRegistration registration)
			{
				registration.Add(new SwitchOption("Loud", "Say it loudly"));
				registration.Add(new ExtensionCommand("Run", "Say hello", _ => { messages.Show("Hello from\r\n" + program.Name); return Task.CompletedTask; })
				{
					DefaultKey = "Ctrl+Alt+R",
					MenuPath = ["Greetings"]
				});
				registration.Add(new ExtensionCommand("Open", "Open too", _ => Task.CompletedTask) { DefaultKey = "Ctrl+O" });
				registration.Add(new ExtensionCommand("Fail", "Fail", _ => throw new InvalidOperationException("No luck.")));
				registration.Add(new ExtensionCommand("Later", "Later", _ => Task.Run(() => messages.Show("Done"))));
				registration.Add(new ExtensionCommand("List", "List", _ =>
				{
					var ids = new System.Collections.Generic.List<string>();

					foreach (var command in commands.GetAll())
						ids.Add(command.Id);

					messages.Show(string.Join(" ", ids));

					return Task.CompletedTask;
				}));
			}
		}
		""";

	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheCommandsAreInTheTitleBar_ThroughTheCompositionOfTheProgram() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombEditor", "TombIDE"], "Hello", "TombIDE", Commands);
		using var ide = new Ide(folder, id);

		_ = ide.Start();

		MenuItem menu = ide.FillMenu();
		MenuItem[] items = [.. menu.Items.Cast<MenuItem>()];
		StatusBarViewModel status = ide.Get<StatusBarViewModel>();

		Assert.AreEqual(Visibility.Visible, menu.Visibility);
		Assert.AreEqual("Greetings, Open too, Fail, Later, List", string.Join(", ", items.Select(static item => item.Header)));

		((MenuItem)items[0].Items[0]!).Command.Execute(null);
		WpfTestHost.WaitUntil(() => status.Message.Length > 0, "the message of the command");
		Assert.AreEqual("Hello: Hello from TombIDE", status.Message, "A message is one line in the status bar.");

		Find(items, "Later").Command.Execute(null);
		WpfTestHost.WaitUntil(() => status.Message == "Hello: Done", "the message from another thread");

		Find(items, "Fail").Command.Execute(null);
		WpfTestHost.WaitUntil(() => ide.Messages.Errors.Count > 0, "the failure of the command");
		StringAssert.Contains(ide.Messages.Errors.Single(), "No luck.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnItemStandsInTheBarOfTheShell_LeftOfTheNumberOfProjects() => WpfTestHost.Run(() =>
	{
		const string Counter = """
			public sealed class Entry : IExtension
			{
				public Entry(IExtensionStatusBar statusBar) => statusBar.Show(new StatusItem("Last backup 10:45"));

				public void Register(IExtensionRegistration registration) { }
			}
			""";

		using var folder = new ExtensionFolder();
		using var ide = new Ide(folder, folder.AddFor(["TombIDE"], "Counter", "TombIDE", Counter));
		using var parts = new ShellParts();

		_ = ide.Start();
		_ = WpfTestHost.Await(parts.OpenAsync("First", EngineIds.Ten));
		_ = WpfTestHost.Await(parts.OpenAsync("Second", EngineIds.Ten));

		var window = new ShellWindow(parts.Shell, new());
		var content = (FrameworkElement)window.Content;

		window.ShowExtensionStatusItems(ide.Get<ExtensionStatusBar>(), ide.Get<CommandHost>());
		_ = WpfTestHost.Render(content, 1100.0, 700.0, "status-bar-with-an-item");

		TextBlock[] texts = [.. FindAll<TextBlock>(window.StatusBarRegion).Where(static text => text.IsVisible || text.ActualWidth > 0.0).OrderBy(text => text.TranslatePoint(default, content).X)];
		string all = string.Join(" | ", texts.Select(static text => text.Text));

		Assert.AreEqual(22.0, window.StatusBarRegion.ActualHeight);
		StringAssert.Contains(all, "Last backup 10:45 | " + parts.StatusBar.ProjectCountText + " | " + parts.StatusBar.EngineText);
		StringAssert.StartsWith(all, parts.StatusBar.Message);

		static IEnumerable<T> FindAll<T>(DependencyObject root)
			where T : DependencyObject
		{
			for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
			{
				DependencyObject child = VisualTreeHelper.GetChild(root, i);

				if (child is T found)
					yield return found;

				foreach (T inner in FindAll<T>(child))
					yield return inner;
			}
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnExtensionForEveryProgramLearnsTheEngines_AndTheProgramTellsWhenItIsBusy() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombEditor", "TombIDE"], "Engines", "TombIDE", ExtensionFolder.EnginesCode);
		using var ide = new Ide(folder, id);
		string before = TrCatalog.GetMoveableName(TRVersion.Game.TR4, 0);

		_ = ide.Start();

		Assert.AreEqual(1, ide.Get<ExtensionHost>().Running.Count, ide.Get<ExtensionHost>().Failures.FirstOrDefault()?.Reason);
		Assert.IsNull(ide.Get<IProgramActivity>().GetBusyReason());
		Assert.AreEqual(before, TrCatalog.GetMoveableName(TRVersion.Game.TR4, 0), "The start does not wait for the catalogs of the engines.");

		StatusBarViewModel status = ide.Get<StatusBarViewModel>();

		((MenuItem)ide.FillMenu().Items[0]!).Command.Execute(null);
		WpfTestHost.WaitUntil(() => ide.Messages.Errors.Count > 0 || status.Message.Contains("LARA"), "the answer of the engines");
		Assert.AreEqual(string.Empty, string.Join(";", ide.Messages.Errors));
		StringAssert.Contains(status.Message, ExtensionFolder.EnginesAnswer);
	});

	[TestMethod]
	public void SeveralExtensionsAskForTheEnginesAtTheSameTime()
	{
		int[] rooms = new int[8];
		int[] slots = new int[8];

		_ = Parallel.For(0, rooms.Length, index =>
		{
			var engines = new TombLib.Extensions.GameData.EngineCatalog();

			slots[index] = engines.GetSlots("TombEngine").Count;
			rooms[index] = engines.Engines.Single(static engine => engine.Name == "TR5").MaxRooms ?? 0;
		});

		Assert.AreEqual(1023, rooms.Distinct().Single());
		Assert.IsTrue(slots.Distinct().Single() > 0);
	}

	[TestMethod]
	[Timeout(120000)]
	public void TheMenuStandsBeforeHelp_InTheForegroundOfTheTitleBar() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		Window window = TitleBarHitTestTests.Show(parts, out TitleBarView view);

		try
		{
			FrameworkElement help = TitleBarHitTestTests.Find(view, "Help");
			Point before = help.TranslatePoint(default, view);

			_ = view.ExtensionsMenuItem.Items.Add(new MenuItem { Header = "Run" });
			view.ExtensionsMenuItem.Visibility = Visibility.Visible;
			WpfTestHost.Flush();

			var text = (TextBlock)view.ExtensionsMenuItem.Header;

			_ = WpfTestHost.Render(view, view.ActualWidth, view.ActualHeight, "extensions-title-bar");
			Assert.AreEqual("Extensions", text.Text);
			Assert.AreEqual(WindowOptions.GetTitleBarForeground(view)?.ToString(), text.Foreground.ToString());
			Assert.AreEqual(before, help.TranslatePoint(default, view), "Help keeps its place.");
			Assert.IsTrue(text.TranslatePoint(new Point(text.ActualWidth, 0.0), view).X < before.X);
			Assert.IsTrue(text.ActualHeight > 0.0 && view.ExtensionsMenuItem.ActualHeight <= help.ActualHeight);
		}
		finally
		{
			window.Close();
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void ExtensionsSeeTheCommandsThatTheUserHasInTheShell_AndNoOthers() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombIDE"], "Hello", "TombIDE", Commands);
		using var ide = new Ide(folder, id);

		_ = ide.Start();

		ide.Get<ExtensionProgram>().AnnounceReady();

		StatusBarViewModel status = ide.Get<StatusBarViewModel>();

		Find(ide.FillMenu().Items.OfType<MenuItem>(), "List").Command.Execute(null);
		WpfTestHost.WaitUntil(() => status.Message.Length > 0, "the list of the command");

		string[] seen = status.Message["Hello: ".Length..].Split(' ');
		string[] shell = [.. ide.Get<ShellViewModel>().Commands.Commands.Select(static command => command.Id)];

		CollectionAssert.AreEquivalent(shell, seen.Where(static command => !ExtensionCommands.IsExtensionCommand(command)).ToArray());
		Assert.IsTrue(ide.Get<CommandHost>().Catalog.Descriptors.Count() > seen.Length, "The host has commands that are not in the menus.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnExtensionThatFailsToStartIsTurnedOffAndNamed_AndTheSwitchStartsNone() => WpfTestHost.Run(() =>
	{
		const string Code = """
			public sealed class Entry : IExtension
			{
				public void Register(IExtensionRegistration registration) => throw new InvalidOperationException("No luck.");
			}
			""";

		using var folder = new ExtensionFolder();
		string[] ids = [folder.AddFor(["TombIDE"], "Broken", "TombIDE", Code), folder.AddFor(["TombIDE"], "Hello", "TombIDE", Commands)];

		using (var safe = new Ide(folder, ids))
		{
			safe.Start(CommandLineOptions.NoExtensionsSwitch).ShowFailures();

			Assert.AreEqual(0, safe.Get<ExtensionHost>().Running.Count);
			Assert.AreEqual(0, safe.Store.Updates + safe.Messages.Errors.Count);
			Assert.AreEqual(Visibility.Collapsed, safe.FillMenu().Visibility);
		}

		using var ide = new Ide(folder, ids);

		ide.Start().ShowFailures();
		WpfTestHost.WaitUntil(() => ide.Saved.ExtensionsTurnedOn?.Count == 1, "the failed extension is turned off in the file");

		Assert.AreEqual("TombIDE: The extension \"Broken\" failed to start and was turned off:\nNo luck.", ide.Messages.Errors.Single());
		Assert.AreEqual(ids[1], ide.Saved.ExtensionsTurnedOn!.Single());
		Assert.AreEqual(1, ide.Get<ExtensionHost>().Running.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnExtensionIsOffUntilTheUserTurnsItOn_AndThenNothingIsStored() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		_ = folder.AddFor(["TombIDE"], "Hello", "TombIDE", Commands);
		using var ide = new Ide(folder);

		_ = ide.Start();

		Assert.AreEqual(1, ide.Get<ExtensionHost>().Found.Count);
		Assert.AreEqual(0, ide.Get<ExtensionHost>().Running.Count);
		Assert.AreEqual(Visibility.Collapsed, ide.FillMenu().Visibility);
		Assert.AreEqual(0, ide.Store.Updates);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheDialogStoresSwitchesAndOptions_AndStaysOpenWhenItCannot() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombIDE"], "Hello", "TombIDE", Commands);
		using var ide = new Ide(folder, id, "absent.extension");

		_ = ide.Start();
		WpfTestHost.Await(ide.Get<IExtensionSettings>().SetHiddenStatusItemsAsync([id, "absent.extension"]));

		var dialog = new ExtensionsDialogViewModel(ide.Get<Func<ExtensionsViewModel>>()(), ide.Get<TombIdeExtensionSettings>(), ide.Get<Nickelony.Toolkit.Localization.Localizer>());
		var view = new ExtensionsDialogView { DataContext = dialog };
		bool closed = false;
		var heard = new List<string>();
		IExtensionSettings settings = ide.Get<IExtensionSettings>();

		settings.OptionsChanged += () => heard.Add(settings.Options.GetValueOrDefault(id + "/Loud") ?? "none");
		dialog.CloseRequested += (_, _) => closed = true;
		((SwitchOptionRow)dialog.Page.Options.Groups.Single().Rows.Single()).IsOn = true;
		dialog.Page.Items.Single().IsOpen = true;
		_ = WpfTestHost.Render(view, 560.0, 440.0, "extensions-dialog");

		ide.Store.Refuses = true;
		Accept();
		WpfTestHost.WaitUntil(() => dialog.HasProblem, "the reason why nothing was stored");
		Assert.IsFalse(closed);
		StringAssert.Contains(dialog.Problem, "The file is in use.");

		ide.Store.Refuses = false;
		dialog.Page.Items.Single().IsTurnedOn = false;
		dialog.Page.Items.Single().IsInStatusBar = true;
		Accept();
		WpfTestHost.WaitUntil(() => closed, "the dialog closes");

		Assert.AreEqual("absent.extension", string.Join(", ", ide.Saved.ExtensionsTurnedOn!));
		Assert.AreEqual("absent.extension", string.Join(", ", ide.Saved.ExtensionsHiddenInStatusBar!));
		Assert.AreEqual("True", ide.Saved.ExtensionOptions![id + "/Loud"]);
		Assert.AreEqual("True", ide.Get<IExtensionSettings>().Options[id + "/Loud"], "An extension that runs reads the new value at once.");
		Assert.AreEqual("True", string.Join(", ", heard), "It hears of the values that were stored, once, and not of those that could not be stored.");

		void Accept()
			=> ((IDialogViewModel)dialog).AcceptCommand!.Execute(null);
	});

	[TestMethod]
	[Timeout(120000)]
	public void OptionsThatExtensionsSetAtTheSameTime_AreAllSaved_AndNoneWhenTheFileIsInUse() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		using var ide = new Ide(folder);
		IExtensionSettings settings = ide.Get<IExtensionSettings>();

		WpfTestHost.Await(Task.WhenAll(Enumerable.Range(0, 20).Select(number => settings.ChangeOptionsAsync(stored => new Dictionary<string, string>(stored) { ["test.Hello/" + number] = "True" }))));
		Assert.AreEqual(20, ide.Saved.ExtensionOptions!.Count);
		Assert.AreEqual(20, settings.Options.Count);

		ide.Store.Refuses = true;
		Assert.ThrowsException<IOException>(() => WpfTestHost.Await(settings.ChangeOptionsAsync(static _ => new Dictionary<string, string>())));
		Assert.AreEqual(20, settings.Options.Count);
	});

	[TestMethod]
	[Timeout(120000)]
	public void TheKeysAreInTheShortcutTable_AndAKeyOfTheShellIsNotTaken() => WpfTestHost.Run(() =>
	{
		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombIDE"], "Hello", "TombIDE", Commands);
		using var ide = new Ide(folder, id);

		_ = ide.Start();

		IShortcutSource shell = WpfTestHost.Await(ide.Get<ShellShortcutSources>().GetSourcesAsync(CancellationToken.None))[0];
		ShortcutCommand[] commands = [.. shell.Commands.Where(static command => ExtensionCommands.IsExtensionCommand(command.CommandId))];

		Assert.AreEqual("Hello: Say hello, Hello: Open too, Hello: Fail, Hello: Later, Hello: List", string.Join(", ", commands.Select(static command => command.Title)));
		Assert.IsTrue(commands.All(static command => command is { Category: "Extensions", Place: ShortcutPlace.Everywhere }), commands[0].Category);
		Assert.AreEqual(1, shell.GetBindings(commands[0].CommandId).Count);
		Assert.AreEqual(0, shell.GetBindings(commands[1].CommandId).Count, "Ctrl+O opens a project.");
	});

	[TestMethod]
	[Timeout(120000)]
	public void AKeyInAStudioIsTheStudiosFirst_AndThenOfTheExtension() => WpfTestHost.Run(() =>
	{
		using var parts = new ShellParts();
		using var host = new CommandHost();
		string folder = Directory.CreateTempSubdirectory("tombide-extension-keys-").FullName;
		int runs = 0;
		bool studioTakesKey = true;
		var editor = new TextBox();
		var other = new TextBox();
		UIElement focused = editor;
		var studio = new Border { Child = editor };
		var content = new StackPanel { Children = { new StudioSurface { Child = studio }, other } };
		var window = new Window { Content = content, Width = 300, Height = 200, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };
		StudioFocus focus = StudioFocus.Over(() => focused);

		studio.PreviewKeyDown += (_, e) => e.Handled = studioTakesKey;
		_ = host.Register("extension", [CommandDescriptor.CreateWithoutResult("extension.test.run", CommandKind.Action, (_, _) => { runs++; return Task.CompletedTask; }).WithTitle("Run")]);

		WorkbenchKeyBindings keys = WpfTestHost.Await(WorkbenchKeyBindings.CreateAsync(
			host,
			[WorkbenchKeyBinding.Create("extension.test.run", KeyScope.Global, new KeyStroke(KeyCode.F9, KeyModifiers.None))],
			Path.Combine(folder, "keys.json"),
			new NoEditor()));
		using var router = new WorkbenchKeyRouter(keys, gate: new StudioKeyGate(focus));

		try
		{
			window.Show();

			using IDisposable attachment = router.Attach(window);
			using IDisposable fallThrough = StudioKeyFallThrough.Attach(window, keys, focus);

			Press(editor);
			Assert.AreEqual(0, runs, "The studio has the key for itself.");

			studioTakesKey = false;
			Press(editor);
			Assert.AreEqual(1, runs, "The studio let the key through.");

			focused = other;
			Press(other);
			Assert.AreEqual(2, runs, "Outside the studio.");
		}
		finally
		{
			window.Close();
			Directory.Delete(folder, recursive: true);
		}

		// A key press as the input manager raises it: the preview event, then, when nothing took it, the event that bubbles up.
		static void Press(UIElement target)
		{
			PresentationSource source = PresentationSource.FromVisual(target)!;
			var preview = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.F9) { RoutedEvent = Keyboard.PreviewKeyDownEvent };

			target.RaiseEvent(preview);

			if (!preview.Handled)
				target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.F9) { RoutedEvent = Keyboard.KeyDownEvent });

			WpfTestHost.Flush();
		}
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnExtensionReachesTheOpenProjects_ThroughTheCompositionOfTheProgram() => WpfTestHost.Run(() =>
	{
		const string Code = """
			public sealed class Entry(TombIDE.Extensions.IOpenProjects projects, TombIDE.Extensions.IProjectGame game, IExtensionMessages messages) : IExtension
			{
				public void Register(IExtensionRegistration registration)
					=> registration.Add(new ExtensionCommand("Run", "Run", async context =>
					{
						var outcome = await projects.OpenAsync(System.IO.Path.GetFullPath("readme.txt")).ConfigureAwait(false);

						messages.Show(projects.GetAll().Count + " " + await game.IsRunningAsync(default) + " " + outcome.Kind + ": " + outcome.Reason);
					}));
			}
			""";

		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombIDE"], "Projects", "TombIDE", Code, typeof(IOpenProjects).Assembly.Location);
		using var ide = new Ide(folder, id);

		_ = ide.Start();

		StatusBarViewModel status = ide.Get<StatusBarViewModel>();

		Assert.AreEqual(1, ide.Get<ExtensionHost>().Running.Count, ide.Get<ExtensionHost>().Failures.FirstOrDefault()?.Reason);
		((MenuItem)ide.FillMenu().Items[0]!).Command.Execute(null);
		WpfTestHost.WaitUntil(() => ide.Messages.Errors.Count > 0 || status.Message.Length > 0, "the answer of the command");
		Assert.AreEqual(string.Empty, string.Join(";", ide.Messages.Errors));
		StringAssert.StartsWith(status.Message, "Projects: 0 False Refused: ");
		StringAssert.Contains(status.Message, ".trproj");
	});

	[TestMethod]
	[Timeout(120000)]
	public void AnExtensionOpensAWindowOfItsOwn_AndLearnsThatThereAreNoPanels() => WpfTestHost.Run(() =>
	{
		const string Code = """
			using TombLib.Extensions.Wpf;
			#pragma warning disable TESUITE005

			public sealed class Entry(IExtensionWindows windows, IExtensionMessages messages, IExtensionPanels? panels = null) : IExtension
			{
				private int _answers;

				public void Register(IExtensionRegistration registration)
					=> registration.Add(new ExtensionCommand("Run", "Run", async _ =>
					{
						ShowOutcome outcome = await windows.ShowAsync(new ExtensionWindow("preview", "Preview", _ => new System.Windows.Controls.TextBlock { Text = "A cave" }) { Size = new System.Windows.Size(300, 200) });

						messages.Show(++_answers + ") " + outcome.Kind + " " + outcome.Refusal + " " + (panels is null));
					}));
			}
			""";

		using var folder = new ExtensionFolder();
		string id = folder.AddFor(["TombIDE"], "Windows", "TombIDE", Code, typeof(ExtensionWindow).Assembly.Location);
		using var ide = new Ide(folder, id);

		_ = ide.Start();
		Assert.AreEqual(1, ide.Get<ExtensionHost>().Running.Count, ide.Get<ExtensionHost>().Failures.FirstOrDefault()?.Reason);
		Assert.AreEqual("Refused Busy True", ide.Ask("Run"), "The program still starts.");

		ide.Get<ExtensionProgram>().AnnounceReady();
		Assert.AreEqual("Done  True", ide.Ask("Run"));

		Window window = Application.Current.Windows.Cast<Window>().Single(static window => window.Title == "Preview");

		window.Close();
		WpfTestHost.WaitUntil(() => ide.Saved.ExtensionWindows?.ContainsKey($"window:{id}/preview") == true, "the place of the window");
	});

	[TestMethod]
	public void CoreAndTheSharedStartSpellTheSwitchesTheSame()
		=> Assert.AreEqual((ExtensionArguments.NoExtensionsSwitch, ExtensionArguments.ExtensionSwitch), (CommandLineOptions.NoExtensionsSwitch, CommandLineOptions.ExtensionSwitch));

	[TestMethod]
	public void TheFoldersAreThoseOfTheSuite_AndANamedConfigurationFolderKeepsItsOwn()
	{
		const string Named = @"D:\Isolated\TombIDE";
		var shared = new AppEnvironment("program", "exe", ConfigFolder.DefaultFolder(), null, "test");
		AppEnvironment own = shared with { ConfigDirectory = Named, ConfigDirectorySwitch = Named };

		Assert.AreEqual(SuiteUserData.ExtensionsFolder, TombIdeExtensionsServiceCollectionExtensions.GetExtensionsFolder(shared));
		Assert.AreEqual(SuiteUserData.ExtensionDataFolder, TombIdeExtensionsServiceCollectionExtensions.GetDataFolder(shared));
		Assert.AreEqual(Path.Combine(Named, "Extensions"), TombIdeExtensionsServiceCollectionExtensions.GetExtensionsFolder(own));
		Assert.AreEqual(Path.Combine(Named, "ExtensionData"), TombIdeExtensionsServiceCollectionExtensions.GetDataFolder(own));
	}

	private static MenuItem Find(IEnumerable<MenuItem> items, string title)
		=> items.Single(item => (string)item.Header == title);
}
