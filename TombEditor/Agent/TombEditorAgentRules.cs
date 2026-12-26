#nullable enable

using System.Collections.Generic;
using TombEditor.Commands;
using TombEditor.Commands.AgentSession;
using TombEditor.Commands.Blueprints;
using TombEditor.Commands.Building;
using TombEditor.Commands.Cameras;
using TombEditor.Commands.EnemyPathfinding;
using TombEditor.Commands.FlipMaps;
using TombEditor.Commands.ImportedGeometries;
using TombEditor.Commands.LevelBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.LevelGuide;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.LevelSetup;
using TombEditor.Commands.LevelStyle;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Playability;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.TextViews;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.Triggers;
using TombEditor.Commands.Volumes;

namespace TombEditor.Agent;

/// <summary>
/// Decides which commands of Tomb Editor an agent can reach through the agent bridge: explicit lists of ids, pinned by a test, so a new command never becomes reachable by accident.
/// </summary>
/// <remarks>
/// <para>
/// The list holds the cores of the command groups and the commands of the history and the view (below). The Queries read the level back: <c>level.summary</c>, <c>rooms.list</c>,
/// <c>rooms.get</c>, <c>sectors.get</c>, <c>objects.list</c>, <c>objects.get</c>, <c>objects.get-lua-properties</c>, <c>placeables.list</c> (what the wads offer to place), <c>placeables.describe</c> (what these objects do), the lists <c>portals.list</c>, <c>triggers.list</c>, <c>lights.list</c>, <c>volumes.list</c>,
/// <c>eventSets.list</c> and <c>textures.list</c>, the text views <c>rooms.map</c> and <c>rooms.section</c>, the spatial queries <c>space.at</c>, <c>space.sector</c>,
/// <c>space.connection</c>, <c>space.route</c>, <c>space.jump</c> and <c>space.line-of-sight</c>, the movement and engine limits <c>rules.get</c>, what to take for which wish <c>rules.toolbox</c>, the level-building guide <c>rules.guide</c> (with the movement limits of the level filled in), the guide on its engine <c>rules.engine-guide</c>, the guide on triggers <c>rules.trigger-guide</c>, the guides on the design of levels <c>rules.design-guide</c>, the guide on playing a level on the side <c>rules.play-guide</c>, the check of the geometry for seams and cracks <c>seams.list</c>, the pictures of texture tiles <c>textures.preview</c> and <c>textures.sheet</c>, the footstep sounds and bump levels of texture squares <c>textures.get-tile-maps</c>, the
/// texturing assistant <c>textures.tiles</c> (how the tiles of a texture join) and <c>textures.check</c> (what breaks the texturing of rooms, with suggested fixes it never applies), what a trigger
/// can be (<c>triggers.options</c>), the lists <c>flipMaps.list</c>, <c>flybys.list</c> and <c>importedGeometry.list</c> with the level settings <c>levelSettings.get</c> and the sounds of the sound
/// catalogs <c>sounds.list</c>, the level checks
/// <c>level.check</c>, the play-through of the level from Lara's start <c>level.playability</c>, the proportions of the level beside those of a style <c>level.style</c> and the log of the last compile <c>level.compile-log</c>.
/// The Queries of the lighting assistant, <c>lights.levels</c> and <c>lights.check</c>, read the estimated light of rooms and the rooms that are too dark or flat.
/// The Queries of the enemy pathfinding data, <c>pathfinding.summary</c>, <c>pathfinding.map</c>, <c>pathfinding.sector</c> and <c>pathfinding.reach</c>, build the boxes and zones as the compiler would and read where each kind of enemy can walk.
/// The Actions change the rooms, the sectors, the geometry, the objects, the lights, the texturing of the faces, the level textures and the animated texture sets (loading and removing a level
/// texture, editing an animated set and setting the footstep sounds and bump levels of texture squares are undo steps of the level settings, like the other edits), the movement limits of the level (<c>rules.set-movement</c> and
/// <c>rules.reset-movement</c>, undo steps of the level settings too), whether agents make triangles in it (<c>rules.set-only-squares</c>, one too), the triggers, the volumes and the event sets, the flip rooms and their groups, the cameras,
/// the flyby cameras and the sinks, the imported geometry models and objects, the level settings with the wads and the sound catalogs (and <c>resources.reload</c>, which reads the wads, the sound
/// catalogs or the level textures again from their files and makes no undo step), the level files (<c>level.new</c>, <c>level.open</c>, <c>level.import</c> and <c>level.save</c>,
/// which take full paths and open no dialog; Auto asks about them, see <see cref="OffByDefault"/>), and the compile of the level into the game files (<c>level.compile</c>, and <c>level.play</c>, which starts the game too; Auto asks about both).
/// Every one of them takes its rooms, sectors and objects as arguments and never
/// reads what the user has selected. A Query
/// changes nothing and answers a fingerprint of what it read.
/// </para>
/// <para>
/// <b>The agent leaves the selection of the user alone.</b> The cores that the commands of the menu and the keys share run with a service that selects what they made or moved
/// (<c>selectResults</c>); the container hands the agent a service that does not. So <c>rooms.add</c>, <c>rooms.duplicate</c>, <c>rooms.create-adjoining</c>, <c>objects.add</c> and <c>objects.move-lara</c>
/// select nothing and answer the slot or address of what they made, <c>geometry.add-portal</c> neither resets the selection nor cancels the tool action of the user, and <c>rooms.transform</c> leaves the
/// selection and the camera as they are (a selected room that it transformed is swapped for its new room in the selection, and the camera stays). The exception is a fix-up that cannot be skipped: when the selection of the user holds a thing that the command removes or replaces, it would point at an
/// instance that is gone, so these commands move it and say so in their descriptions. The fix-ups are <c>rooms.delete</c>, <c>rooms.merge</c>, <c>rooms.split</c>, <c>rooms.crop</c>, <c>rooms.resize</c>,
/// <c>objects.delete</c>, <c>objects.split-sector-object</c> and <c>flipMaps.remove-room</c> (a selection on the removed, merged, split, cropped or resized room, object or sectors), <c>rooms.transform</c> (a selected room that was
/// transformed is replaced in the selection by its new room), and <c>rooms.build</c> (a selection of sectors in a room that it grew west or south moves with the sectors). <c>level.new</c>, <c>level.open</c> and <c>level.import</c> replace the whole level, so the selection and the view of the old level go with it. A test runs every listed Action through the agent path and pins
/// both facts; the commands of the history and the view have tests of their own.
/// </para>
/// <para>
/// <b>History.</b> Every step of an agent records the agent as its author. <c>edit.undo-own</c> takes back the newest steps of the agent and stops at the first step of the user, so an agent can
/// correct its own work and never undo the user's. <c>edit.undo</c> and <c>edit.redo</c> play the newest step whoever made it, so only Full control reaches them (<see cref="FullControlOnly"/>):
/// an agent that undid could take back the work of the user, and its next change would clear the redo list of the user. <c>edit.session-summary</c> is a Query of the history: it lists the steps
/// that agents made in the session, what each changed and whether it is still applied, for the user to review. <c>edit.history</c> is a Query as well: it lists what the user and the agents
/// did to the level since it was opened, with each save, so an agent can say what happened and why the level is unsaved.
/// </para>
/// <para>
/// <b>View.</b> <c>view.focus</c> moves the selection and the camera of the user to a room, an area or an object on purpose, so the user can follow what the agent does; it changes no level data.
/// <c>view.look</c> is a Query: it draws a picture of the level offscreen with a camera of its own, so it moves neither the view nor the selection of the user. <c>view.selection</c> is a Query
/// that reads what the user has selected, so an agent can act on what the user means by "this room"; the commands still take their rooms, sectors and objects as arguments.
/// <c>view.current</c> is a Query that reads what the user sees: the camera, and what is in the middle of the view and under the pointer.
/// </para>
/// <para>
/// Left out, with the reason:
/// </para>
/// <list type="bullet">
/// <item><description>Every Interactive command (the interactive ids of the menus, the toolbars and the keys). They open dialogs or act on the selection, and the library refuses them to an agent as well.</description></item>
/// <item><description><c>rooms.select-connected</c>, <c>rooms.select-where</c>, <c>rooms.select-by-tags</c> and <c>rooms.select-previous</c>. They change only what the user has selected, not the level, and the next menu command of the user acts on the selection.</description></item>
/// <item><description><c>rooms.switch-flip</c>. Despite its name it does not turn the flip map on or off and changes no data of the level: it only selects the flip room of a room (or the base room of a flip room) and answers its slot. It is a selection command like the four above, and an agent that wants the flip relation reads it from <c>rooms.list</c> or <c>rooms.get</c>.</description></item>
/// </list>
/// <para>
/// Every other core changes level data. A core whose size of a step can depend on the toolbar (<c>geometry.randomize</c>, <c>geometry.realign</c>, <c>geometry.convert-to-quads</c>, <c>geometry.smooth</c> and
/// <c>geometry.average</c>) takes an optional step height and uses 256 units, one click, without it; the commands of the user pass the step height of the toolbar. A run of <c>geometry.randomize</c>
/// without a seed cannot be repeated.
/// </para>
/// <para>
/// The building blocks (<c>build.corridor</c>, <c>build.connect-rooms</c>, <c>build.door</c>, <c>build.stairs</c>, <c>build.slope</c>, <c>build.pit</c> and
/// <c>build.ledge</c>) are Actions made of the editor operations of the low-level commands; each checks its arguments against the movement limits of Lara before it
/// changes anything, and each run is one undo step.
/// </para>
/// <para>
/// <c>lights.relight</c> and <c>view.focus</c> are the two recommended Actions that change no level data and make no undo step: <c>lights.relight</c> bakes the lighting of rooms that the
/// editor shows, as the Lighting mode does, and <c>view.focus</c> moves the view of the user. <c>resources.reload</c> makes no undo step either, and starts off (see <see cref="OffByDefault"/>).
/// </para>
/// </remarks>
public static class TombEditorAgentRules
{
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

        // Level files.
        LevelFileCommandIds.New,
        LevelFileCommandIds.Open,
        LevelFileCommandIds.Import,
        LevelFileCommandIds.Save,

        // Level build.
        LevelBuildCommandIds.Compile,
        LevelBuildCommandIds.CompileLog,
        LevelBuildCommandIds.Check,
        LevelBuildCommandIds.Play,
        PlayabilityCommandIds.Check,

        // Space.
        SpatialCommandIds.At,
        SpatialCommandIds.Sector,
        SpatialCommandIds.Connection,
        SpatialCommandIds.Route,
        SpatialCommandIds.Jump,
        SpatialCommandIds.LineOfSight,

        // Rules.
        RulesCommandIds.Get,
        RulesCommandIds.SetMovement,
        RulesCommandIds.ResetMovement,
        RulesCommandIds.SetOnlySquares,
        LevelGuideCommandIds.ReadToolbox,
        LevelGuideCommandIds.Read,
        LevelGuideCommandIds.ReadEngine,
        LevelGuideCommandIds.ReadTriggers,
        LevelGuideCommandIds.ReadDesign,
        LevelGuideCommandIds.ReadPlay,
        LevelStyleCommandIds.Measure,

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
        RoomCommandIds.Resize,
        RoomCommandIds.CreateAdjoining,
        RoomCommandIds.SetFlag,
        RoomCommandIds.Rename,
        RoomCommandIds.Edit,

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
        SectorCommandIds.DetachHalves,
        SectorCommandIds.JoinHalves,
        SectorCommandIds.GridWalls,
        SectorCommandIds.Flatten,
        SectorCommandIds.Reset,
        SectorCommandIds.AddPortal,
        SeamCommandIds.List,

        // Objects.
        ObjectsCommandIds.List,
        ObjectsCommandIds.Get,
        ObjectsCommandIds.GetLuaProperties,
        PlaceablesCommandIds.List,
        PlaceablesCommandIds.Describe,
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
        ObjectsCommandIds.Edit,
        ObjectsCommandIds.Duplicate,
        ObjectsCommandIds.Replace,
        ObjectsCommandIds.SetLuaProperties,

        // History and view.
        TombEditorUndoContributor.AgentUndoId,
        AgentSessionCommandIds.Summary,
        AgentSessionCommandIds.History,
        NavigationCommandIds.Focus,
        NavigationCommandIds.Selection,
        NavigationCommandIds.Current,
        NavigationCommandIds.Look,

        // Text views.
        TextViewCommandIds.Map,
        TextViewCommandIds.Section,

        // Enemy pathfinding.
        PathfindingCommandIds.Summary,
        PathfindingCommandIds.Map,
        PathfindingCommandIds.Sector,
        PathfindingCommandIds.Reach,

        // Texturing.
        TexturingCommandIds.Preview,
        TexturingCommandIds.Sheet,
        TexturingCommandIds.GetTileMaps,
        TexturingCommandIds.Apply,
        TexturingCommandIds.ApplyFaces,
        TexturingCommandIds.Clear,
        TexturingCommandIds.CopyRoom,
        TexturingCommandIds.Load,
        TexturingCommandIds.Remove,
        TexturingCommandIds.Replace,
        TexturingCommandIds.SetFootstep,
        TexturingCommandIds.SetBump,
        TexturingCommandIds.AddAnimatedSet,
        TexturingCommandIds.EditAnimatedSet,
        TexturingCommandIds.RemoveAnimatedSet,

        // Texturing assistant.
        TexturingAssistantCommandIds.Tiles,
        TexturingAssistantCommandIds.Check,

        // Lights.
        LightsCommandIds.Add,
        LightsCommandIds.Move,
        LightsCommandIds.Edit,
        LightsCommandIds.SetRoomAmbient,
        LightsCommandIds.SetRoomSun,
        LightsCommandIds.Relight,

        // Lighting assistant.
        LightingAssistantCommandIds.Levels,
        LightingAssistantCommandIds.Check,

        // Triggers.
        TriggersCommandIds.Options,
        TriggersCommandIds.Add,
        TriggersCommandIds.Edit,

        // Volumes and event sets.
        VolumesCommandIds.Add,
        VolumesCommandIds.Edit,
        VolumesCommandIds.AddEventSet,
        VolumesCommandIds.EditEventSet,
        VolumesCommandIds.RemoveEventSet,

        // Flip maps.
        FlipMapsCommandIds.List,
        FlipMapsCommandIds.AddRoom,
        FlipMapsCommandIds.RemoveRoom,
        FlipMapsCommandIds.SetGroup,

        // Cameras, flyby cameras and sinks.
        CamerasCommandIds.EditCamera,
        CamerasCommandIds.ListFlybys,
        CamerasCommandIds.AddFlyby,
        CamerasCommandIds.EditFlyby,
        CamerasCommandIds.EditSink,

        // Imported geometry.
        ImportedGeometryCommandIds.List,
        ImportedGeometryCommandIds.Load,
        ImportedGeometryCommandIds.Remove,
        ImportedGeometryCommandIds.Add,
        ImportedGeometryCommandIds.Edit,

        // Level settings, wads and sound catalogs.
        LevelSetupCommandIds.Get,
        LevelSetupCommandIds.Edit,
        LevelSetupCommandIds.AddWads,
        LevelSetupCommandIds.RemoveWad,
        LevelSetupCommandIds.AddSoundCatalog,
        LevelSetupCommandIds.RemoveSoundCatalog,
        LevelSetupCommandIds.ListSounds,
        LevelSetupCommandIds.ReloadResources,

        // Building blocks.
        BuildingCommandIds.Corridor,
        BuildingCommandIds.ConnectRooms,
        BuildingCommandIds.Door,
        BuildingCommandIds.Stairs,
        BuildingCommandIds.Slope,
        BuildingCommandIds.Pit,
        BuildingCommandIds.Ledge,

        // Blueprints.
        BlueprintCommandIds.Build
    ];

    /// <summary>
    /// Gets the ids of the listed actions that write files, cannot be undone, or reload the objects or the sounds of the level, so they start off until the user allows them. Every
    /// other listed command is recommended: the queries read only, and every other listed action is an undo step of the user, except <c>lights.relight</c> and <c>view.focus</c>,
    /// which change no level data.
    /// </summary>
    /// <remarks>
    /// <c>level.new</c>, <c>level.open</c> and <c>level.import</c> replace the level and end its undo history (they refuse while it has unsaved changes unless the agent says to drop them); <c>level.save</c>
    /// writes the files of the user, <c>level.compile</c> writes the game files, and <c>level.play</c> writes them and starts the game, which the agent cannot watch. <c>wads.add</c>, <c>wads.remove</c>, <c>soundCatalogs.add</c> and <c>soundCatalogs.remove</c> are undo
    /// steps, but they reload the objects or the sounds of the level, so a placed object or a selected sound can go missing; <c>resources.reload</c> reloads them too, from files that
    /// may have changed, and makes no undo step, since the content of a file before the reload is not part of the level. The compiles fill in what the level lacks (the default sound
    /// catalog and the sounds) as one undo step of the run. <c>levelSettings.edit</c> (the game version
    /// included), <c>textures.load</c> and <c>importedGeometry.load</c> stay recommended: they reload no objects or sounds, and one undo takes each back. Auto still asks about an edit of
    /// the settings that changes the game folder, the compiled level file or the game executable (<see cref="TombEditorAgentCallEffects"/>).
    /// </remarks>
    public static IReadOnlyList<string> OffByDefault { get; } =
    [
        LevelFileCommandIds.New,
        LevelFileCommandIds.Open,
        LevelFileCommandIds.Import,
        LevelFileCommandIds.Save,
        LevelSetupCommandIds.AddWads,
        LevelSetupCommandIds.RemoveWad,
        LevelSetupCommandIds.AddSoundCatalog,
        LevelSetupCommandIds.RemoveSoundCatalog,
        LevelSetupCommandIds.ReloadResources,
        LevelBuildCommandIds.Compile,
        LevelBuildCommandIds.Play
    ];

    /// <summary>
    /// Gets the ids of the listed actions whose effect no undo step takes back, so neither a batch nor a preview can hold one (<see cref="TombLib.Workbench.Commands.CommandHostOptions.CannotBeUndone"/>):
    /// the level files, the compile and the game, the reload of the resources from their files, and the commands that play the history itself.
    /// </summary>
    /// <remarks>
    /// <c>lights.relight</c> and <c>view.focus</c> make no undo step either, but they change no level data, so a batch that is taken back leaves the level as it was. A test runs every other
    /// listed action in a preview and compares the level before and after it.
    /// </remarks>
    public static IReadOnlyList<string> CannotBeUndone { get; } =
    [
        LevelFileCommandIds.New,
        LevelFileCommandIds.Open,
        LevelFileCommandIds.Import,
        LevelFileCommandIds.Save,
        LevelSetupCommandIds.ReloadResources,
        LevelBuildCommandIds.Compile,
        LevelBuildCommandIds.Play,
        TombEditorUndoContributor.AgentUndoId,
        TombEditorUndoContributor.UndoId,
        TombEditorUndoContributor.RedoId
    ];

    /// <summary>
    /// Gets the ids of the commands that only Full control reaches: undo and redo of any step, the user's included. In the other modes an agent does not see them, and the list of
    /// what Auto allows does not show them.
    /// </summary>
    public static IReadOnlyList<string> FullControlOnly { get; } =
    [
        TombEditorUndoContributor.UndoId,
        TombEditorUndoContributor.RedoId
    ];
}
