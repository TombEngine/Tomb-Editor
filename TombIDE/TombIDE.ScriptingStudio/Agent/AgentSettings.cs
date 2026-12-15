using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The settings of the agent bridge (plan T7, phase 9): the switch that starts it, and the explicit list of what an agent may do, one setting for each thing.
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
		["agent.allow.proposeChange"] = "Lets an agent propose a change to documents. You review the change in a window and accept or reject it; an accepted change stays unsaved and is one undo step."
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

	/// <summary>
	/// Gets what each permission lets an agent run: the ids of the commands that the setting names. The ids of the editor commands are those of <c>Nickelony.CodeKit.Editor.Commands</c>.
	/// </summary>
	public static IReadOnlyList<(SettingDescriptor<bool> Setting, string[] CommandIds)> Permissions { get; } =
	[
		(AllowOpenFile, [AgentCommandIds.OpenDocument]),
		(AllowReadDocument, [AgentCommandIds.GetContext]),
		(AllowListProblems, [AgentCommandIds.GetDiagnostics, AgentCommandIds.GetWorkspaceDiagnostics]),
		(AllowBuild, [AgentCommandIds.Build]),
		(AllowFindInFiles, [AgentCommandIds.FindInFiles]),
		(AllowGoTo, [AgentCommandIds.GoTo, AgentCommandIds.Select, AgentCommandIds.RevealLine]),
		(AllowProposeChange, [AgentCommandIds.ProposeChange])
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
