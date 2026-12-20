using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The settings of the agent bridges of TombIDE: the switch that starts them, and the explicit list of what an agent may do, one setting for each thing. The bridge of the studio (the scripts)
/// and the bridge of the shell (the projects) follow the same switch and read the same list.
/// </summary>
/// <remarks>
/// <para>
/// Everything is off by default, and every setting is a user setting only: a project file that travels with a zipped or shared project cannot turn the bridge on or widen the
/// list, so opening somebody else's project never lets an agent in. A setting stands for one or two command ids; the rule that the bridge reads is built from the settings that are on
/// (<see cref="CreateRule"/>), and it changes when a setting does. Whatever is allowed, the user is still asked before an agent runs a command for the first time in a session.
/// </para>
/// </remarks>
public static class AgentSettings
{
	// The English descriptions, once: the string table carries the same text (the settings text test compares them).
	private static readonly FrozenDictionary<string, string> s_descriptions = new Dictionary<string, string>
	{
		["agent.enabled"] = "Starts the agent bridge: a local AI agent (an MCP client) can then ask TombIDE to run the commands that you allow below. It is off until you turn it on, it listens on a pipe of your Windows account only (no network), and TombIDE asks you before an agent runs each command for the first time in a session. Use the command Copy Agent Setup for the entry that goes into the configuration of the agent.",
		["agent.allow.openFile"] = "Lets an agent open a file of the project in a tab. It cannot open a file outside the script folder.",
		["agent.allow.readDocument"] = "Lets an agent read the active document, its selection, the visible lines and the list of open documents.",
		["agent.allow.listProblems"] = "Lets an agent read the problems of the open documents and of the whole project.",
		["agent.allow.build"] = "Lets an agent run the build of the script. A build saves every modified file first, as the Build command does. The errors come back through the problems list.",
		["agent.allow.findInFiles"] = "Lets an agent search the files of the script folder for a text or a regular expression (unsaved text included).",
		["agent.allow.goTo"] = "Lets an agent move the caret to a line and character, select a range and scroll a line into view. Going to a place in a file opens the file and makes it the active document, so together with reading the active document it reaches every file of the script folder.",
		["agent.allow.proposeChange"] = "Lets an agent propose a change to documents. You review the change in a window and accept or reject it; an accepted change stays unsaved and is one undo step.",
		["agent.allow.readProjects"] = "Lets an agent read the open projects and the projects of the start page, the engines that a new project can use, and the settings, levels, plugins and level script entries of an open project.",
		["agent.allow.manageProjects"] = "Lets an agent create a project from an engine, open a project, close a project that has no unsaved documents, and rename a project. Creating a project writes a new folder; nothing else is deleted.",
		["agent.allow.manageLevels"] = "Lets an agent create a level, import a level from a .prj2 file, and add the script entry and the string of a level. The level files and the scripts are written at once and are not undone with Undo.",
		["agent.allow.managePlugins"] = "Lets an agent install a plugin from a zip file or a folder, and remove a plugin from a project (its files go into the recycle bin).",
		["agent.allow.buildProject"] = "Lets an agent build a project: one level or every level with Tomb Editor, as Re-build Level does, and the script, as the Build command of the Scripting Studio does. The level builds show in the Output pane of the Level Manager; the script build saves every modified script file first and shows in the studio.",
		["agent.allow.playGame"] = "Lets an agent start the game of a project, stop it (every program that runs from the engine folder of the project), and read the logs that the game writes."
	}.ToFrozenDictionary();

	/// <summary>
	/// Tells whether a setting id belongs to the agent bridge. Those settings are kept in the file of the Windows account, never in the configuration folder of the installation.
	/// </summary>
	/// <param name="id">The id of a setting.</param>
	/// <returns><see langword="true"/> for the settings of this class.</returns>
	public static bool IsAgentSetting(string id)
		=> id.StartsWith("agent.", StringComparison.Ordinal);

	/// <summary>Gets the switch that starts the agent bridge.</summary>
	public static SettingDescriptor<bool> Enabled { get; } = Create("agent.enabled", "~TombIDE.Settings.agent.enabled", "Allow AI agents to connect (agent bridge)");

	/// <summary>Gets the permission to open a file.</summary>
	public static SettingDescriptor<bool> AllowOpenFile { get; } = Create("agent.allow.openFile", "~TombIDE.Settings.agent.allow.openFile", "Agent: open a file");

	/// <summary>Gets the permission to read the active document and the open documents.</summary>
	public static SettingDescriptor<bool> AllowReadDocument { get; } = Create("agent.allow.readDocument", "~TombIDE.Settings.agent.allow.readDocument", "Agent: read the active document");

	/// <summary>Gets the permission to read the problems.</summary>
	public static SettingDescriptor<bool> AllowListProblems { get; } = Create("agent.allow.listProblems", "~TombIDE.Settings.agent.allow.listProblems", "Agent: list the problems");

	/// <summary>Gets the permission to build.</summary>
	public static SettingDescriptor<bool> AllowBuild { get; } = Create("agent.allow.build", "~TombIDE.Settings.agent.allow.build", "Agent: build the script");

	/// <summary>Gets the permission to search the files.</summary>
	public static SettingDescriptor<bool> AllowFindInFiles { get; } = Create("agent.allow.findInFiles", "~TombIDE.Settings.agent.allow.findInFiles", "Agent: find in files");

	/// <summary>Gets the permission to move the caret and the selection.</summary>
	public static SettingDescriptor<bool> AllowGoTo { get; } = Create("agent.allow.goTo", "~TombIDE.Settings.agent.allow.goTo", "Agent: go to a place in a document");

	/// <summary>Gets the permission to propose a change that the user reviews.</summary>
	public static SettingDescriptor<bool> AllowProposeChange { get; } = Create("agent.allow.proposeChange", "~TombIDE.Settings.agent.allow.proposeChange", "Agent: propose a change (you review it)");

	/// <summary>Gets the permission to read the projects, their levels, plugins and level script entries.</summary>
	public static SettingDescriptor<bool> AllowReadProjects { get; } = Create("agent.allow.readProjects", "~TombIDE.Settings.agent.allow.readProjects", "Agent: read the projects");

	/// <summary>Gets the permission to create, open, close and rename projects.</summary>
	public static SettingDescriptor<bool> AllowManageProjects { get; } = Create("agent.allow.manageProjects", "~TombIDE.Settings.agent.allow.manageProjects", "Agent: create, open, close and rename projects");

	/// <summary>Gets the permission to create and import levels and to add their script entries.</summary>
	public static SettingDescriptor<bool> AllowManageLevels { get; } = Create("agent.allow.manageLevels", "~TombIDE.Settings.agent.allow.manageLevels", "Agent: create and import levels");

	/// <summary>Gets the permission to install and remove plugins.</summary>
	public static SettingDescriptor<bool> AllowManagePlugins { get; } = Create("agent.allow.managePlugins", "~TombIDE.Settings.agent.allow.managePlugins", "Agent: install and remove plugins");

	/// <summary>Gets the permission to build the levels of a project with Tomb Editor and its script with the Scripting Studio.</summary>
	public static SettingDescriptor<bool> AllowBuildProject { get; } = Create("agent.allow.buildProject", "~TombIDE.Settings.agent.allow.buildProject", "Agent: build the levels and the script of a project");

	/// <summary>Gets the permission to start and stop the game and read its logs.</summary>
	public static SettingDescriptor<bool> AllowPlayGame { get; } = Create("agent.allow.playGame", "~TombIDE.Settings.agent.allow.playGame", "Agent: start and stop the game, read its log");

	/// <summary>
	/// Gets what each permission lets an agent run: the ids of the commands that the setting names. The ids of the editor commands are those of <c>Nickelony.CodeKit.Editor.Commands</c>.
	/// The permissions of the projects, the levels, the plugins and the game are for the bridge of the shell, the others for the bridge of the studio; each bridge finds only its own commands.
	/// </summary>
	public static IReadOnlyList<(SettingDescriptor<bool> Setting, string[] CommandIds)> Permissions { get; } =
	[
		(AllowOpenFile, [AgentCommandIds.OpenDocument]),
		(AllowReadDocument, [AgentCommandIds.GetContext]),
		(AllowListProblems, [AgentCommandIds.GetDiagnostics, AgentCommandIds.GetWorkspaceDiagnostics]),
		(AllowBuild, [AgentCommandIds.Build]),
		(AllowFindInFiles, [AgentCommandIds.FindInFiles]),
		(AllowGoTo, [AgentCommandIds.GoTo, AgentCommandIds.Select, AgentCommandIds.RevealLine]),
		(AllowProposeChange, [AgentCommandIds.ProposeChange]),
		(AllowReadProjects, [AgentCommandIds.ListProjects, AgentCommandIds.ListProjectTemplates, AgentCommandIds.GetProject, AgentCommandIds.ListLevels, AgentCommandIds.GetLevelScript, AgentCommandIds.ListPlugins]),
		(AllowManageProjects, [AgentCommandIds.CreateProject, AgentCommandIds.OpenProject, AgentCommandIds.CloseProject, AgentCommandIds.RenameProject]),
		(AllowManageLevels, [AgentCommandIds.CreateLevel, AgentCommandIds.ImportLevel, AgentCommandIds.AddLevelScript]),
		(AllowManagePlugins, [AgentCommandIds.InstallPlugin, AgentCommandIds.UninstallPlugin]),
		(AllowBuildProject, [AgentCommandIds.BuildLevels, AgentCommandIds.BuildProjectScript]),
		(AllowPlayGame, [AgentCommandIds.StartGame, AgentCommandIds.StopGame, AgentCommandIds.ReadGameLog])
	];

	/// <summary>Gets every setting of the agent bridge, in the order of its page.</summary>
	public static IReadOnlyList<SettingDescriptor> All { get; } = [Enabled, .. Permissions.Select(static permission => permission.Setting)];

	/// <summary>Gets every command id that a permission can allow, which is all an agent can ever reach.</summary>
	public static FrozenSet<string> AllowableCommandIds { get; } = Permissions.SelectMany(static permission => permission.CommandIds).ToFrozenSet(StringComparer.Ordinal);

	/// <summary>
	/// Builds the rule that the bridge reads from the settings that are on.
	/// </summary>
	/// <param name="settings">The settings.</param>
	/// <returns>The rule; with no permission on it allows nothing.</returns>
	public static AgentAllowRule CreateRule(ISettings settings)
		=> new([.. Permissions.Where(permission => settings.Get(permission.Setting)).SelectMany(static permission => permission.CommandIds)]);

	private static SettingDescriptor<bool> Create(string id, string key, string english)
		=> new(id, "Agent", defaultValue: false, new LocalizedText(key + ".Title", english), new LocalizedText(key + ".Description", s_descriptions[id]));
}
