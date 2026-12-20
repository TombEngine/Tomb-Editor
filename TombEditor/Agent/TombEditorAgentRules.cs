#nullable enable

using System.Collections.Generic;
using TombEditor.Commands;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Texturing;
using TombLib.Workbench.AgentBridge;

namespace TombEditor.Agent;

/// <summary>
/// Decides which commands of Tomb Editor an AI agent can reach through the agent bridge: an explicit list of ids, pinned by a test, so a new command never becomes reachable by accident.
/// </summary>
/// <remarks>
/// <para>
/// The list holds the cores of the command groups and nothing else: the Queries that read the level back (<c>level.summary</c>, <c>rooms.list</c>, <c>rooms.get</c>, <c>sectors.get</c>,
/// <c>objects.list</c>, <c>objects.get</c>, and the lists <c>portals.list</c>, <c>triggers.list</c>, <c>lights.list</c>, <c>volumes.list</c>, <c>eventSets.list</c> and <c>textures.list</c>), the
/// Queries that answer pictures of texture tiles (<c>textures.preview</c> and <c>textures.sheet</c>), and the Actions that change the rooms, the sectors, the geometry, the objects, the
/// texturing of the faces, the level textures and the animated texture sets. None of them writes a file: loading and removing a level texture and editing an animated set are undo steps
/// of the level settings, like the other edits. Every one of them takes its rooms, sectors and objects as arguments and never reads what the user has selected. A Query
/// changes nothing and answers a fingerprint of what it read.
/// </para>
/// <para>
/// <b>The agent leaves the selection of the user alone.</b> The cores that the commands of the menu and the keys share run with a service that selects what they made or moved
/// (<c>selectResults</c>); the container hands the agent a service that does not. So <c>rooms.add</c>, <c>rooms.duplicate</c>, <c>rooms.create-adjoining</c>, <c>objects.add</c> and <c>objects.move-lara</c>
/// select nothing and answer the slot or address of what they made, <c>geometry.add-portal</c> neither resets the selection nor cancels the tool action of the user, and <c>rooms.transform</c> leaves the
/// selection and the camera as they are (a selected room that it transformed is swapped for its new room in the selection, and the camera stays). The exception is a fix-up that cannot be skipped: when the selection of the user holds a thing that the command removes or replaces, it would point at an
/// instance that is gone, so these commands move it and say so in their descriptions. The fix-ups are <c>rooms.delete</c>, <c>rooms.merge</c>, <c>rooms.split</c>, <c>rooms.crop</c>,
/// <c>objects.delete</c> and <c>objects.split-sector-object</c> (a selection on the removed, merged, split or cropped room, object or sectors), and <c>rooms.transform</c> (a selected room that was
/// transformed is replaced in the selection by its new room). A test runs every listed Action through the agent path and pins both facts.
/// </para>
/// <para>
/// Left out, with the reason:
/// </para>
/// <list type="bullet">
/// <item><description>Every Interactive command (the legacy ids of the menus, the toolbars and the keys). They open dialogs or act on the selection, and the library refuses them to an agent as well.</description></item>
/// <item><description><c>edit.undo</c> and <c>edit.redo</c>. An agent that undid the newest step would take back the work of the user, and its next change would clear the redo list of the user. The user undoes what an agent did.</description></item>
/// <item><description><c>rooms.select-connected</c>, <c>rooms.select-where</c>, <c>rooms.select-by-tags</c> and <c>rooms.select-previous</c>. They change only what the user has selected, not the level, and the next menu command of the user acts on the selection.</description></item>
/// <item><description><c>rooms.switch-flip</c>. Despite its name it does not turn the flip map on or off and changes no data of the level: it only selects the flip room of a room (or the base room of a flip room) and answers its slot. It is a selection command like the four above, and an agent that wants the flip relation reads it from <c>rooms.list</c> or <c>rooms.get</c>.</description></item>
/// </list>
/// <para>
/// Every other core changes level data. A core whose size of a step can depend on the toolbar (<c>geometry.randomize</c>, <c>geometry.realign</c>, <c>geometry.convert-to-quads</c>, <c>geometry.smooth</c> and
/// <c>geometry.average</c>) takes an optional step height and uses 256 units, one click, without it; the commands of the user pass the step height of the toolbar. A run of <c>geometry.randomize</c>
/// without a seed cannot be repeated.
/// </para>
/// </remarks>
public static class TombEditorAgentRules
{
    /// <summary>The name of the bridge, which the pipe and the relay of an agent derive from.</summary>
    public const string BridgeName = AgentTools.TombEditorId;

    /// <summary>Gets the ids of the commands that an agent can reach, grouped by area.</summary>
    public static IReadOnlyList<string> CommandIds { get; } =
    [
        // Level.
        LevelInfoCommandIds.Summary,
        LevelInfoCommandIds.ListPortals,
        LevelInfoCommandIds.ListTriggers,
        LevelInfoCommandIds.ListLights,
        LevelInfoCommandIds.ListVolumes,
        LevelInfoCommandIds.ListEventSets,
        LevelInfoCommandIds.ListTextures,

        // Rooms.
        RoomCommandIds.List,
        RoomCommandIds.Get,
        RoomCommandIds.Add,
        RoomCommandIds.Delete,
        RoomCommandIds.Duplicate,
        RoomCommandIds.Move,
        RoomCommandIds.Transform,
        RoomCommandIds.Merge,
        RoomCommandIds.Split,
        RoomCommandIds.Crop,
        RoomCommandIds.CreateAdjoining,
        RoomCommandIds.SetFlag,
        RoomCommandIds.Rename,

        // Sectors.
        SectorCommandIds.Get,
        SectorCommandIds.SetKind,
        SectorCommandIds.SetFlag,
        SectorCommandIds.SetDiagonal,
        SectorCommandIds.ToggleForceFloorSolid,

        // Geometry.
        SectorCommandIds.Raise,
        SectorCommandIds.Randomize,
        SectorCommandIds.Realign,
        SectorCommandIds.ConvertToQuads,
        SectorCommandIds.Smooth,
        SectorCommandIds.Average,
        SectorCommandIds.FlipSplit,
        SectorCommandIds.GridWalls,
        SectorCommandIds.Flatten,
        SectorCommandIds.Reset,
        SectorCommandIds.AddPortal,

        // Objects.
        ObjectsCommandIds.List,
        ObjectsCommandIds.Get,
        ObjectsCommandIds.Rotate,
        ObjectsCommandIds.Move,
        ObjectsCommandIds.MoveToRoom,
        ObjectsCommandIds.Rename,
        ObjectsCommandIds.Add,
        ObjectsCommandIds.AddGhostBlocks,
        ObjectsCommandIds.MoveLara,
        ObjectsCommandIds.AssignScriptId,
        ObjectsCommandIds.GenerateLuaNames,
        ObjectsCommandIds.SplitSectorObject,
        ObjectsCommandIds.Delete,
        ObjectsCommandIds.ColorStaticMeshes,

        // Texturing.
        TexturingCommandIds.Preview,
        TexturingCommandIds.Sheet,
        TexturingCommandIds.Apply,
        TexturingCommandIds.ApplyFaces,
        TexturingCommandIds.Clear,
        TexturingCommandIds.CopyRoom,
        TexturingCommandIds.Load,
        TexturingCommandIds.Remove,
        TexturingCommandIds.AddAnimatedSet,
        TexturingCommandIds.EditAnimatedSet,
        TexturingCommandIds.RemoveAnimatedSet
    ];

    /// <summary>Creates the rule.</summary>
    /// <returns>The rule.</returns>
    public static AgentAllowRule Create()
        => new(CommandIds);
}
