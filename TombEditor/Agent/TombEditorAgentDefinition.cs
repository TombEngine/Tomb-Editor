#nullable enable

using System.Collections.Generic;
using TombEditor.Commands;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;

namespace TombEditor.Agent;

/// <summary>
/// What Tomb Editor tells an agent, and which of the commands that the rule lists start off until the user allows them.
/// </summary>
public static class TombEditorAgentDefinition
{
    /// <summary>The text that tells an agent what the tools cannot say: what the program is, how the level is addressed and measured, and how its edits are undone.</summary>
    public const string Instructions =
        "This is Tomb Editor, the level editor of the classic Tomb Raider games and of Tomb Engine. A level is a set of rooms on a grid of sectors; rooms connect through portals. Start with "
        + "level.summary, then rooms.list and rooms.get for the rooms, sectors.get for the sectors of a room, objects.list and objects.get for its objects, and the lists of portals, triggers, lights, "
        + "volumes, event sets and textures. Rooms are named by their slot, sectors by their room and their x and z in the room (sector (0, 0) is the corner of the room with the lowest x and z), "
        + "objects by their room, index and the fingerprint of objects.list, or by their script id or Lua name. Units: a sector is 1024 world units (about 2 meters), a click is 256 world units, "
        + "and angles are in degrees. Your commands name what they change and never act on what the user has selected; view.focus is the one that moves the selection and the camera of the user, "
        + "on purpose, so the user can follow your work: use it before you change a place the user cannot see. Every edit you make is one undo step named \"Agent: \" and the title of its command. "
        + "agent.undo takes back your own newest steps and refuses when the newest step is the user's: ask the user then. edit.undo and edit.redo play any step, the user's included, and are "
        + "off unless the user gave you full control. Commands that open a dialog are not available to you, and while the user runs a command or has a dialog open your changes are refused: try "
        + "again later. A NotFound for level.summary, or a refusal that says the application could not ask for approval, can mean that agent access is off at the moment: try again later. Only "
        + "the commands that the user allowed are listed.";

    /// <summary>
    /// Gets the ids of the listed actions that start off. Every other listed command is recommended: the queries read only, every listed edit is an undo step that the user can take back, and
    /// <c>agent.undo</c> takes back only the steps of the agent.
    /// </summary>
    /// <remarks>
    /// <c>edit.undo</c> and <c>edit.redo</c> play the newest step whoever made it, so an agent could take back the work of the user, and its next change would clear the redo list of the user.
    /// They are for Full control.
    /// </remarks>
    public static IReadOnlyList<string> OffByDefault { get; } = [TombEditorUndoContributor.UndoId, TombEditorUndoContributor.RedoId];

    /// <summary>
    /// Builds the commands an agent can reach, with their recommendations, from the catalog of the program.
    /// </summary>
    /// <param name="host">The command host, once every contributor has registered.</param>
    /// <returns>The permissions.</returns>
    public static AgentPermissionSet CreatePermissions(CommandHost host)
        => AgentPermissionSet.FromCatalog(host.Catalog.Descriptors, TombEditorAgentRules.CommandIds, OffByDefault);
}
