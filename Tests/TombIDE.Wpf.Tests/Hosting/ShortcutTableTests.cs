using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.KeyBindings;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using TombIDE.Core.Tests.Shell;
using TombIDE.Presentation.Shell.Commands;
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

	// A Studio with a few commands of the real catalog: Next Result on F4 (the key of Launch Game too), Find Next on F3 and a bookmark on a chord of two strokes.
	private static async Task<WorkbenchShortcutSource> StudioAsync(string folder)
	{
		WorkbenchKeyBinding[] declarations =
		[
			WorkbenchKeyBinding.Create("search.nextResult", KeyScope.Global, Key(KeyCode.F4)),
			WorkbenchKeyBinding.Create("edit.findNext", KeyScope.Editor, Key(KeyCode.F3)),
			WorkbenchKeyBinding.Create("edit.find", KeyScope.Editor, Key(KeyCode.F, KeyModifiers.Control)),
			new WorkbenchKeyBinding("edit.toggleBookmark", KeyScope.Editor, [Chord(Key(KeyCode.K, KeyModifiers.Control), Key(KeyCode.K, KeyModifiers.Control))])
		];

		WorkbenchKeyBindings keys = await WorkbenchKeyBindings.CreateAsync(new CommandHost(), declarations, Path.Combine(folder, "ScriptingStudioKeyBindings.json"), new NoEditor());

		ShortcutCommand[] commands =
		[
			new("search.nextResult", "Next Result", "Search", StudioShortcutCommands.CategoryOrder, ShortcutPlace.Studio),
			new("edit.findNext", "Find Next", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor),
			new("edit.find", "Find", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor),
			new("edit.toggleBookmark", "Toggle Bookmark", "Edit", StudioShortcutCommands.CategoryOrder, ShortcutPlace.ScriptEditor)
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

			Assert.AreEqual(parts.Shell.Commands.Commands.Count + 4, table.AllRows.Count);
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
	public void AKeyOfTheShellThatWorksOutsideTheStudio_CanAlsoBeAKeyOfTheEditor_WithNoNote()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			KeyChord openFile = Chord(Key(KeyCode.O, KeyModifiers.Control));

			table.SelectedRow = Row(table, "edit.find");
			table.Record(openFile);

			Assert.AreEqual(string.Empty, table.Note);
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
	public void AKeyThatStartsAChordOfTheOtherFile_IsNotedWhereThePlacesMeet_AndNotElsewhere()
	{
		using ShellParts parts = new();
		string folder = NewFolder();

		WpfTestHost.Run(() =>
		{
			ShortcutTableViewModel table = Table(WpfTestHost.Await(ShellAsync(parts, folder)), WpfTestHost.Await(StudioAsync(folder)));
			KeyChord ctrlK = Chord(Key(KeyCode.K, KeyModifiers.Control));

			table.SelectedRow = Row(table, ShellCommandIds.LaunchGame);
			table.Record(ctrlK);

			StringAssert.Contains(table.Note, "\"Toggle Bookmark\" takes these keys first", "Ctrl+K starts the bookmark chord in the editor, so Launch Game gets it only outside it.");

			table.SelectedRow = Row(table, ShellCommandIds.OpenProjectFolder);
			table.Record(ctrlK);

			Assert.AreEqual(string.Empty, table.Note, "Outside the Studio the chord of the editor never starts.");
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
			Assert.IsTrue(bands.Length >= 2, "Each category opens with a band.");
			Assert.AreEqual(bands.Length, bands.Distinct().Count(), "A category has one band.");
			Assert.AreEqual(table.AllRows[0].Category, bands[0], "The groups follow the order of the model: the groups of the shell first.");
			Assert.IsNotNull(dialog.Title);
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
