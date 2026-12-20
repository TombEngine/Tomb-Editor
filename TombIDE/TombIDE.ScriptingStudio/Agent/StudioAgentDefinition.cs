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
/// file or a rename that is written at once, because each of them is one undo step of the studio. Auto asks about the build, because it saves every modified file first.
/// </para>
/// </remarks>
public static class StudioAgentDefinition
{
	/// <summary>
	/// Gets the ids of every command that an agent can reach, in the order of the AI agents page. The ids of the editor commands are those of <c>Nickelony.CodeKit.Editor.Commands</c>.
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
		AgentCommandIds.ListFiles,
		AgentCommandIds.CheckScript,
		AgentCommandIds.ListApi,
		AgentCommandIds.ReadApi,
		AgentCommandIds.SearchApi,
		AgentCommandIds.Build
	];

	/// <summary>
	/// Gets the ids of the listed actions that Auto asks about: the build, because it first saves every modified file of the user at once, which is no undo step. The other writes run
	/// in Auto, because each is one undo step of the studio.
	/// </summary>
	public static IReadOnlyList<string> OffByDefault { get; } = [AgentCommandIds.Build];

	/// <summary>
	/// Builds the commands an agent can reach, with their recommendations, from the catalog of the studio.
	/// </summary>
	/// <param name="host">The command host, once the agent commands have registered.</param>
	/// <returns>The permissions.</returns>
	public static AgentPermissionSet CreatePermissions(CommandHost host)
		=> AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, CommandIds, OffByDefault);
}
