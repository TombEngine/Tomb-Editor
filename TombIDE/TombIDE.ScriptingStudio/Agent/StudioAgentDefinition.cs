using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombIDE.ScriptingStudio.Agent;

/// <summary>
/// The commands of the studio that an agent can ever reach, which of them start off, and how the agent settings of earlier versions move into the agent settings of the suite.
/// </summary>
/// <remarks>
/// <para>
/// The list is explicit: a command that is not on it does not exist for an agent, whatever the user allows. The switch, auto mode and the choices of the user live in the agent settings of
/// the suite (<see cref="SuiteAgentSettingsStore"/>), a file of the Windows account; a project file that travels with a zipped or shared project cannot turn the bridge on or widen the list.
/// </para>
/// <para>
/// Every query is recommended, and so is every action that the user reviews or can take back: opening a file, moving the caret, a change that the user reviews, and a change, a new
/// file or a rename that is written at once, because each of them is one undo step of the studio. The build starts off, because it saves every modified file first.
/// </para>
/// </remarks>
public static class StudioAgentDefinition
{
	// The ids under which earlier versions kept the switch and the permissions, in the account file of TombIDE, each permission with the commands it stood for.
	private const string EarlierEnabledId = "agent.enabled";

	private static readonly (string SettingId, string[] CommandIds)[] s_earlierPermissions =
	[
		("agent.allow.openFile", [AgentCommandIds.OpenDocument]),
		("agent.allow.readDocument", [AgentCommandIds.GetContext]),
		("agent.allow.listProblems", [AgentCommandIds.GetDiagnostics, AgentCommandIds.GetWorkspaceDiagnostics]),
		("agent.allow.build", [AgentCommandIds.Build]),
		("agent.allow.findInFiles", [AgentCommandIds.FindInFiles]),
		("agent.allow.goTo", [AgentCommandIds.GoTo, AgentCommandIds.Select, AgentCommandIds.RevealLine]),
		("agent.allow.proposeChange", [AgentCommandIds.ProposeChange])
	];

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
	/// Gets the ids of the listed actions that start off: the build, because it first saves every modified file of the user at once, which is no undo step. The other writes are
	/// on, because each is one undo step of the studio.
	/// </summary>
	public static IReadOnlyList<string> OffByDefault { get; } = [AgentCommandIds.Build];

	/// <summary>
	/// Builds the commands an agent can reach, with their recommendations, from the catalog of the studio.
	/// </summary>
	/// <param name="host">The command host, once the agent commands have registered.</param>
	/// <returns>The permissions.</returns>
	public static AgentPermissionSet CreatePermissions(CommandHost host)
		=> AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, CommandIds, OffByDefault);

	/// <summary>
	/// Reads the agent settings that an earlier version kept in the account file of TombIDE: the switch, and each permission as a choice for the commands it stood for.
	/// </summary>
	/// <param name="filePath">The account file of the earlier version.</param>
	/// <param name="permissions">The commands an agent can reach now; a choice that equals the recommendation is not kept.</param>
	/// <returns>The settings, or <see langword="null"/> when the file is missing, cannot be read or holds no agent setting.</returns>
	/// <remarks>
	/// Earlier versions had every permission off until the user turned it on, so a permission that the file does not hold was off, and it stays off for a user who had set the bridge up.
	/// </remarks>
	public static AgentToolSettings? ReadEarlierSettings(string filePath, AgentPermissionSet permissions)
	{
		if (ReadEarlierValues(filePath) is not { } values)
			return null;

		AgentToolSettings settings = AgentToolSettings.Off with { Enabled = values.TryGetValue(EarlierEnabledId, out bool enabled) && enabled };

		foreach ((string settingId, string[] commandIds) in s_earlierPermissions)
		{
			bool allowed = values.TryGetValue(settingId, out bool value) && value;

			foreach (string commandId in commandIds)
			{
				if (permissions.Find(commandId) is { } permission)
					settings = settings.WithCommand(permission, allowed);
			}
		}

		return settings;
	}

	private static Dictionary<string, bool>? ReadEarlierValues(string filePath)
	{
		try
		{
			if (!File.Exists(filePath))
				return null;

			ReadOnlySpan<byte> bytes = File.ReadAllBytes(filePath);

			if (bytes.StartsWith(Encoding.UTF8.Preamble))
				bytes = bytes[Encoding.UTF8.Preamble.Length..];

			var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

			if (JsonNode.Parse(bytes, documentOptions: options) is not JsonObject root)
				return null;

			Dictionary<string, bool> values = new(StringComparer.Ordinal);

			foreach ((string id, JsonNode? node) in root)
			{
				if ((id == EarlierEnabledId || s_earlierPermissions.Any(permission => permission.SettingId == id)) && node is JsonValue value && value.TryGetValue(out bool flag))
					values[id] = flag;
			}

			return values.Count == 0 ? null : values;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
		{
			return null;
		}
	}
}
