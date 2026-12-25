using System.Collections.Generic;
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of the shell that an agent can ever reach through the bridge of the projects (<see cref="AgentTools.TombIdeProjects"/>), and which of them Auto asks about.
/// </summary>
/// <remarks>
/// <para>
/// The list is explicit: a command that is not on it does not exist for an agent, whatever mode the user chose. The switch, the mode and the choices of the user live in the agent settings
/// of the suite (<see cref="SuiteAgentSettingsStore"/>), a file of the Windows account, so a project file that travels with a zipped or shared project cannot turn the bridge on or widen the list.
/// </para>
/// <para>
/// Every query is recommended. Auto asks about the actions that write or remove files, run a build or start or stop a program: none of them is undone with Undo. Opening and closing a
/// project are recommended, because they change no file and a close refuses while the project has unsaved work.
/// </para>
/// </remarks>
public static class ProjectAgentDefinition
{
	/// <summary>The text that tells an agent what the commands of the shell cannot say themselves.</summary>
	public const string Instructions =
		"This is TombIDE, the project manager of Tomb Raider level projects. A command names a project by the full path of its .trproj file or by the name of an open project; "
		+ "with no project named it acts on the project in front of the window. Call projects.list for the open projects and those of the start page, and project.get for the "
		+ "settings of one and the notes that the user wrote for you about it: read them before you work on its levels. project.getEngineGuide answers what the engine of a project can do: read it before you write scripts or plan puzzles. Levels are named by their name or the name of their folder (levels.list); levels.rename, levels.move and levels.delete change them as the Level "
		+ "Manager does, and a deleted level sends its folder to the recycle bin; levels.setStartupFile chooses the .prj2 file that a level opens and levels.build builds. levels.addScript and levels.removeScript write and remove the script entry of a level. "
		+ "levels.openInTombEditor opens a level in Tomb Editor and names the running editor, whose own server (tombeditor) then edits the level. Build the levels with levels.build and the script with project.buildScript, start the game "
		+ "with game.start, read what it wrote with game.readLog and stop it with game.stop. game.renameLauncher, game.changeIcon and game.changeSplash change the launcher, its icon "
		+ "and the picture of its splash screen as the Game page does; game.getSplash and game.setSplashSettings read and change the bars, colors, accent and time of the "
		+ "splash screen, and game.listImages and game.setImage the in-game pictures of the engine (loading screens, logo), by the rules and fixes of the page. projects.import makes a project of a game folder "
		+ "that has none (read projects.getImportPlan first), project.setFolder changes the folders of a project, project.updateEngine updates its engine with a backup (project.getEngineStatus tells whether there is an update), "
		+ "and project.publish writes the release archive (project.getPublishPlan lists what it will hold). Files are changed at once and are not undone with Undo. The scripts are edited "
		+ "through the other bridge of TombIDE (the server tombide, TombIDE.exe --mcp-relay), not this one: a project needs both. A command that is not listed does not exist for you, and depending on the mode the user "
		+ "chose, an edit may first ask the user, who can refuse it.";

	/// <summary>Gets the ids of every command that an agent can reach, in the order of the Agents page.</summary>
	public static IReadOnlyList<string> CommandIds { get; } =
	[
		AgentCommandIds.ListProjects,
		AgentCommandIds.ListProjectTemplates,
		AgentCommandIds.GetImportPlan,
		AgentCommandIds.GetProject,
		AgentCommandIds.GetEngineGuide,
		AgentCommandIds.GetEngineStatus,
		AgentCommandIds.GetPublishPlan,
		AgentCommandIds.ListLevels,
		AgentCommandIds.GetLevelScript,
		AgentCommandIds.ListPlugins,
		AgentCommandIds.ReadGameLog,
		AgentCommandIds.GetSplash,
		AgentCommandIds.ListGameImages,
		AgentCommandIds.OpenProject,
		AgentCommandIds.CloseProject,
		AgentCommandIds.CreateProject,
		AgentCommandIds.ImportProject,
		AgentCommandIds.RenameProject,
		AgentCommandIds.SetProjectFolder,
		AgentCommandIds.UpdateProjectEngine,
		AgentCommandIds.PublishProject,
		AgentCommandIds.CreateLevel,
		AgentCommandIds.ImportLevel,
		AgentCommandIds.AddLevelScript,
		AgentCommandIds.RemoveLevelScript,
		AgentCommandIds.RenameLevel,
		AgentCommandIds.MoveLevel,
		AgentCommandIds.SetLevelStartupFile,
		AgentCommandIds.DeleteLevel,
		AgentCommandIds.OpenLevelInTombEditor,
		AgentCommandIds.InstallPlugin,
		AgentCommandIds.UninstallPlugin,
		AgentCommandIds.BuildLevels,
		AgentCommandIds.BuildProjectScript,
		AgentCommandIds.StartGame,
		AgentCommandIds.StopGame,
		AgentCommandIds.DeleteGameLogs,
		AgentCommandIds.RenameLauncher,
		AgentCommandIds.ChangeGameIcon,
		AgentCommandIds.ChangeSplash,
		AgentCommandIds.SetSplashSettings,
		AgentCommandIds.SetGameImage
	];

	/// <summary>
	/// Gets the ids of the listed actions that Auto asks about: they write, move or remove files (a new or imported project, a rename, its folders, its engine, its release archive, levels, their order and the .prj2 file they open, script entries, plugins, the logs, the builds, which save
	/// pending work first, and the launcher, its icon, its splash screen and the in-game pictures) start and stop the game, or open a level in Tomb Editor, whose running window it may replace the level of.
	/// </summary>
	public static IReadOnlyList<string> OffByDefault { get; } =
	[
		AgentCommandIds.CreateProject,
		AgentCommandIds.ImportProject,
		AgentCommandIds.RenameProject,
		AgentCommandIds.SetProjectFolder,
		AgentCommandIds.UpdateProjectEngine,
		AgentCommandIds.PublishProject,
		AgentCommandIds.CreateLevel,
		AgentCommandIds.ImportLevel,
		AgentCommandIds.AddLevelScript,
		AgentCommandIds.RemoveLevelScript,
		AgentCommandIds.RenameLevel,
		AgentCommandIds.MoveLevel,
		AgentCommandIds.SetLevelStartupFile,
		AgentCommandIds.DeleteLevel,
		AgentCommandIds.OpenLevelInTombEditor,
		AgentCommandIds.InstallPlugin,
		AgentCommandIds.UninstallPlugin,
		AgentCommandIds.BuildLevels,
		AgentCommandIds.BuildProjectScript,
		AgentCommandIds.StartGame,
		AgentCommandIds.StopGame,
		AgentCommandIds.DeleteGameLogs,
		AgentCommandIds.RenameLauncher,
		AgentCommandIds.ChangeGameIcon,
		AgentCommandIds.ChangeSplash,
		AgentCommandIds.SetSplashSettings,
		AgentCommandIds.SetGameImage
	];

	/// <summary>
	/// Builds the commands an agent can reach, with their recommendations, from the catalog of the shell.
	/// </summary>
	/// <param name="host">The command host of the shell, once the agent commands have registered.</param>
	/// <returns>The permissions.</returns>
	public static AgentPermissionSet CreatePermissions(CommandHost host)
		=> AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, CommandIds, OffByDefault);
}
