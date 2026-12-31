using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Localization;
using TombIDE.Core.Settings;
using TombIDE.Core.Tests.Shell;
using TombIDE.Hosting;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Composition;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.ScriptingStudio.Workbench;
using TombIDE.Tests.Infrastructure;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.Tests.Hosting;

/// <summary>
/// F1 left the Quick Pick: it is "Type first available ID" of the script editor again. A shortcut file holds only the overrides of the user, so a command with no entry follows the
/// new defaults, and an entry that kept the old default F1 of the Quick Pick loses that key once per file. A key that the user chooses afterwards stays.
/// </summary>
[TestClass]
public class KeyBindingMigrationsTests
{
	private const string Palette = "palette.commands";

	private sealed class NoEditor : IEditorFocusProbe
	{
		public bool IsEditorFocused => false;
	}

	private readonly List<string> _folders = [];

	[TestCleanup]
	public void DeleteFolders()
	{
		foreach (string folder in _folders.Where(Directory.Exists))
			Directory.Delete(folder, recursive: true);
	}

	private string NewFolder()
	{
		string folder = Path.Combine(Path.GetTempPath(), "tombide-migration-tests-" + Guid.NewGuid().ToString("N"));

		_ = Directory.CreateDirectory(folder);
		_folders.Add(folder);

		return folder;
	}

	private static KeyBindingOverrideChord Stroke(string key, string modifiers = "")
		=> new() { Strokes = [new KeyBindingOverrideStroke { KeyName = key, Modifiers = modifiers }] };

	private static KeyBindingOverrideEntry Entry(string commandId, params KeyBindingOverrideChord[] bindings)
		=> new() { CommandId = commandId, Bindings = [.. bindings] };

	private static KeyBindingOverrideChord CtrlShiftP => Stroke("P", "Control, Shift");

	// The text of a file as the Toolkit writes it, written by hand so that the test does not depend on the writer.
	private static string FileText(params (string Command, string[] Keys)[] entries)
	{
		string commands = string.Join(",", entries.Select(entry => "{\"id\":\"" + entry.Command + "\",\"bindings\":[" + string.Join(",", entry.Keys.Select(static key => "{\"strokes\":[" + key + "]}")) + "]}"));

		return "{\"version\":" + KeyBindingOverrides.CurrentVersion + ",\"commands\":[" + commands + "]}";
	}

	private const string CtrlShiftPJson = "{\"key\":\"P\",\"modifiers\":\"Control, Shift\"}";
	private const string F1Json = "{\"key\":\"F1\",\"modifiers\":\"\"}";
	private const string CtrlF9Json = "{\"key\":\"F9\",\"modifiers\":\"Control\"}";

	private static KeyBindingOverrides Load(string file)
		=> WpfTestHost.Await(new ShellKeyBindingOverrideStore(file).LoadAsync());

	private static string[] KeysOf(KeyBindingOverrides overrides, string commandId)
		=> [.. overrides.Entries.Single(entry => entry.CommandId == commandId).Bindings.Select(static binding => string.Join(" ", binding.Strokes.Select(static stroke => stroke.KeyName + (stroke.Modifiers.Length == 0 ? string.Empty : "+" + stroke.Modifiers))))];

	[TestMethod]
	public void TheF1OfTheQuickPickEntries_GoesAndEveryOtherKeyStays()
	{
		var overrides = new KeyBindingOverrides
		{
			Entries =
			[
				Entry(ShellCommandIds.ShowAllCommands, CtrlShiftP, Stroke("F1"), Stroke("F9", "Control")),
				Entry(Palette, Stroke("[F1]"), Stroke("K", "Control")),
				Entry("file.save", Stroke("F1"))
			]
		};

		Assert.IsTrue(KeyBindingMigrations.RemoveQuickPickF1(overrides));

		CollectionAssert.AreEqual(new[] { "P+Control, Shift", "F9+Control" }, KeysOf(overrides, ShellCommandIds.ShowAllCommands));
		CollectionAssert.AreEqual(new[] { "K+Control" }, KeysOf(overrides, Palette));
		CollectionAssert.AreEqual(new[] { "F1" }, KeysOf(overrides, "file.save"), "The F1 of another command is the choice of the user.");
	}

	[TestMethod]
	public void AnEntryThatKeptOnlyF1_IsRemoved_SoTheCommandFollowsItsDefaults()
	{
		var overrides = new KeyBindingOverrides { Entries = [Entry(Palette, Stroke("F1")), Entry(ShellCommandIds.ShowAllCommands, Stroke("F1", "0"))] };

		Assert.IsTrue(KeyBindingMigrations.RemoveQuickPickF1(overrides));
		Assert.AreEqual(0, overrides.Entries.Count);
	}

	[TestMethod]
	public void AChordThatStartsWithF1_AndAKeyWithAModifier_AreNotTheOldDefault()
	{
		KeyBindingOverrideChord chord = new() { Strokes = [new KeyBindingOverrideStroke { KeyName = "F1" }, new KeyBindingOverrideStroke { KeyName = "K" }] };
		var overrides = new KeyBindingOverrides { Entries = [Entry(Palette, chord, Stroke("F1", "Shift"))] };

		Assert.IsFalse(KeyBindingMigrations.RemoveQuickPickF1(overrides));
		Assert.AreEqual(2, overrides.Entries.Single().Bindings.Count);
	}

	[TestMethod]
	public void AFileThatHoldsTheOldDefault_LosesTheF1Once_AndTheKeysTheUserChoseAfterwardsStay()
	{
		string folder = NewFolder();
		string file = Path.Combine(folder, "ShellKeyBindings.json");

		File.WriteAllText(file, FileText((ShellCommandIds.ShowAllCommands, [CtrlShiftPJson, F1Json, CtrlF9Json]), (ShellCommandIds.LaunchGame, [F1Json])));

		KeyBindingOverrides first = Load(file);

		CollectionAssert.AreEqual(new[] { "P+Control, Shift", "F9+Control" }, KeysOf(first, ShellCommandIds.ShowAllCommands), "The old default is gone, the key the user added stays.");
		CollectionAssert.AreEqual(new[] { "F1" }, KeysOf(first, ShellCommandIds.LaunchGame), "An F1 that the user gave to another command is an explicit choice.");
		Assert.AreEqual(1, File.ReadAllText(file).Split("\"F1\"").Length - 1, "The file was rewritten: the one F1 left is the one of the launch command.");
		Assert.IsTrue(KeyBindingMigrations.IsApplied(file, KeyBindingMigrations.QuickPickF1), "The file carries the note that the migration ran.");

		// The user now gives F1 to the Quick Pick on purpose: the next start must not take it back.
		var chosen = new KeyBindingOverrides { Entries = [Entry(ShellCommandIds.ShowAllCommands, Stroke("F1"))] };

		Assert.IsTrue(WpfTestHost.Await(new ShellKeyBindingOverrideStore(file).SaveAsync(chosen)));

		CollectionAssert.AreEqual(new[] { "F1" }, KeysOf(Load(file), ShellCommandIds.ShowAllCommands), "An F1 chosen after the migration is kept.");
	}

	[TestMethod]
	public void AFreshInstall_NotesTheMigration_SoAnF1ThatTheUserChoosesLaterIsKept()
	{
		string folder = NewFolder();
		string file = Path.Combine(folder, "ScriptingStudioKeyBindings.json");

		Assert.AreEqual(0, Load(file).Entries.Count);
		Assert.IsTrue(KeyBindingMigrations.IsApplied(file, KeyBindingMigrations.QuickPickF1));

		var chosen = new KeyBindingOverrides { Entries = [Entry(Palette, Stroke("F1"))] };

		Assert.IsTrue(WpfTestHost.Await(new ShellKeyBindingOverrideStore(file).SaveAsync(chosen)));
		CollectionAssert.AreEqual(new[] { "F1" }, KeysOf(Load(file), Palette));
	}

	[TestMethod]
	public void AFileThatCannotBeRead_IsLeftAsItIsAndIsNotNotedAsMigrated()
	{
		string folder = NewFolder();
		string file = Path.Combine(folder, "ShellKeyBindings.json");

		File.WriteAllText(file, "this is not json");

		var store = new ShellKeyBindingOverrideStore(file);

		Assert.AreEqual(0, WpfTestHost.Await(store.LoadAsync()).Entries.Count);
		Assert.IsNotNull(store.RejectionReason);
		Assert.AreEqual("this is not json", File.ReadAllText(file));
		Assert.IsFalse(KeyBindingMigrations.IsApplied(file, KeyBindingMigrations.QuickPickF1), "The migration runs when the file can be read.");
	}

	[TestMethod]
	public void AShellFileWithTheOldDefault_ShowsOnlyCtrlShiftPForTheQuickPick_AndTheStudioFileKeepsAnF1ThatTheUserTookOver()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		// The old defaults saved into entries: both Quick Pick commands hold F1 (the shell one with a key that the user added), and nothing else is bound there.
		File.WriteAllText(Path.Combine(configs, "ShellKeyBindings.json"), FileText((ShellCommandIds.ShowAllCommands, [CtrlShiftPJson, F1Json, CtrlF9Json])));
		File.WriteAllText(Path.Combine(configs, StudioWorkbenchOptions.KeyBindingsFileName), FileText((Palette, [CtrlShiftPJson, F1Json])));

		WpfTestHost.Run(() =>
		{
			StudioRun first = StudioRun.Start(parts, configs);

			try
			{
				ShortcutTableViewModel table = first.Table();

				Assert.AreEqual("Ctrl+Shift+P / Ctrl+F9", Row(table, ShellCommandIds.ShowAllCommands).Shortcut, "The shell Quick Pick lost F1 and kept the key that the user added.");
				Assert.AreEqual("Ctrl+Shift+P", Row(table, Palette).Shortcut);
				Assert.AreEqual("F1", Row(table, IrisScriptCommandIds.TypeFirstAvailableId).Shortcut, "F1 follows its new default.");

				// The user takes F1 for the Quick Pick of the studio on purpose.
				table.SelectedRow = Row(table, Palette);
				table.Record(new KeyChord(new KeyStroke(KeyCode.F1, KeyModifiers.None)));

				Assert.IsTrue(table.Assign(takeOver: true), table.Note);
				Assert.IsNull(WpfTestHost.Await(table.ApplyAsync(CancellationToken.None)));
			}
			finally
			{
				WpfTestHost.Await(first.DisposeAsync().AsTask());
			}

			StudioRun second = StudioRun.Start(parts, configs);

			try
			{
				ShortcutTableViewModel table = second.Table();

				Assert.AreEqual("F1", Row(table, Palette).Shortcut, "A key that the user chose after the migration is kept.");
				Assert.AreEqual(string.Empty, Row(table, IrisScriptCommandIds.TypeFirstAvailableId).Shortcut, "And the command that gave it up has none until the user binds one.");
			}
			finally
			{
				WpfTestHost.Await(second.DisposeAsync().AsTask());
			}
		});
	}

	[TestMethod]
	public void NoDefaultKeyIsClaimedTwiceInOneFile_AndF1HasTheOneOwnerOfTheScriptEditor()
	{
		using ShellParts parts = new();
		string configs = NewFolder();

		WpfTestHost.Run(() =>
		{
			StudioRun run = StudioRun.Start(parts, configs);

			try
			{
				ShortcutTableViewModel table = run.Table();
				var claims = new List<(string Text, ShortcutRow Row)>();

				foreach (ShortcutRow row in table.AllRows)
				{
					foreach (KeyChord chord in row.Source.GetDefaults(row.CommandId))
						claims.Add((string.Join(" ", chord.Strokes.ToArray().Select(row.Source.GetDisplayText)), row));
				}

				foreach (IGrouping<string, (string Text, ShortcutRow Row)> same in claims.GroupBy(static claim => claim.Text, StringComparer.OrdinalIgnoreCase).Where(static group => group.Count() > 1))
				{
					(string Text, ShortcutRow Row)[] list = [.. same];

					for (int first = 0; first < list.Length; first++)
					{
						for (int second = first + 1; second < list.Length; second++)
						{
							if (list[first].Row.Source == list[second].Row.Source)
								Assert.Fail($"{same.Key} is the default of {list[first].Row.CommandId} and of {list[second].Row.CommandId} in one file.");

							// A key of the shell and a key of the studio may meet by design (the studio has it first), but one of the two is always a command of the studio.
							Assert.IsTrue(
								ShortcutPlaces.IsInStudio(list[first].Row.Command.Place) || ShortcutPlaces.IsInStudio(list[second].Row.Command.Place),
								$"{same.Key} is the default of {list[first].Row.CommandId} and of {list[second].Row.CommandId}, and neither is a command of the studio.");
						}
					}
				}

				ShortcutRow[] f1 = [.. claims.Where(static claim => claim.Text == "F1").Select(static claim => claim.Row)];

				CollectionAssert.AreEqual(new[] { IrisScriptCommandIds.TypeFirstAvailableId }, f1.Select(static row => row.CommandId).ToArray(), "F1 has one owner in both files.");
				Assert.AreEqual(ShortcutPlace.ScriptEditor, f1[0].Command.Place, "It works in the script editor.");
			}
			finally
			{
				WpfTestHost.Await(run.DisposeAsync().AsTask());
			}
		});
	}

	private static ShortcutRow Row(ShortcutTableViewModel table, string commandId)
		=> table.AllRows.Single(row => row.CommandId == commandId);

	// One run of TombIDE on a configuration folder: the key bindings of the shell, the containers of the Studio as the shell composes them, and the sources of the shortcut table.
	private sealed class StudioRun : IAsyncDisposable
	{
		private readonly ServiceProvider _shell;

		private StudioRun(ServiceProvider shell, StudioContainers studios, ShellShortcutSources sources)
		{
			_shell = shell;
			Studios = studios;
			Sources = sources;
		}

		public StudioContainers Studios { get; }

		public ShellShortcutSources Sources { get; }

		public static StudioRun Start(ShellParts parts, string configs)
		{
			var services = new ServiceCollection();

			services.AddSingleton<ILocalizationService, LocalizationService>();
			services.AddSingleton(WpfTestHost.Themes);
			services.AddSingleton<IUiDispatcher>(UiDispatcher.FromCurrent());
			_ = services.AddTombIdeStudio(new AppEnvironment(configs, Path.Combine(configs, "TombIDE.exe"), configs, null, "test"));

			ServiceProvider shell = services.BuildServiceProvider();
			var studios = shell.GetRequiredService<StudioContainers>();
			var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
			var host = new CommandHost();

			_ = host.Register(contributor);

			string shellFile = Path.Combine(configs, "ShellKeyBindings.json");
			var shellKeys = new WorkbenchKeyBindingsFactory(host, [contributor], new NoEditor(), shellFile, overridesStore: new ShellKeyBindingOverrideStore(shellFile));
			var sources = new ShellShortcutSources(() => shellKeys, () => parts.Shell.Commands, () => new ExtensionCommands([]), () => studios, shell.GetRequiredService<ILocalizationService>());

			return new StudioRun(shell, studios, sources);
		}

		public ShortcutTableViewModel Table()
		{
			IReadOnlyList<IShortcutSource> sources = WpfTestHost.Await(Sources.GetSourcesAsync(CancellationToken.None));

			return new ShortcutTableViewModel(sources, new LocalizationService(), KeyboardClassicPreset.Keys, NullLogger<ShortcutTableViewModel>.Instance);
		}

		public async ValueTask DisposeAsync()
		{
			await Studios.DisposeAsync();
			await _shell.DisposeAsync();
		}
	}
}
