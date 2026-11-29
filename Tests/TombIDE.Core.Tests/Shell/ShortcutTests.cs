using Nickelony.Toolkit.QuickPick;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The hotkey map and the dialog of the shortcuts (plan step 4.6, [SHELL-HOTKEYS], [SHELL-SHORTCUT-INFRA]): the defaults are consistent, every primary action has a key or a place in the Command Center,
/// and a change of a shortcut is checked, kept and restored.
/// </summary>
[TestClass]
public class ShortcutTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	[TestMethod]
	public void NoTwoCommandsShareADefaultShortcut()
		=> Assert.AreEqual(0, ShellShortcuts.FindConflicts().Count);

	[TestMethod]
	public void EveryDefaultShortcutBelongsToACommandOfTheCatalog()
	{
		foreach (string id in ShellShortcuts.Defaults.Keys)
			Assert.IsNotNull(_parts.Shell.Commands.Find(id), id);
	}

	[TestMethod]
	public void ThePrimaryActionsHaveTheShortcutsOfTheDesign()
	{
		Assert.AreEqual("F4", ShellShortcuts.GetDefaultText(ShellCommandIds.LaunchGame));
		Assert.AreEqual("F3", ShellShortcuts.GetDefaultText(ShellCommandIds.OpenProjectFolder));
		Assert.AreEqual("Ctrl+Alt+P", ShellShortcuts.GetDefaultText(ShellCommandIds.SwitchProject));
		Assert.AreEqual("Ctrl+O", ShellShortcuts.GetDefaultText(ShellCommandIds.OpenProjectFile));
		Assert.AreEqual("Ctrl+P", ShellShortcuts.GetDefaultText(ShellCommandIds.GoToAnything));
		Assert.AreEqual("Alt+Left", ShellShortcuts.GetDefaultText(ShellCommandIds.NavigateBack));
		Assert.AreEqual("Alt+Right", ShellShortcuts.GetDefaultText(ShellCommandIds.NavigateForward));
		CollectionAssert.AreEqual(new[] { "Ctrl+Shift+P", "F1" }, ShellShortcuts.GetDefaults(ShellCommandIds.ShowAllCommands).ToArray());
	}

	[TestMethod]
	public async Task EveryCommandCanBeReachedFromTheCommandCenter()
	{
		// The ">" mode lists every command of the catalog, so one without a key of its own is still reachable from the keyboard through Ctrl+Shift+P.
		var provider = new ShellCommandsQuickPickProvider(_parts.Shell.Commands, _parts.Shortcuts, _parts.Text);
		IReadOnlyList<QuickPickItem> items = await provider.GetItemsAsync(new QuickPickRequest(string.Empty, []));

		Assert.AreEqual(_parts.Shell.Commands.Commands.Count, items.Count);
	}

	[TestMethod]
	public async Task TheShortcutsCommandShowsTheListOfEveryCommand()
	{
		await _parts.Shell.ShowShortcutsCommand.ExecuteAsync(null);

		ShortcutsViewModel list = _parts.Dialogs.ShortcutLists.Single();

		Assert.AreEqual(_parts.Shell.Commands.Commands.Count, list.Rows.Count);
		Assert.AreEqual("F4", list.Rows.Single(static row => row.CommandId == ShellCommandIds.LaunchGame).Shortcut);
	}

	[TestMethod]
	public void EveryCommandHasACategoryThatTheListOfGroupsKnows()
	{
		foreach (ShellCommand command in _parts.Shell.Commands.Commands)
		{
			Assert.IsTrue(ShellCommandCategories.GetOrder(command.Category) >= 0, command.Id + " has the category " + command.Category + ", which is not in the order of the groups.");
			Assert.AreEqual("TombIDE.Shell.Commands.Categories." + command.Category, _parts.Shell.Commands.GetCategory(command));
		}

		Assert.AreEqual(
			ShellCommandCategories.Order.Count,
			_parts.Shell.Commands.Commands.Select(static command => command.Category).Distinct().Count(),
			"Each category of the order has a command; a category with none would be dead data.");
	}

	[TestMethod]
	public async Task TheListGroupsTheCommandsByCategoryAndSortsEachGroupByTitle()
	{
		ShortcutsViewModel list = await ListAsync();

		CollectionAssert.AreEqual(
			new[] { "TombIDE.Shell.Commands.Categories.Project", "TombIDE.Shell.Commands.Categories.Navigation", "TombIDE.Shell.Commands.Categories.Game", "TombIDE.Shell.Commands.Categories.Levels", "TombIDE.Shell.Commands.Categories.Plugins", "TombIDE.Shell.Commands.Categories.Help" },
			list.Groups.Select(static group => group.Title).ToArray());
		Assert.AreEqual(list.Rows.Count, list.Groups.Sum(static group => group.Rows.Count), "Every command is in a group.");

		foreach (ShortcutGroupViewModel group in list.Groups)
		{
			Assert.IsTrue(group.Rows.All(row => row.Category == group.Title));
			CollectionAssert.AreEqual(group.Rows.OrderBy(static row => row.Title, StringComparer.CurrentCultureIgnoreCase).ToArray(), group.Rows.ToArray(), group.Title);
		}
	}

	[TestMethod]
	public async Task TheFilterNarrowsEveryGroupAndDropsTheGroupsThatHaveNothingLeft()
	{
		ShortcutsViewModel list = await ListAsync();

		list.FilterText = "Project";

		Assert.IsTrue(list.Groups.Count > 1, "The word is in titles of several groups.");
		Assert.IsTrue(list.Groups.SelectMany(static group => group.Rows).All(static row => row.Title.Contains("Project", StringComparison.OrdinalIgnoreCase) || row.Category.Contains("Project", StringComparison.OrdinalIgnoreCase)));
		Assert.IsFalse(list.HasNoMatches);

		list.FilterText = "F4";

		Assert.AreEqual(ShellCommandIds.LaunchGame, list.Groups.Single().Rows.Single(static row => row.Shortcut == "F4").CommandId, "The filter looks at the shortcut too.");

		list.FilterText = "no command is called this";

		Assert.IsTrue(list.HasNoMatches);
		Assert.AreEqual(0, list.Groups.Count);

		list.FilterText = string.Empty;

		Assert.AreEqual(ShellCommandCategories.Order.Count, list.Groups.Count);
	}

	[TestMethod]
	public async Task AChangedShortcutIsShownKeptAndRestored()
	{
		ShortcutsViewModel list = await ListAsync();
		ShortcutRowViewModel row = list.Rows.Single(static row => row.CommandId == ShellCommandIds.LaunchGame);

		row.EditText = "F6";
		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)row.ApplyCommand).ExecuteAsync(null);

		Assert.AreEqual("F6", _parts.Shortcuts.Get(ShellCommandIds.LaunchGame));
		Assert.IsTrue(row.IsCustomized);
		Assert.IsFalse(row.HasProblem);

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)row.ResetCommand).ExecuteAsync(null);

		Assert.AreEqual("F4", _parts.Shortcuts.Get(ShellCommandIds.LaunchGame));
		Assert.IsFalse(row.IsCustomized);
	}

	[TestMethod]
	public async Task AShortcutThatAnotherCommandHasIsRefusedAndNamesThatCommand()
	{
		ShortcutsViewModel list = await ListAsync();
		ShortcutRowViewModel row = list.Rows.Single(static row => row.CommandId == ShellCommandIds.LaunchGame);

		row.EditText = "F3";
		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)row.ApplyCommand).ExecuteAsync(null);

		Assert.IsTrue(row.HasProblem);
		StringAssert.Contains(row.Problem, "TombIDE.Shell.Shortcuts.Conflict");
		Assert.AreEqual("F4", _parts.Shortcuts.Get(ShellCommandIds.LaunchGame));
	}

	[TestMethod]
	public async Task ResetAllRestoresEveryDefault()
	{
		ShortcutsViewModel list = await ListAsync();

		_ = await _parts.Shortcuts.ChangeAsync(ShellCommandIds.LaunchGame, "F6");
		_ = await _parts.Shortcuts.ChangeAsync(ShellCommandIds.OpenProjectFolder, "F7");

		await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)list.ResetAllCommand).ExecuteAsync(null);

		Assert.AreEqual("F4", _parts.Shortcuts.Get(ShellCommandIds.LaunchGame));
		Assert.AreEqual("F3", _parts.Shortcuts.Get(ShellCommandIds.OpenProjectFolder));
		Assert.IsTrue(list.Rows.All(static row => !row.IsCustomized));
	}

	private async Task<ShortcutsViewModel> ListAsync()
	{
		await _parts.Shell.ShowShortcutsCommand.ExecuteAsync(null);

		return _parts.Dialogs.ShortcutLists.Single();
	}
}
