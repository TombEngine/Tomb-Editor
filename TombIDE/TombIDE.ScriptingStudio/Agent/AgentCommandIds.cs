using TombLib.Workbench.AgentBridge;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The ids of the commands that an agent can reach. The editor commands keep the ids of <c>Nickelony.CodeKit.Editor.Commands</c>, so an agent that knows them
/// from another editor finds the same names; the build and the search are the studio's own.
/// </summary>
/// <remarks>
/// <para>
/// Two bridges serve them. The bridge of the studio serves the commands of the scripts of a project; the bridge of the shell of TombIDE serves the commands of the projects (the projects,
/// levels, plugins, the build of the levels and the game), which work with no project open as well. Each bridge has a switch, a mode and a list of commands of its own in the agent
/// settings of the suite (<see cref="SuiteAgentSettingsStore"/>); the list of the studio is <see cref="StudioAgentDefinition"/>. The ids of both are kept here together, so no two
/// commands of TombIDE share one. The commands of the projects are in the command host of the shell, beside the commands of its menus and keys (<c>ShellCommandIds</c> and
/// <c>GameCommandIds</c>), whose ids differ from these: the host refuses two commands of one id.
/// </para>
/// <para>
/// The commands that control the bridge itself start with <c>agent.</c> (<see cref="AgentAllowRule.ReservedPrefix"/>) and no rule can allow them.
/// </para>
/// </remarks>
public static class AgentCommandIds
{
	/// <summary>Reads the active document and what is open.</summary>
	public const string GetContext = "editor.getContext";

	/// <summary>Opens a file.</summary>
	public const string OpenDocument = "editor.openDocument";

	/// <summary>Moves the caret.</summary>
	public const string GoTo = "editor.goTo";

	/// <summary>Selects a range of the active document.</summary>
	public const string Select = "editor.select";

	/// <summary>Scrolls a line of the active document into view.</summary>
	public const string RevealLine = "editor.revealLine";

	/// <summary>Reads the problems of one document.</summary>
	public const string GetDiagnostics = "editor.getDiagnostics";

	/// <summary>Reads the problems of the project.</summary>
	public const string GetWorkspaceDiagnostics = "editor.getWorkspaceDiagnostics";

	/// <summary>Proposes a change for the user to review.</summary>
	public const string ProposeChange = "editor.proposeChange";

	/// <summary>Builds the script.</summary>
	public const string Build = "build.start";

	/// <summary>Searches the files of the script folder.</summary>
	public const string FindInFiles = "search.query";

	/// <summary>Applies replacements to documents at once, without a review, as one undo step.</summary>
	public const string ApplyChange = "editor.applyChange";

	/// <summary>Lists the files of the script folder.</summary>
	public const string ListFiles = "files.list";

	/// <summary>Reads a page of the lines of a file, the unsaved text of an open document included, without opening a tab.</summary>
	public const string ReadFile = "files.read";

	/// <summary>Replaces the whole text of a file as one undo step.</summary>
	public const string WriteFile = "files.write";

	/// <summary>Creates a file of the script folder as one undo step.</summary>
	public const string CreateFile = "files.create";

	/// <summary>Renames or moves a file of the script folder as one undo step.</summary>
	public const string RenameFile = "files.rename";

	/// <summary>Moves a file of the script folder into the recycle bin.</summary>
	public const string DeleteFile = "files.delete";

	/// <summary>Waits for the checks of the script to catch up and reads their problems.</summary>
	public const string CheckScript = "script.check";

	/// <summary>Lists the modules of the API reference of the scripts.</summary>
	public const string ListApi = "api.list";

	/// <summary>Reads a page of a module of the API reference.</summary>
	public const string ReadApi = "api.read";

	/// <summary>Searches the API reference.</summary>
	public const string SearchApi = "api.search";

	/// <summary>Copies the setup text of every tool of the suite for an agent to the clipboard (a command of the user, never of an agent).</summary>
	public const string CopySetup = "agent.copySetup";

	/// <summary>Turns the agent bridge of TombIDE on or off in the agent settings of the suite (a command of the user, never of an agent).</summary>
	public const string Toggle = "agent.toggle";

	/// <summary>Lists the open projects and the projects of the start page.</summary>
	public const string ListProjects = "projects.list";

	/// <summary>Lists the engines that a new project can be created with.</summary>
	public const string ListProjectTemplates = "projects.listTemplates";

	/// <summary>Creates a project from the package of an engine and opens it.</summary>
	public const string CreateProject = "projects.create";

	/// <summary>Opens a project file.</summary>
	public const string OpenProject = "projects.open";

	/// <summary>Closes an open project.</summary>
	public const string CloseProject = "projects.close";

	/// <summary>Reads the settings of an open project.</summary>
	public const string GetProject = "project.get";

	/// <summary>Reads the guide on what the engine of an open project can do.</summary>
	public const string GetEngineGuide = "project.getEngineGuide";

	/// <summary>Renames an open project.</summary>
	public const string RenameProject = "project.rename";

	/// <summary>Reads what an import of a game folder as a project would use and do.</summary>
	public const string GetImportPlan = "projects.getImportPlan";

	/// <summary>Imports a game folder as a project and opens it.</summary>
	public const string ImportProject = "projects.import";

	/// <summary>Changes the script, levels or plugins folder of an open project.</summary>
	public const string SetProjectFolder = "project.setFolder";

	/// <summary>Reads where the engine of a project stands against the latest package.</summary>
	public const string GetEngineStatus = "project.getEngineStatus";

	/// <summary>Updates the engine of a project, or applies the same version again.</summary>
	public const string UpdateProjectEngine = "project.updateEngine";

	/// <summary>Reads what the release archive of a project would contain.</summary>
	public const string GetPublishPlan = "project.getPublishPlan";

	/// <summary>Writes the release archive of a project.</summary>
	public const string PublishProject = "project.publish";

	/// <summary>Lists the levels of an open project.</summary>
	public const string ListLevels = "levels.list";

	/// <summary>Creates a level from the template of the engine.</summary>
	public const string CreateLevel = "levels.create";

	/// <summary>Imports a level from a <c>.prj2</c> file.</summary>
	public const string ImportLevel = "levels.import";

	/// <summary>Reads whether the scripts have the entry and the string of a level.</summary>
	public const string GetLevelScript = "levels.getScript";

	/// <summary>Adds the script entry and the string of a level.</summary>
	public const string AddLevelScript = "levels.addScript";

	/// <summary>Removes the script entry and the string of a level.</summary>
	public const string RemoveLevelScript = "levels.removeScript";

	/// <summary>Opens a level in Tomb Editor and finds the agent bridge of that window.</summary>
	public const string OpenLevelInTombEditor = "levels.openInTombEditor";

	/// <summary>Removes a level from the list of a project and sends its folder to the recycle bin.</summary>
	public const string DeleteLevel = "levels.delete";

	/// <summary>Renames a level, with its folder and its script entries.</summary>
	public const string RenameLevel = "levels.rename";

	/// <summary>Moves a level to another position of the list of a project.</summary>
	public const string MoveLevel = "levels.move";

	/// <summary>Chooses the <c>.prj2</c> file that a level opens and builds.</summary>
	public const string SetLevelStartupFile = "levels.setStartupFile";

	/// <summary>Builds one level, or every level, with Tomb Editor.</summary>
	public const string BuildLevels = "levels.build";

	/// <summary>Builds the script of a project through its Scripting Studio.</summary>
	public const string BuildProjectScript = "project.buildScript";

	/// <summary>Lists the plugins of an open project.</summary>
	public const string ListPlugins = "plugins.list";

	/// <summary>Installs a plugin from a zip file or a folder.</summary>
	public const string InstallPlugin = "plugins.install";

	/// <summary>Removes a plugin from a project.</summary>
	public const string UninstallPlugin = "plugins.uninstall";

	/// <summary>Starts the game of a project.</summary>
	public const string StartGame = "game.start";

	/// <summary>Stops the game of a project.</summary>
	public const string StopGame = "game.stop";

	/// <summary>Reads the log of the game.</summary>
	public const string ReadGameLog = "game.readLog";

	/// <summary>Moves the logs and error dumps of the game into the recycle bin.</summary>
	public const string DeleteGameLogs = "game.deleteLogs";

	/// <summary>Renames the launcher of a project.</summary>
	public const string RenameLauncher = "game.renameLauncher";

	/// <summary>Writes an icon into the launcher of a project.</summary>
	public const string ChangeGameIcon = "game.changeIcon";

	/// <summary>Sets or removes the picture of the splash screen of the launcher.</summary>
	public const string ChangeSplash = "game.changeSplash";

	/// <summary>Reads the picture and the settings of the splash screen of the launcher.</summary>
	public const string GetSplash = "game.getSplash";

	/// <summary>Changes the bars, colors, accent and time of the splash screen of the launcher.</summary>
	public const string SetSplashSettings = "game.setSplashSettings";

	/// <summary>Lists the in-game pictures of a project.</summary>
	public const string ListGameImages = "game.listImages";

	/// <summary>Sets an in-game picture of a project, its blank, or the picture of the engine.</summary>
	public const string SetGameImage = "game.setImage";
}
