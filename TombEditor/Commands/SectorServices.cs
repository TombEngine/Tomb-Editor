#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands. Each core records the undo step, changes the sectors with the edits of <c>TombEditor.SectorEditing</c>, rebuilds the geometry and announces
/// the change; what it cannot do it refuses with a <see cref="CommandRefusedException"/>. The tools of the 3D view raise, lower and flip splits through <see cref="EditGeometry"/> and
/// <see cref="FlipSplitDirection"/>.
/// </summary>
/// <param name="session">The level session whose level the cores change.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="settings">Gives the options of the user.</param>
/// <param name="rebuild">Rebuilds the geometry of rooms.</param>
/// <param name="portals">Makes the portals.</param>
public sealed class SectorServices(LevelSession session, EditorUndoManager history, ILevelDocument document, ISettings settings, RoomRebuild rebuild, RoomPortals portals)
{
    /// <summary>The refusal of a portal over a corner of the room.</summary>
    public const string PortalCornerMessage = "You have selected one of the four room's corners.";

    /// <summary>The refusal of a portal that has no room to lead to.</summary>
    public const string PortalNoCandidatesMessage = "There are no possible room candidates for a portal.";

    /// <summary>Raises or lowers a surface of the sectors. When the user chose so, a raise of the whole face also moves the halves of split sectors that meet the sectors around them.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="amount">The height to add, in world units; negative lowers.</param>
    /// <param name="part">The surface.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonal">Whether to move the other diagonal half.</param>
    /// <param name="arrow">The corners of each sector to move.</param>
    /// <exception cref="CommandRefusedException">The arrow names no corner that would move.</exception>
    public void Raise(Room room, SectorRegion region, int amount, SectorVerticalPart part, bool smooth, bool oppositeDiagonal, ArrowType arrow)
    {
        if (!smooth && !SectorArrowEdit.NamesAnyCorner(room, region, arrow, part, oppositeDiagonal))
            throw new CommandRefusedException(NothingToMoveMessage(region, part, oppositeDiagonal), PopupType.Info);

        EditGeometry(room, region, arrow, part, amount, smooth, oppositeDiagonal, raiseConnectedHalves: settings.Get(ViewportSettings.RaiseConnectedDiagonalHalves));
    }

    /// <summary>Moves the corners of the sectors up or down by random steps.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="direction">Up or down.</param>
    /// <param name="sharp">Whether every corner moves on its own.</param>
    /// <param name="stepHeight">The size of one random step, in world units.</param>
    public void Randomize(Room room, SectorRegion region, SectorLayer layer, VerticalDirection direction, bool sharp, int stepHeight)
    {
        var random = new Random();
        float strength = ToStrength(direction);
        SectorVerticalPart part = ToPart(layer);

        if (sharp)
            EditRoomGeometry(room, region, () => SurfaceHeightEdits.SharpRandom(room, region, strength, part, random, stepHeight));
        else
            EditRoomGeometry(room, region, () => SurfaceHeightEdits.SmoothRandom(room, region, strength, part, random, stepHeight));
    }

    /// <summary>Moves the corners of the sectors to the nearest step height.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="stepHeight">The step height, in world units.</param>
    public void Realign(Room room, SectorRegion region, SectorLayer layer, int stepHeight)
        => EditRoomGeometry(room, region, () => SurfaceHeightEdits.RealignToStepHeight(room, region, ToPart(layer), stepHeight));

    /// <summary>Converts a surface of the sectors to quads.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="stepHeight">The step height, in world units.</param>
    public void ConvertToQuads(Room room, SectorRegion region, SectorLayer layer, int stepHeight)
        => EditRoomGeometry(room, region, () => SurfaceHeightEdits.ConvertToQuads(room, region, ToPart(layer), stepHeight));

    /// <summary>Smooths a surface of the sectors, which can change the adjoining rooms.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="stepHeight">The step height, in world units.</param>
    public void Smooth(Room room, SectorRegion region, SectorLayer layer, int stepHeight)
    {
        List<Room> touched = [.. SurfaceHeightEdits.SmoothingRooms(room, region.Bounds)];

        if (history.RecordGeometry(touched, () => SurfaceHeightEdits.SmoothArea(room, region, ToPart(layer), stepHeight)).Count > 0)
            rebuild.RebuildArea(room, region.Bounds);
    }

    /// <summary>Gives the sectors the average height of their corners.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="stepHeight">The step height, in world units.</param>
    public void Average(Room room, SectorRegion region, SectorLayer layer, int stepHeight)
        => EditRoomGeometry(room, region, () => SurfaceHeightEdits.Average(room, region, ToPart(layer), stepHeight));

    /// <summary>Flips the split direction of a surface of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    public void FlipSplit(Room room, SectorRegion region, SectorLayer layer)
        => FlipSplitDirection(room, region, ToPart(layer) != SectorVerticalPart.QA);

    /// <summary>Grids the walls of the sectors by the step height of the editor.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="fiveDivisions">Whether to divide in five instead of three.</param>
    /// <param name="squares">Whether to grid in squares.</param>
    public void GridWalls(Room room, SectorRegion region, bool fiveDivisions, bool squares)
    {
        int stepHeight = document.IncrementReference;

        if (squares)
            EditRoomGeometry(room, region, () => WallGrid.GridSquares(room, region, fiveDivisions, stepHeight));
        else
            EditRoomGeometry(room, region, () => WallGrid.Grid(room, region, fiveDivisions, stepHeight));
    }

    /// <summary>Flattens a surface of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="height">The height in the room, or <see langword="null"/> for its lowest corner (for the floor) or its highest one (for the ceiling).</param>
    public void Flatten(Room room, SectorRegion region, SectorLayer layer, int? height = null)
        => EditRoomGeometry(room, region, () => SurfaceHeightEdits.Flatten(room, region, height, ToPart(layer) == SectorVerticalPart.WS, false));

    /// <summary>Resets the geometry of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public void Reset(Room room, SectorRegion region)
    {
        EditRoomGeometry(room, region, () =>
        {
            SurfaceHeightEdits.Flatten(room, region, null, false, true);
            SurfaceHeightEdits.Flatten(room, region, null, true, true);
        });
    }

    /// <summary>Detaches the diagonal halves of a surface of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <param name="stepCorner">The corner of the triangle that becomes the step half of a surface with no split, or <see langword="null"/> to detach no such surface.</param>
    /// <exception cref="CommandRefusedException">No sector has halves that can be detached.</exception>
    public void DetachHalves(Room room, SectorRegion region, SectorLayer layer, SectorEdge? stepCorner)
    {
        SectorVerticalPart surface = ToPart(layer);

        EditHalves(room, region, sector => DiagonalHalves.CanDetach(sector, surface), sector => DiagonalHalves.Detach(sector, surface, stepCorner),
            $"No sector of the area has a {(surface == SectorVerticalPart.QA ? "floor" : "ceiling")} whose halves can be detached: they are detached already, or the sectors are walls, or a surface with no split has a portal.");
    }

    /// <summary>Joins the detached diagonal halves of a surface of the sectors again.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="layer">The surface.</param>
    /// <exception cref="CommandRefusedException">No sector has detached halves.</exception>
    public void JoinHalves(Room room, SectorRegion region, SectorLayer layer)
    {
        SectorVerticalPart surface = ToPart(layer);

        EditHalves(room, region, sector => DiagonalHalves.CanJoin(sector, surface), sector => DiagonalHalves.Join(sector, surface),
            $"No sector of the area has a {(surface == SectorVerticalPart.QA ? "floor" : "ceiling")} with detached halves to join.");
    }

    /// <summary>Adds a portal over a rectangle of sectors, and resets the selection and the tool action of the user.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors that the portal covers.</param>
    /// <param name="destination">The room that the portal leads to, or <see langword="null"/> for the only room that can be connected.</param>
    /// <exception cref="CommandRefusedException">The sectors hold a corner of the room, or no single room can be connected.</exception>
    public void AddPortal(Room room, RectangleInt2 area, Room? destination)
    {
        if (room.CornerSelected(area))
            throw new CommandRefusedException(PortalCornerMessage, PopupType.Error);

        List<Tuple<PortalDirection, Room>> candidates = PortalCandidates.Find(session.Level, room, area);

        if (destination is not null)
            candidates.RemoveAll(candidate => candidate.Item2 != destination);

        if (candidates.Count != 1)
            throw new CommandRefusedException(PortalNoCandidatesMessage, PopupType.Error);

        portals.Create(room, area, candidates[0].Item1, candidates[0].Item2);
    }

    /// <summary>Sets the sectors to a floor, a ceiling or a wall.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="kind">What they are set to.</param>
    public void SetKind(Room room, SectorRegion region, SectorKind kind)
    {
        bool changed = kind switch
        {
            SectorKind.Floor => EditRoomGeometry(room, region, () => SectorShapeEdits.SetSurface(room, region, false, wholeWalls: true)),
            SectorKind.Ceiling => EditRoomGeometry(room, region, () => SectorShapeEdits.SetSurface(room, region, true, wholeWalls: true)),
            SectorKind.Wall => EditRoomGeometry(room, region, () => SectorShapeEdits.SetWall(room, region)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };

        if (changed)
            document.AnnounceRoomSectorPropertiesChange(room);
    }

    /// <summary>Toggles a flag of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="sectorFlag">The flag.</param>
    /// <exception cref="CommandRefusedException">The game version does not have the flag.</exception>
    public void ToggleFlag(Room room, SectorRegion region, SectorFlag sectorFlag)
    {
        (SectorFlags flag, bool supported, string feature) = MapFlag(sectorFlag, session.Level.Settings.Engine.Sectors);

        if (!supported)
            throw new CommandRefusedException(feature + " is not supported in current game version.", PopupType.Info);

        bool probeThroughPortals = settings.Get(InterfaceSettings.ProbeAttributesThroughPortals);
        List<Room> rooms = SectorFlagEdits.RoomsOf(room, region, probeThroughPortals);

        if (history.RecordGeometry(rooms, () => SectorFlagEdits.Toggle(room, region, flag, probeThroughPortals, settings.Get(InterfaceSettings.SetAttributesAtOnce))).Count == 0)
            return;

        foreach (Room changed in rooms)
            document.AnnounceRoomSectorPropertiesChange(changed);
    }

    /// <summary>Sets or rotates a diagonal step or wall of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="target">The diagonal step.</param>
    public void SetDiagonal(Room room, SectorRegion region, DiagonalTarget target)
    {
        switch (target)
        {
            case DiagonalTarget.FloorStep:
            case DiagonalTarget.CeilingStep:
                EditRoomGeometry(room, region, () => SectorShapeEdits.SetDiagonalSplit(room, region, target == DiagonalTarget.CeilingStep));
                break;

            case DiagonalTarget.Wall:
                if (EditRoomGeometry(room, region, () => SectorShapeEdits.SetDiagonalWall(room, region)))
                    document.AnnounceRoomSectorPropertiesChange(room);

                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(target), target, null);
        }
    }

    /// <summary>Toggles the forced solid floor of the sectors.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public void ToggleForceFloorSolid(Room room, SectorRegion region)
    {
        if (!EditRoomGeometry(room, region, () => SectorFlagEdits.ToggleForceFloorSolid(room, region)))
            return;

        document.AnnounceRoomGeometryChange(room);
        document.AnnounceRoomSectorPropertiesChange(room);
    }

    /// <summary>
    /// Raises or lowers a surface of the sectors of a region (<see cref="SectorRegionRaise.Apply"/>) as one geometry undo step of the rooms that it can change, and rebuilds the geometry.
    /// <see cref="Raise"/> runs it, and so do the drag tool and the brushes of the 3D view, which record their own undo step when the drag starts.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonalCorner">Whether to move the other diagonal half.</param>
    /// <param name="autoSwitchDiagonals">Whether a step that turns round switches its diagonal, as the drag tool does.</param>
    /// <param name="autoUpdateThroughPortal">Whether a sector seen through a floor or ceiling portal moves with the sector of the room.</param>
    /// <param name="disableUndo">Whether to record no undo step.</param>
    /// <param name="grabbedFace">Whether <paramref name="oppositeDiagonalCorner"/> names the triangle that a drag grabbed.</param>
    /// <param name="raiseConnectedHalves">Whether a raise of the whole face also moves the connected halves of split sectors.</param>
    public void EditGeometry(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, int increment, bool smooth, bool oppositeDiagonalCorner = false, bool autoSwitchDiagonals = false,
        bool autoUpdateThroughPortal = true, bool disableUndo = false, bool grabbedFace = false, bool raiseConnectedHalves = false)
    {
        if (disableUndo)
        {
            Apply(rebuild.RebuildArea);
            return;
        }

        // The rebuild marks the level as changed, so it waits until it is known that something changed.
        var changedAreas = new List<(Room Room, RectangleInt2 Area)>();

        if (history.RecordGeometry([.. SectorRegionRaise.RoomsTouched(room, region.Bounds, smooth)], () => Apply((changed, area) => changedAreas.Add((changed, area)))).Count > 0)
        {
            foreach ((Room changed, RectangleInt2 area) in changedAreas)
                rebuild.RebuildArea(changed, area);
        }

        void Apply(Action<Room, RectangleInt2> areaChanged)
            => SectorRegionRaise.Apply(room, region, arrow, vertical, increment, smooth, oppositeDiagonalCorner, autoSwitchDiagonals, autoUpdateThroughPortal, grabbedFace,
                raiseConnectedHalves, areaChanged);
    }

    /// <summary>
    /// Turns the split diagonal of the floor or the ceiling of the sectors of a region (<see cref="SectorShapeEdits.FlipSplit"/>) as one geometry undo step, and rebuilds the geometry.
    /// <see cref="FlipSplit"/> runs it, and so does a click of the 3D view on a split.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="ceiling">Whether to turn the ceiling instead of the floor.</param>
    public void FlipSplitDirection(Room room, SectorRegion region, bool ceiling)
        => EditRoomGeometry(room, region, () => SectorShapeEdits.FlipSplit(room, region, ceiling));

    // One geometry undo step of the room, the edit of its sectors, and the rebuild of the geometry of the bounds of the region. An edit that changes nothing does none of it and answers false.
    private bool EditRoomGeometry(Room room, SectorRegion region, Action edit)
    {
        if (history.RecordGeometry([room], edit).Count == 0)
            return false;

        rebuild.RebuildArea(room, region.Bounds);
        return true;
    }

    // The flag of the sector that a SectorFlag stands for, and whether the game version has it.
    private static (SectorFlags Flag, bool Supported, string Feature) MapFlag(SectorFlag flag, SectorRules rules)
        => flag switch
        {
            SectorFlag.Box => (SectorFlags.Box, true, string.Empty),
            SectorFlag.Death => (SectorFlags.DeathFire, true, string.Empty),
            SectorFlag.Monkeyswing => (SectorFlags.Monkey, rules.HasMonkeySwing, "Monkeyswing"),
            SectorFlag.ClimbNorth => (SectorFlags.ClimbPositiveZ, rules.HasClimbing, "Climbing"),
            SectorFlag.ClimbEast => (SectorFlags.ClimbPositiveX, rules.HasClimbing, "Climbing"),
            SectorFlag.ClimbSouth => (SectorFlags.ClimbNegativeZ, rules.HasClimbing, "Climbing"),
            SectorFlag.ClimbWest => (SectorFlags.ClimbNegativeX, rules.HasClimbing, "Climbing"),
            SectorFlag.NotWalkable => (SectorFlags.NotWalkableFloor, true, string.Empty),
            SectorFlag.Beetle => (SectorFlags.Beetle, rules.HasBeetle, "This flag"),
            SectorFlag.TriggerTriggerer => (SectorFlags.TriggerTriggerer, rules.HasTriggerTriggerer, "This flag"),
            _ => throw new ArgumentOutOfRangeException(nameof(flag), flag, null)
        };

    private static SectorVerticalPart ToPart(SectorLayer surface)
    {
        return surface switch
        {
            SectorLayer.Floor => SectorVerticalPart.QA,
            SectorLayer.Ceiling => SectorVerticalPart.WS,
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, null)
        };
    }

    private static float ToStrength(VerticalDirection direction)
    {
        return direction switch
        {
            VerticalDirection.Up => 1.0f,
            VerticalDirection.Down => -1.0f,
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };
    }

    // Detaches or joins the halves of the sectors of a region as one geometry undo step. A run that would change nothing is refused before anything is recorded: the sectors are read as
    // they are, portals included, so the check and the edit agree.
    private void EditHalves(Room room, SectorRegion region, Func<Sector, bool> canEdit, Action<Sector> edit, string refusal)
    {
        List<VectorInt2> sectors = [.. region.SectorsWidened().Where(position => canEdit(room.Sectors[position.X, position.Y]))];

        if (sectors.Count == 0)
            throw new CommandRefusedException(refusal, PopupType.Info);

        EditRoomGeometry(room, region, () =>
        {
            foreach (VectorInt2 position in sectors)
                edit(room.Sectors[position.X, position.Y]);
        });
    }

    // Why a raise by an edge, corner or diagonal arrow moves nothing: on every sector the arrow names only corners of the half that the raise does not move, or the steps of an area
    // keep their shape. The keys for the diagonal step give the opposite diagonal.
    private static string NothingToMoveMessage(SectorRegion region, SectorVerticalPart part, bool oppositeDiagonal)
    {
        bool floor = part == SectorVerticalPart.QA;

        if (oppositeDiagonal)
        {
            return floor
                ? "The arrow names no corner of a step half of the floor here. Move the main halves with the keys that raise and lower the floor, or choose another arrow."
                : "The arrow names no corner of a step half of the ceiling here. Move the main halves with the keys that raise and lower the ceiling, or choose another arrow.";
        }

        if (SectorArrowEdit.KeepsSteps(region))
            return "Diagonal steps keep their shape while several sectors are moved by an edge or a corner. Select one step, or one of its halves, to shape it.";

        return floor
            ? "The arrow names only corners of the step halves of the floor here. Move them with the keys of the floor diagonal step, or choose another arrow."
            : "The arrow names only corners of the step halves of the ceiling here. Move them with the keys of the ceiling diagonal step, or choose another arrow.";
    }
}
