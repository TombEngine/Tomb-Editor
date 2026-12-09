using TombIDE.Presentation.Shell.Commands;

namespace TombIDE.Core.Tests.Shell;

/// <summary>
/// The icons of the commands of the shell (owner feedback F99): a command that the title bar and the Help menu show has the icon there that the Command Center shows for it, and Back and
/// Forward are two different pictures.
/// </summary>
[TestClass]
public class ShellCommandIconTests
{
	private ShellParts _parts = null!;

	[TestInitialize]
	public void Create()
		=> _parts = new ShellParts();

	[TestCleanup]
	public void Delete()
		=> _parts.Dispose();

	private string? IconOf(string commandId)
		=> _parts.Shell.Commands.Find(commandId)?.IconKey;

	[TestMethod]
	public void ForwardIsNotTheIconOfBack()
	{
		Assert.AreEqual("Actions/back", IconOf(ShellCommandIds.NavigateBack));
		Assert.AreEqual("Actions/forward", IconOf(ShellCommandIds.NavigateForward), "The Forward of the Command Center used to show the Back arrow.");
	}

	// The Help menu of the title bar draws these two in XAML (TitleBarView.xaml): Check for Updates is a refresh, About is the info glyph that the About command of the studio shows too.
	[TestMethod]
	public void TheHelpCommands_ShowTheIconsOfTheHelpMenu()
	{
		Assert.AreEqual("Actions/refresh", IconOf(ShellCommandIds.CheckForUpdates));
		Assert.AreEqual("General/AboutIcon", IconOf(ShellCommandIds.About));
		Assert.AreEqual("General/keyboard", IconOf(ShellCommandIds.ShowShortcuts));
	}

	// One verb, one picture, in the list of levels, the list of plugins and the game page: opening a folder is the folder, removing is the trash, renaming is the pencil.
	[TestMethod]
	public void OneVerbHasOneIcon_InTheCatalogOfTheShell()
	{
		foreach (string[] group in new[]
		{
			new[] { ShellCommandIds.OpenProjectFolder, ShellCommandIds.OpenProjectFile, ShellCommandIds.PluginOpenFolder, ShellCommandIds.PluginInstallFolder },
			new[] { ShellCommandIds.LevelDelete, ShellCommandIds.PluginRemove, ShellCommandIds.DeleteSelected, ShellCommandIds.LevelDeleteLogs },
			new[] { ShellCommandIds.RenameProject, ShellCommandIds.LevelRename }
		})
		{
			string?[] icons = [.. group.Select(IconOf).Distinct()];

			Assert.AreEqual(1, icons.Length, $"{string.Join(", ", group)} show {string.Join(" and ", icons)}.");
		}
	}
}
