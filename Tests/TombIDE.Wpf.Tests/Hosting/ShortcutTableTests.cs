using DarkUI.WPF;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell.Commands;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.Wpf.Hosting;
using TombIDE.Wpf.Tests.Infrastructure;
using TombIDE.Wpf.Views;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services;

namespace TombIDE.Wpf.Tests.Hosting;

/// <summary>
/// The one shortcut table over the shell and the Scripting Studio (F47): a key conflicts with a command of the same file, a key of the other file is no conflict where the two places do not meet,
/// and where they meet in the Studio (a command that works everywhere) the key is shared by turns, with a note that says which command has it first.
/// </summary>
[TestClass]
public class ShortcutTableTests
{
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
		string folder = Path.Combine(Path.GetTempPath(), "tombide-shortcut-table-tests-" + Guid.NewGuid().ToString("N"));

		_folders.Add(folder);

		return folder;
	}

	private static KeyChord Chord(params KeyStroke[] strokes)
		=> new(strokes);

	private static KeyStroke Key(KeyCode code, KeyModifiers modifiers = KeyModifiers.None)
		=> new(code, modifiers);

	// A Studio with a few commands of the real catalog: Next Result on F4 (the key of Launch Game too), Find Next on F3 and two bookmark commands on chords that start with Ctrl+K.
	private static async Task<WorkbenchShortcutSource> StudioAsync(string folder)
	{
		WorkbenchKeyBinding[] declarations =
		[
			WorkbenchKeyBinding.Create("search.nextResult", KeyScope.Global, Key(KeyCode.F4)),
			WorkbenchKeyBinding.Create("edit.findNext", KeyScope.Editor, Key(KeyCode.F3)),
			WorkbenchKeyBinding.Create("edit.find", KeyScope.Editor, Key(KeyCode.F, KeyModifiers.Control)),
			new WorkbenchKeyBinding("edit.toggleBookmark", KeyScope.Editor, [Chord(Key(KeyCode.K, KeyModifiers.Control), Key(KeyCode.K, KeyModifiers.Control))]),
			new WorkbenchKeyBinding("edit.clearBookmarks", KeyScope.Editor, [Chord(Key(KeyCode.K, KeyModifiers.Control), Key(KeyCode.L, KeyModifiers.Control))])
		];

		WorkbenchKeyBindings keys = await WorkbenchKeyBindings.CreateAsync(new CommandHost(), declarations, Path.Combine(folder, "ScriptingStudioKeyBindings.json"), new NoEditor());

		ShortcutCommand[] commands =
		[
			new("search.nextResult", "Next Result", "Search", StudioShortcutCommands.CategoryOrder, ShortcutPlace.Studio),
			new("edit.findNext", "Find Next", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor),
			new("edit.find", "Find", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor),
			new("edit.toggleBookmark", "Toggle Bookmark", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor),
			new("edit.clearBookmarks", "Clear Bookmarks", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor)
		];

		return new WorkbenchShortcutSource(keys, commands);
	}

	private static async Task<WorkbenchShortcutSource> ShellAsync(ShellParts parts, string folder)
	{
		var contributor = new ShellCommandContributor(parts.Shell, parts.Text);
		var host = new CommandHost();

		_ = host.Register(contributor);

		WorkbenchKeyBindings keys = await WorkbenchKeyBindings.CreateAsync(host, contributor.CreateKeyBindings(PrimaryModifierProfile.ForCurrentPlatform), Path.Combine(folder, "ShellKeyBindings.json"), new NoEditor());

		return ShellShortcutSource.Create(keys, parts.Shell.Commands);
	}

	private static ShortcutTableViewModel Table(params IShortcutSource[] sources)
		=> new(sources, new LocalizationService(), new Dictionary<string, IReadOnlyList<KeyChord>>(), NullLogger<ShortcutTableViewModel>.Instance);

	private static ShortcutRow Row(ShortcutTableViewModel table, string commandId)
		=> table.AllRows.Single(row => row.CommandId == commandId);

	[TestMethod]
	public void TheShellCommandsThatTheStudioLetsThroughWorkEverywhere_TheOthersOutsideTheStudio()
	{
		Assert.AreEqual(ShortcutPlace.Everywhere, ShellShortcutSource.PlaceOf(ShellCommandIds.LaunchGame));
		Assert.AreEqual(ShortcutPlace.Everywhere, ShellShortcutSource.PlaceOf(ShellCommandIds.SwitchProject));
		Assert.AreEqual(ShortcutPlace.Everywhere, ShellShortcutSource.PlaceOf(ShellCommandIds.NavigateBack));
		Assert.AreEqual(ShortcutPlace.Shell, ShellShortcutSource.PlaceOf(ShellCommandIds.OpenProjectFolder));
		Assert.AreEqual(ShortcutPlace.Shell, ShellShortcutSource.PlaceOf(ShellCommandIds.GoToAnything));
	}

	[TestMethod]
	public void TheRowsOfBothSourcesAreInOneTable_TheGroupsOfTheShellFirst()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			WorkbenchShortcutSource shell = WpfTestHost.Await(ShellAsync(parts, folder));
			ShortcutTableViewModel table = Table(shell, WpfTestHost.Await(StudioAsync(folder)));

			Assert.AreEqual(parts.Shell.Commands.Commands.Count + 5, table.AllRows.Count);
			Assert.AreSame(shell, table.AllRows[0].Source, "The groups of the shell come first.");
			Assert.AreEqual("F4", Row(table, ShellCommandIds.LaunchGame).Shortcut);
			Assert.AreEqual("F4", Row(table, "search.nextResult").Shortcut, "Both defaults keep F4.");
			Assert.AreEqual("Everywhere", Row(table, ShellCommandIds.LaunchGame).Where);
			Assert.AreEqual("Outside the Studio", Row(table, ShellCommandIds.OpenProjectFolder).Where);
			Assert.AreEqual("Scripting Studio", Row(table, "search.nextResult").Where);
			Assert.AreEqual("Script editor", Row(table, "edit.find").Where);
		});
	}

	[TestMethod]
	public void AKeyOfTheShellThatWorksOutsideTheStudio_CanAlsoBeAKeyOfTheEditor_WithNoNoteOfSharing()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			KeyChord openFile = Chord(Key(KeyCode.O, KeyModifiers.Control));

			table.SelectedRow = Row(table, "edit.find");
			table.Record(openFile);

			Assert.AreEqual("Assign replaces Ctrl+F; Add keeps it.", table.Note, "No note of a shared key: only the keys that Assign replaces.");
			Assert.IsTrue(table.Assign(takeOver: false));
			Assert.AreEqual("Ctrl+O", Row(table, "edit.find").Shortcut);
			Assert.AreEqual("Ctrl+O", Row(table, ShellCommandIds.OpenProjectFile).Shortcut, "The shell keeps its key.");
		});
	}

	[TestMethod]
	public void AKeyOfACommandThatWorksEverywhere_IsSharedWithTheEditor_WithANoteThatTheStudioHasItFirst_AndTakeOverRemovesIt()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			ShortcutRow back = Row(table, ShellCommandIds.NavigateBack);
			KeyChord altLeft = Chord(Key(KeyCode.Left, KeyModifiers.Alt));

			table.SelectedRow = Row(table, "edit.find");
			table.Record(altLeft);

			StringAssert.Contains(table.Note, "\"Find\" takes these keys first");
			StringAssert.Contains(table.Note, back.Title);
			Assert.IsTrue(table.Assign(takeOver: false), "The keys are shared by turns, not refused.");
			StringAssert.Contains(back.Shortcut, "Alt+Left");

			table.Cancel();
			table.SelectedRow = Row(table, "edit.find");
			table.Record(altLeft);

			Assert.IsTrue(table.Assign(takeOver: true));
			Assert.IsFalse(back.Shortcut.Contains("Alt+Left", StringComparison.Ordinal), "Take over removes the key from the command of the shell.");
		});
	}

	[TestMethod]
	public void AKeyOfACommandOfTheSameFile_IsRefusedAndNamed()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));

			table.SelectedRow = Row(table, "edit.find");
			table.Record(Chord(Key(KeyCode.F3)));

			Assert.IsFalse(table.Assign(takeOver: false));
			StringAssert.Contains(table.Note, "Find Next");
			Assert.IsFalse(table.HasChanges);
		});
	}

	[TestMethod]
	public void AKeyThatStartsAChordOfTheOtherFile_IsRefusedWhereThePlacesMeet_AndTakeOverStripsEveryChordItStarts()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			KeyChord ctrlK = Chord(Key(KeyCode.K, KeyModifiers.Control));

			// The editor holds a started Ctrl+K for its chords, so Launch Game would never get it in the Studio: no sharing by turns for a prefix.
			table.SelectedRow = Row(table, ShellCommandIds.LaunchGame);
			table.Record(ctrlK);

			StringAssert.Contains(table.Note, "start the same way");
			Assert.IsFalse(table.Assign(takeOver: false));
			Assert.IsFalse(table.HasChanges);

			Assert.IsTrue(table.Assign(takeOver: true));
			Assert.AreEqual("Ctrl+K", Row(table, ShellCommandIds.LaunchGame).Shortcut);
			Assert.AreEqual(string.Empty, Row(table, "edit.toggleBookmark").Shortcut, "Take over strips every chord of the other file that the key starts.");
			Assert.AreEqual(string.Empty, Row(table, "edit.clearBookmarks").Shortcut);

			table.SelectedRow = Row(table, ShellCommandIds.OpenProjectFolder);
			table.Record(ctrlK);

			Assert.IsFalse(table.Note.Contains("start the same way", StringComparison.Ordinal), "Outside the Studio the chords of the editor never start.");
		});
	}

	[TestMethod]
	public void TheCheckWithinOneFileReadsTheStagedKeys_InBothDirections()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			KeyStroke ctrlJ = Key(KeyCode.J, KeyModifiers.Control);

			// Staging A, then B: the staged keys of A refuse B, which the saved file does not know yet.
			table.SelectedRow = Row(table, "edit.find");
			table.Record(Chord(ctrlJ));
			Assert.IsTrue(table.Assign(takeOver: false));

			table.SelectedRow = Row(table, "edit.findNext");
			table.Record(Chord(ctrlJ));
			Assert.IsFalse(table.Assign(takeOver: false));
			StringAssert.Contains(table.Note, "\"Find\"");

			table.Record(Chord(ctrlJ, Key(KeyCode.L, KeyModifiers.Control)));
			Assert.IsFalse(table.Assign(takeOver: false), "A chord that the staged keys of Find start is refused too.");
			StringAssert.Contains(table.Note, "\"Find\"");

			// Removing A, then assigning B: the saved chords of A no longer count, so the library's conflict with them is gone.
			table.Cancel();
			table.SelectedRow = Row(table, "edit.toggleBookmark");
			table.Remove();
			table.SelectedRow = Row(table, "edit.clearBookmarks");
			table.Remove();

			table.SelectedRow = Row(table, "edit.find");
			table.Record(Chord(Key(KeyCode.K, KeyModifiers.Control)));

			Assert.IsTrue(table.Assign(takeOver: false), table.Note);
			Assert.AreEqual("Ctrl+K", Row(table, "edit.find").Shortcut);
			Assert.IsNull(WpfTestHost.Await(table.ApplyAsync(CancellationToken.None)));
		});
	}

	[TestMethod]
	public void AddKeepsTheKeysOfTheCommand_AndTheNoteOfAssignNamesTheKeysItReplaces()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			ShortcutRow commands = Row(table, ShellCommandIds.ShowAllCommands);
			string before = commands.Shortcut;

			StringAssert.Contains(before, "F1");

			table.SelectedRow = commands;
			table.Record(Chord(Key(KeyCode.F9, KeyModifiers.Control)));

			StringAssert.Contains(table.Note, "replaces " + before);
			Assert.IsTrue(table.Add(), table.Note);
			Assert.AreEqual(before + " / Ctrl+F9", commands.Shortcut, "Add keeps F1 and the other keys.");
			Assert.IsTrue(commands.IsChanged);
			Assert.IsNotNull(commands.ChangeNote);

			table.Record(Chord(Key(KeyCode.F9, KeyModifiers.Control)));
			Assert.IsTrue(table.Assign(takeOver: false));
			Assert.AreEqual("Ctrl+F9", commands.Shortcut, "Assign replaces every key.");
		});
	}

	[TestMethod]
	public void ApplyChecksEveryStagedKeyFirst_SoARefusalWritesNothing()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));

			table.SelectedRow = Row(table, ShellCommandIds.LaunchGame);
			table.Record(Chord(Key(KeyCode.F6, KeyModifiers.Control)));
			Assert.IsTrue(table.Assign(takeOver: false));

			// Find takes F3 from Find Next, and a reset gives Find Next its default F3 back: two staged commands of one file with one key.
			table.SelectedRow = Row(table, "edit.find");
			table.Record(Chord(Key(KeyCode.F3)));
			Assert.IsTrue(table.Assign(takeOver: true));
			table.SelectedRow = Row(table, "edit.findNext");
			table.Reset();

			string? refused = WpfTestHost.Await(table.ApplyAsync(CancellationToken.None));

			Assert.IsNotNull(refused);
			StringAssert.Contains(refused, "Nothing was saved");
			Assert.IsTrue(table.HasChanges, "The staged keys stay, so the user can fix them.");
			Assert.IsFalse(File.Exists(Path.Combine(folder, "ShellKeyBindings.json")), "The key of the shell, which was fine, was not written either.");
			Assert.IsFalse(File.Exists(Path.Combine(folder, "ScriptingStudioKeyBindings.json")));
		});
	}

	[TestMethod]
	public void ApplyWritesEachChangeToTheFileOfItsSource()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			WorkbenchShortcutSource shell = WpfTestHost.Await(ShellAsync(parts, folder));
			WorkbenchShortcutSource studio = WpfTestHost.Await(StudioAsync(folder));
			ShortcutTableViewModel table = Table(shell, studio);

			table.SelectedRow = Row(table, ShellCommandIds.LaunchGame);
			table.Record(Chord(Key(KeyCode.F6, KeyModifiers.Control)));
			Assert.IsTrue(table.Assign(takeOver: false));

			table.SelectedRow = Row(table, "edit.find");
			table.Record(Chord(Key(KeyCode.F7, KeyModifiers.Control)));
			Assert.IsTrue(table.Assign(takeOver: false));

			Assert.IsNull(WpfTestHost.Await(table.ApplyAsync(CancellationToken.None)));
			Assert.IsFalse(table.HasChanges);

			StringAssert.Contains(File.ReadAllText(Path.Combine(folder, "ShellKeyBindings.json")), ShellCommandIds.LaunchGame);
			Assert.IsFalse(File.ReadAllText(Path.Combine(folder, "ShellKeyBindings.json")).Contains("edit.find", StringComparison.Ordinal));
			StringAssert.Contains(File.ReadAllText(Path.Combine(folder, "ScriptingStudioKeyBindings.json")), "edit.find");
			Assert.IsFalse(File.ReadAllText(Path.Combine(folder, "ScriptingStudioKeyBindings.json")).Contains(ShellCommandIds.LaunchGame, StringComparison.Ordinal));
		});
	}

	[TestMethod]
	public void TheDialogOfTheHelpMenuShowsTheTableWithABandForEachGroupAndStripedRows()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			var dialog = new ShortcutsDialogViewModel(table, parts.Text);
			var view = new ShortcutsDialogView { DataContext = dialog };

			_ = WpfTestHost.Render(view, 760, 560, "shortcut-table-dialog");

			DataGrid grid = FindAll<DataGrid>(view).Single();
			string[] bands = [.. FindAll<GroupItem>(view).Select(static item => ((CollectionViewGroup)item.DataContext).Name.ToString() ?? string.Empty)];

			Assert.AreEqual(2, grid.AlternationCount, "The rows are striped.");
			Assert.AreEqual(3, grid.Columns.Count, "Command, Shortcut and Where; a changed shortcut is drawn in semibold instead of a column of its own.");
			Assert.IsTrue(grid.Columns[0].ActualWidth > 290, "The column of the command takes the width that the others leave: " + grid.Columns[0].ActualWidth);
			Assert.IsTrue(grid.Columns.Sum(static column => column.ActualWidth) > grid.ActualWidth - 40, "The columns fill the grid.");
			Assert.IsTrue(bands.Length >= 2, "Each category opens with a band.");
			Assert.AreEqual(bands.Length, bands.Distinct().Count(), "A category has one band.");
			Assert.AreEqual(table.AllRows[0].Category, bands[0], "The groups follow the order of the model: the groups of the shell first.");
			Assert.IsNotNull(dialog.Title);
		});
	}

	[TestMethod]
	public void TheShellCommandThatOpensTheTable_ShowsAKeyboard()
	{
		using ShellParts parts = new();

		Assert.AreEqual("General/keyboard", parts.Shell.Commands.Commands.Single(static command => command.Id == ShellCommandIds.ShowShortcuts).IconKey);
	}

	[TestMethod]
	public void TheButtonsOfTheTableHaveIcons_AndTheDialogOfTheHelpMenuHasNoScopeNote()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			WorkbenchShortcutSource shell = WpfTestHost.Await(ShellAsync(parts, folder));
			WorkbenchShortcutSource studio = WpfTestHost.Await(StudioAsync(folder));
			ShortcutTableViewModel table = Table(shell, studio);
			var view = new ShortcutsDialogView { DataContext = new ShortcutsDialogViewModel(table, parts.Text) };

			_ = WpfTestHost.Render(view, 760, 560, "shortcut-table-dialog-icons");

			string[] icons = [.. FindAll<SvgIconImage>(view).Where(static icon => icon.Source is not null).Select(static icon => icon.Icon ?? string.Empty)];

			CollectionAssert.AreEqual(
				new[] { "Misc/tick", "General/plus_math", "General/swap", "General/close", "General/undo", "Misc/general-reset", "General/history" },
				icons,
				"Assign, Add, Take over, Remove, Reset, Reset all and Classic TombIDE keys, in that order.");

			// Each button has the name of its label for a screen reader, though its content is an icon and a text.
			Button[] buttons = [.. FindAll<Button>(view).Where(static button => FindAll<SvgIconImage>(button).Any())];

			Assert.AreEqual(7, buttons.Length);

			foreach (Button button in buttons)
			{
				string name = AutomationProperties.GetName(button);

				Assert.IsFalse(string.IsNullOrWhiteSpace(name), "A button has an automation name.");
				Assert.AreEqual(FindAll<TextBlock>(button).Single().Text, name, "and it is the label of the button.");
			}

			// The Help dialog has no scope to explain, so the note of the Options page is not shown (F53).
			string note = new LocalizationService()["~TombIDE.Settings.Keys.PerUser"];

			Assert.IsFalse(string.IsNullOrWhiteSpace(note));
			Assert.IsFalse(table.HasScopeNote);
			Assert.IsFalse(FindAll<TextBlock>(view).Any(text => text.Visibility == Visibility.Visible && text.Text == note), "The dialog shows no note.");

			// A host that has a scope to explain gives the table its line, which the same check finds.
			var withNote = new ShortcutTableViewModel([shell, studio], new LocalizationService(), new Dictionary<string, IReadOnlyList<KeyChord>>(), NullLogger<ShortcutTableViewModel>.Instance) { ScopeNoteKey = "~TombIDE.Settings.Keys.PerUser" };
			var noted = new ShortcutTableView { DataContext = withNote };

			_ = WpfTestHost.Render(noted, 760, 560, "shortcut-table-with-note");

			Assert.IsTrue(FindAll<TextBlock>(noted).Any(text => text.Visibility == Visibility.Visible && text.Text == note));
		});
	}

	[TestMethod]
	public void WhenTheButtonsWrap_TheRowsAreOneMediumGapApart_AndSoAreTheNeighborsOfARow()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			WorkbenchShortcutSource shell = WpfTestHost.Await(ShellAsync(parts, folder));
			WorkbenchShortcutSource studio = WpfTestHost.Await(StudioAsync(folder));
			ShortcutTableViewModel table = Table(shell, studio);
			Theme before = ThemeManager.Current.BaseTheme;

			try
			{
				foreach ((Theme theme, string name) in new[] { (Theme.Dark, "shortcut-table-wrapped-dark"), (Theme.Light, "shortcut-table-wrapped-light") })
				{
					ThemeManager.Apply(theme);

					var gap = (double)Application.Current.FindResource("Metric_MediumThicknessWidth");
					var view = new ShortcutTableView { DataContext = table };

					// Narrow enough that the seven buttons (about 650 px with their gaps) do not fit one line.
					_ = WpfTestHost.Render(view, 560, 560, name);

					Button[] buttons = [.. FindAll<Button>(view).Where(static button => FindAll<SvgIconImage>(button).Any())];

					Assert.AreEqual(7, buttons.Length);

					Rect[] bounds =
					[
						.. buttons.Select(button => new Rect(button.TranslatePoint(new Point(0, 0), view), new Size(button.ActualWidth, button.ActualHeight)))
					];
					Rect[][] rows =
					[
						.. bounds
							.GroupBy(static rect => Math.Round(rect.Top))
							.OrderBy(static group => group.Key)
							.Select(static group => group.OrderBy(static rect => rect.Left).ToArray())
					];

					Assert.IsTrue(rows.Length >= 2, $"{theme}: the buttons wrap into more than one line.");

					for (int row = 1; row < rows.Length; row++)
					{
						double above = rows[row - 1].Max(static rect => rect.Bottom);
						double top = rows[row].Min(static rect => rect.Top);

						Assert.AreEqual(gap, top - above, 0.5, $"{theme}: line {row + 1} is one medium gap under line {row}.");
					}

					foreach (Rect[] line in rows)
					{
						for (int i = 1; i < line.Length; i++)
							Assert.AreEqual(gap, line[i].Left - line[i - 1].Right, 0.5, $"{theme}: neighbors of a line are one medium gap apart.");
					}
				}
			}
			finally
			{
				ThemeManager.Apply(before);
			}
		});
	}

	private static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T inner in FindAll<T>(child))
				yield return inner;
		}
	}
}
