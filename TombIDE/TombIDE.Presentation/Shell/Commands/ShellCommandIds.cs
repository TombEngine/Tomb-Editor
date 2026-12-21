namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The ids of the commands of the shell, <c>area.action</c>: what a key, the Command Center and the user's own key bindings name. An id never changes once it ships, because the file of
/// the user's key bindings refers to it.
/// </summary>
/// <remarks>
/// The command host of the shell also holds the commands of an agent (<c>AgentCommandIds</c> of the Scripting Studio), which take their arguments instead of asking the user, so an id here is
/// never one of theirs: the host refuses a catalog with two commands of one id, and TombIDE would not start.
/// </remarks>
public static class ShellCommandIds
{
	/// <summary>Launches the game of the project in front (F4).</summary>
	public const string LaunchGame = "shell.launchGame";

	/// <summary>Shows the folder of the project in front in the file explorer (Shift+Alt+R).</summary>
	public const string OpenProjectFolder = "shell.openProjectFolder";

	/// <summary>Opens the list of projects of the logo button (Ctrl+Alt+P).</summary>
	public const string SwitchProject = "shell.switchProject";

	/// <summary>Shows the start page; every project stays open.</summary>
	public const string ShowStartPage = "shell.showStartPage";

	/// <summary>Shows the page that creates a new project.</summary>
	public const string NewProject = "shell.newProject";

	/// <summary>Asks for a project file and opens it (Ctrl+O).</summary>
	public const string OpenProjectFile = "shell.openProjectFile";

	/// <summary>Shows the page that imports a game folder as a project.</summary>
	public const string ImportProject = "shell.importProject";

	/// <summary>Opens the Rename Project dialog for the project in front.</summary>
	public const string RenameProject = "shell.renameProject";

	/// <summary>Closes the project in front.</summary>
	public const string CloseProject = "shell.closeProject";

	/// <summary>Closes TombIDE.</summary>
	public const string Exit = "shell.exit";

	/// <summary>Goes back in the navigation history of the project in front (Alt+Left).</summary>
	public const string NavigateBack = "shell.navigateBack";

	/// <summary>Goes forward in the navigation history of the project in front (Alt+Right).</summary>
	public const string NavigateForward = "shell.navigateForward";

	/// <summary>Shows the Level Manager.</summary>
	public const string GoToLevels = "shell.goToLevels";

	/// <summary>Shows the Scripting Studio.</summary>
	public const string GoToScript = "shell.goToScript";

	/// <summary>Shows the Plugin Manager of an engine that has plugins.</summary>
	public const string GoToPlugins = "shell.goToPlugins";


	/// <summary>Opens the script folder of the project in Visual Studio Code.</summary>
	public const string OpenInCodeEditor = "shell.openInCodeEditor";

	/// <summary>Starts FLEP, the editor of the TRNG engine.</summary>
	public const string LaunchFlep = "shell.launchFlep";

	/// <summary>Checks for a newer release of TombIDE.</summary>
	public const string CheckForUpdates = "shell.checkForUpdates";

	/// <summary>Shows the About box.</summary>
	public const string About = "shell.about";

	/// <summary>Shows the list of keyboard shortcuts of the shell.</summary>
	public const string ShowShortcuts = "shell.showShortcuts";

	/// <summary>Opens the Command Center in its first mode: go to a page of the project in front (Ctrl+P).</summary>
	public const string GoToAnything = "shell.goToAnything";

	/// <summary>Opens the Command Center in the mode that lists every command (Ctrl+Shift+P).</summary>
	public const string ShowAllCommands = "shell.showAllCommands";

	/// <summary>Opens the Command Center in the mode that searches the open and recent projects.</summary>
	public const string SearchProjects = "shell.searchProjects";

	/// <summary>Opens the selected level of the Level Manager in the level editor (Enter in the list of levels).</summary>
	public const string LevelOpenInEditor = "levels.openInEditor";

	/// <summary>Builds the selected level of the Level Manager again.</summary>
	public const string LevelRebuild = "levels.rebuild";

	/// <summary>Opens the Update Engine page for the project in front.</summary>
	public const string UpdateEngine = "levels.updateEngine";

	/// <summary>Opens the Update Engine page of the project in front, which offers to apply the update of an up-to-date engine again.</summary>
	public const string ReapplyEngineUpdate = "levels.reapplyEngineUpdate";

	/// <summary>Moves the logs and error dumps of the engine folder into the recycle bin, after a question.</summary>
	public const string LevelDeleteLogs = "levels.deleteLogs";

	/// <summary>Opens the Publish page of the Level Manager.</summary>
	public const string LevelPublish = "levels.publish";

	/// <summary>Builds every level of the Level Manager again.</summary>
	public const string LevelRebuildAll = "levels.rebuildAll";

	/// <summary>Renames the selected level of the Level Manager (F2 in the list of levels).</summary>
	public const string LevelRename = "levels.renameSelected";

	/// <summary>Removes the selected level of the Level Manager from the list (Delete in the list of levels, through <see cref="DeleteSelected"/>).</summary>
	public const string LevelDelete = "levels.deleteSelected";

	/// <summary>
	/// Deletes or removes the item that is selected in the list of the page in front (Delete): the level in the Level Manager, the plugin in the Plugin Manager. The registry gives a chord to one
	/// command, so the key belongs to this command, and each page answers it with its own command, which asks first.
	/// </summary>
	public const string DeleteSelected = "page.deleteSelected";

	/// <summary>Moves the selected level of the Level Manager up the list (Alt+Up).</summary>
	public const string LevelMoveUp = "levels.moveUp";

	/// <summary>Moves the selected level of the Level Manager down the list (Alt+Down).</summary>
	public const string LevelMoveDown = "levels.moveDown";

	/// <summary>Asks for a zip file and installs the plugin in it (Plugin Manager).</summary>
	public const string PluginInstallArchive = "plugins.installArchive";

	/// <summary>Asks for a folder and installs the plugin in it (Plugin Manager).</summary>
	public const string PluginInstallFolder = "plugins.installFolder";

	/// <summary>Deploys the plugins to the engine and reads the plugin list again (Plugin Manager).</summary>
	public const string PluginRefresh = "plugins.refresh";

	/// <summary>Shows the folder of the selected plugin of the Plugin Manager in the file explorer.</summary>
	public const string PluginOpenFolder = "plugins.openFolder";

	/// <summary>Removes the selected plugin of the Plugin Manager from the project, after a question.</summary>
	public const string PluginRemove = "plugins.remove";

	/// <summary>Opens the page where more plugins are found in the browser (Plugin Manager).</summary>
	public const string PluginDownload = "plugins.download";
}
