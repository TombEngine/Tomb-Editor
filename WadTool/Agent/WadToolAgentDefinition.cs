#nullable enable

using System.Collections.Generic;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace WadTool.Agent;

/// <summary>
/// What WadTool tells an agent, and which of the commands that the rule lists start off until the user allows them.
/// </summary>
public static class WadToolAgentDefinition
{
    /// <summary>The text that tells an agent what the tools cannot say: what the program is and how to change the wad.</summary>
    public const string Instructions =
        "This is WadTool, the editor of the object wads (moveables, statics and sprite sequences) of levels of the classic games. Call wad.info to see the open wads and objects.list to see the objects of one: "
        + "kind, slot (type id) and name. You change the destination wad only, and you name the objects by kind and slot; what the user has selected in the trees is not part of your commands. "
        + "The commands convert the lighting or the texture mapping of objects, consolidate their textures, remove objects and move an object to a free slot. Every change you make is an undo step "
        + "of the user, labeled with the word Agent, who can take it back; you cannot undo yourself. Commands that open a dialog or an editor are not available to you, and while the user runs a "
        + "command or has a window open your changes are refused: try again later. A NotFound for wad.info or objects.list, or a refusal that says the application could not ask for approval, can mean that agent access is off at the moment: try again later. "
        + "Only the commands that the user allowed are listed.";

    /// <summary>
    /// Gets the ids of the listed actions that write files or cannot be undone, so they start off. Every other listed command is recommended: the queries read only, and every
    /// listed action is an undo step of the user. A command that saves, exports or deletes a file belongs here.
    /// </summary>
    public static IReadOnlyList<string> OffByDefault { get; } = [];

    /// <summary>
    /// Builds the commands an agent can reach, with their recommendations, from the catalog of the program.
    /// </summary>
    /// <param name="host">The command host, once every contributor has registered.</param>
    /// <returns>The permissions.</returns>
    public static AgentPermissionSet CreatePermissions(CommandHost host)
        => AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, WadToolAgentRules.CommandIds, OffByDefault);
}
