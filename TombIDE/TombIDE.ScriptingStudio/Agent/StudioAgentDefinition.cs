using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The commands of the studio that an agent can ever reach, and which of them Auto asks about.
/// </summary>
/// <remarks>
/// <para>
/// The list is explicit: a command that is not on it does not exist for an agent, whatever mode the user chose. The switch, the mode and the choices of the user live in the agent settings
/// of the suite (<see cref="SuiteAgentSettingsStore"/>), a file of the Windows account; a project file that travels with a zipped or shared project cannot turn the bridge on or widen the list.
/// </para>
/// <para>
/// Every query is recommended, and so is every action that the user reviews or can take back: opening a file, moving the caret, a change that the user reviews, and a change, a new
/// file or a rename that is written at once, because each of them is one undo step of the studio. Auto asks about the build, because it saves every modified file first, and about the delete of a
/// file, which goes to the recycle bin and is no undo step.
/// </para>
/// </remarks>
public static class StudioAgentDefinition
{
	/// <summary>The text that tells an agent what the application cannot say through its tools: how positions are counted, how to change a document, and how to check it.</summary>
	public const string Instructions =
		"This is TombIDE, the script editor of Tomb Raider level projects. Lines and characters count from 0, in UTF-16 code units, as editor.getContext reports them. "
		+ "Call editor.getContext to see what the user has open and selected, and editor.goTo to show them a place. Paths are relative to the script folder; files.list lists them "
		+ "and files.read reads them, with the unsaved text of an open tab. "
		+ "Change a document with editor.proposeChange when the user should review the change first, or write at once with editor.applyChange, files.write, files.create and "
		+ "files.rename: each write is one undo step of the studio, so the user can take it back. files.delete sends a file to the recycle bin, which is no undo step. After a write, call script.check and fix what it reports; build.start runs the "
		+ "compiler of an engine that has one. Before writing a TombEngine level script, look the API up with api.search, api.list and api.read: they serve the Lua API of the "
		+ "engine version of the project. Write any script that the level or the user calls for, but do not rebuild in Lua what the engine already does, such as picking up items, keys and their holes, switches and doors: "
		+ "those work through the slot of the object and a trigger in the level. The levels, the engine, the plugins and the game of the project are commands of the other server of TombIDE, the project manager. A command that is not listed does not exist for you, and depending on the mode the user chose, an edit "
		+ "may first ask the user, who can refuse it.";

	/// <summary>
	/// Gets the ids of every command that an agent can reach, in the order of the Agents page. The ids of the editor commands are those of <c>Nickelony.CodeKit.Editor.Commands</c>.
	/// </summary>
	public static IReadOnlyList<string> CommandIds { get; } =
	[
		AgentCommandIds.GetContext,
		AgentCommandIds.GetDiagnostics,
		AgentCommandIds.GetWorkspaceDiagnostics,
		AgentCommandIds.FindInFiles,
		AgentCommandIds.OpenDocument,
		AgentCommandIds.GoTo,
		AgentCommandIds.Select,
		AgentCommandIds.RevealLine,
		AgentCommandIds.ProposeChange,
		AgentCommandIds.ApplyChange,
		AgentCommandIds.WriteFile,
		AgentCommandIds.CreateFile,
		AgentCommandIds.RenameFile,
		AgentCommandIds.DeleteFile,
		AgentCommandIds.ListFiles,
		AgentCommandIds.ReadFile,
		AgentCommandIds.CheckScript,
		AgentCommandIds.ListApi,
		AgentCommandIds.ReadApi,
		AgentCommandIds.SearchApi,
		AgentCommandIds.Build
	];

	/// <summary>
	/// Gets the ids of the listed actions that Auto asks about: the build, because it first saves every modified file of the user at once, and the delete of a file, because only the recycle
	/// bin brings it back. Neither is an undo step; the other writes run in Auto, because each is one undo step of the studio.
	/// </summary>
	public static IReadOnlyList<string> OffByDefault { get; } = [AgentCommandIds.DeleteFile, AgentCommandIds.Build];

	/// <summary>
	/// Builds the commands an agent can reach, with their recommendations, from the catalog of the studio.
	/// </summary>
	/// <param name="host">The command host, once the agent commands have registered.</param>
	/// <returns>The permissions.</returns>
	public static AgentPermissionSet CreatePermissions(CommandHost host)
		=> AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, CommandIds, OffByDefault);
}
