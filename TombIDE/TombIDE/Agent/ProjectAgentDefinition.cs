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
	/// <summary>Gets the ids of every command that an agent can reach, in the order of the AI agents page.</summary>
	public static IReadOnlyList<string> CommandIds { get; } =
	[
		AgentCommandIds.ListProjects,
		AgentCommandIds.ListProjectTemplates,
		AgentCommandIds.GetProject,
		AgentCommandIds.ListLevels,
		AgentCommandIds.GetLevelScript,
		AgentCommandIds.ListPlugins,
		AgentCommandIds.ReadGameLog,
		AgentCommandIds.OpenProject,
		AgentCommandIds.CloseProject,
		AgentCommandIds.CreateProject,
		AgentCommandIds.RenameProject,
		AgentCommandIds.CreateLevel,
		AgentCommandIds.ImportLevel,
		AgentCommandIds.AddLevelScript,
		AgentCommandIds.InstallPlugin,
		AgentCommandIds.UninstallPlugin,
		AgentCommandIds.BuildLevels,
		AgentCommandIds.BuildProjectScript,
		AgentCommandIds.StartGame,
		AgentCommandIds.StopGame
	];

	/// <summary>
	/// Gets the ids of the listed actions that Auto asks about: they write, move or remove files (a new project, a rename, levels, script entries, plugins, the builds, which save
	/// pending work first) or start and stop the game.
	/// </summary>
	public static IReadOnlyList<string> OffByDefault { get; } =
	[
		AgentCommandIds.CreateProject,
		AgentCommandIds.RenameProject,
		AgentCommandIds.CreateLevel,
		AgentCommandIds.ImportLevel,
		AgentCommandIds.AddLevelScript,
		AgentCommandIds.InstallPlugin,
		AgentCommandIds.UninstallPlugin,
		AgentCommandIds.BuildLevels,
		AgentCommandIds.BuildProjectScript,
		AgentCommandIds.StartGame,
		AgentCommandIds.StopGame
	];

	/// <summary>
	/// Builds the commands an agent can reach, with their recommendations, from the catalog of the shell.
	/// </summary>
	/// <param name="host">The command host of the shell, once the agent commands have registered.</param>
	/// <returns>The permissions.</returns>
	public static AgentPermissionSet CreatePermissions(CommandHost host)
		=> AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, CommandIds, OffByDefault);
}
