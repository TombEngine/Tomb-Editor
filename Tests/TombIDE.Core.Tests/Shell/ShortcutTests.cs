using CommunityToolkit.Mvvm.Input;
using Nickelony.Toolkit.QuickPick;
using TombIDE.Presentation.Shell.CommandCenter;
using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The hotkey map of the shell: the defaults are consistent, every primary action has a key or a place in the Command Center, and the
/// shortcuts command opens the one shortcut table, whose rules TombIDE.Tests checks.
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
		Assert.AreEqual("Shift+Alt+R", ShellShortcuts.GetDefaultText(ShellCommandIds.OpenProjectFolder));
		Assert.AreEqual("Ctrl+Alt+P", ShellShortcuts.GetDefaultText(ShellCommandIds.SwitchProject));
		Assert.AreEqual("Ctrl+O", ShellShortcuts.GetDefaultText(ShellCommandIds.OpenProjectFile));
		Assert.AreEqual("Ctrl+P", ShellShortcuts.GetDefaultText(ShellCommandIds.GoToAnything));
		Assert.AreEqual("Alt+Left", ShellShortcuts.GetDefaultText(ShellCommandIds.NavigateBack));
		Assert.AreEqual("Alt+Right", ShellShortcuts.GetDefaultText(ShellCommandIds.NavigateForward));
		CollectionAssert.AreEqual(new[] { "Ctrl+Shift+P" }, ShellShortcuts.GetDefaults(ShellCommandIds.ShowAllCommands).ToArray(), "F1 is \"Type first available ID\" of the script editor, so the Quick Pick keeps Ctrl+Shift+P only.");
		Assert.IsFalse(ShellShortcuts.Defaults.Values.Any(static texts => texts.Contains("F1")), "No command of the shell has F1.");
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
	public async Task TheShortcutsCommandOpensTheOneShortcutTable()
	{
		await _parts.Shell.ShowShortcutsCommand.ExecuteAsync(null);

		Assert.AreSame(_parts.Shell, _parts.Shortcuts.Opened.Single(), "Help > Keyboard Shortcuts opens the shared table, owned by the shell.");
	}

	[TestMethod]
	public async Task TheExtensionsCommandOfTheHelpMenuOpensTheirDialog()
	{
		await ((IAsyncRelayCommand)_parts.TitleBar.ShowExtensionsCommand).ExecuteAsync(null);

		Assert.AreSame(_parts.Shell, _parts.Extensions.Opened.Single());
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
}
