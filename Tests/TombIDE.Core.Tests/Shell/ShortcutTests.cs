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
		StringAssert.Contains(row.Problem, "Shell.Shortcuts.Conflict");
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
