#nullable enable

using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;
using WadTool.Commands;

namespace WadTool.Agent;

/// <summary>
/// Decides which commands of WadTool an AI agent can reach through the agent bridge: an explicit list of ids, pinned by a test, so a new command never becomes reachable by accident.
/// </summary>
/// <remarks>
/// <para>
/// The list is small on purpose. Two queries read the open wads (<c>wad.info</c>, <c>objects.list</c>), and the actions that change objects take their ids as arguments (the
/// conversions of the lighting and of the texture mapping, the consolidation of the textures, <c>object.remove</c> and <c>object.assignId</c>). Those commands never read what the
/// user has selected: an action that the user starts from a menu is run with the selected objects as its argument, and a run without ids is invalid (DECISIONS-SUITE G.14).
/// </para>
/// <para>
/// Left out, with the reason: every Interactive command (the library refuses them as well: they open dialogs, and the agent would wait for a person); opening and saving wads
/// and the reference level (they replace the wad of the user or write the files of the user, and the commands that take a path are Interactive); <c>file.clearRecent</c> and
/// <c>reference.unload</c> (they change what the user set up, not the wad); and Undo and Redo, because an agent that undid the newest step would take back the work of the user, and
/// its next change would clear the redo list of the user. The user undoes what an agent did: every step of an agent is labeled with the name of the command and the word Agent.
/// </para>
/// </remarks>
public static class WadToolAgentRules
{
    /// <summary>The name of the bridge, which the pipe and the relay of an agent derive from.</summary>
    public const string BridgeName = "wadtool";

    /// <summary>Gets the ids of the commands that an agent can reach, in the order of the catalog.</summary>
    public static IReadOnlyList<string> CommandIds { get; } =
    [
        WadToolCommandIds.WadInfo,
        WadToolCommandIds.ObjectsList,
        WadToolCommandIds.ObjectRemove,
        WadToolCommandIds.ObjectAssignId,
        WadToolCommandIds.LightingToVertexColors,
        WadToolCommandIds.LightingToNormals,
        WadToolCommandIds.UvToTiled,
        WadToolCommandIds.UvToUvMapped,
        WadToolCommandIds.TexturesConsolidate
    ];

    /// <summary>Creates the rule.</summary>
    /// <returns>The rule.</returns>
    public static AgentAllowRule Create()
        => new(CommandIds);
}
