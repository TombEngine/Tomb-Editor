using System;
using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;

namespace TombEditor.SectorEditing;

/// <summary>
/// Raises or lowers a surface of the sectors of a region: the keys of the raise and lower commands, the drag tool and the brushes of the 3D view. It changes the sectors only; the caller records
/// the undo step of <see cref="RoomsTouched"/> first and rebuilds the geometry through the callback that it passes.
/// </summary>
public static class SectorRegionRaise
{
    private enum SmoothGeometryEditingType
    {
        None,
        Floor,
        Wall,
        Any
    }

    /// <summary>
    /// Gets the rooms whose geometry a raise of a region can change, for its undo step: with smoothing the room and every room it has a portal to, otherwise the room and the rooms that the
    /// portals of the area lead to.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The bounds of the region.</param>
    /// <param name="smooth">Whether the raise smooths the edges into the sectors around.</param>
    /// <returns>The rooms.</returns>
    public static IEnumerable<Room> RoomsTouched(Room room, RectangleInt2 area, bool smooth)
    {
        if (smooth)
            return room.AndAdjoiningRooms;

        HashSet<Room> affectedRooms = room.GetAdjoiningRoomsFromArea(area);
        affectedRooms.Add(room);

        return affectedRooms;
    }

    /// <summary>
    /// Raises or lowers a surface of the sectors of a region. A smooth edit also moves the corners of the sectors around the region that the region touches. On a whole rectangle an
    /// edge or corner arrow of a smooth edit leaves the side where the arrow starts in place; a region of another shape always moves whole.
    /// </summary>
    /// <remarks>
    /// The key picks the half of a split floor or ceiling and the arrow the corners of that half (<see cref="SectorArrowEdit"/>): <paramref name="oppositeDiagonalCorner"/> moves the step
    /// half of a sector held whole, and a sector that the region holds as one diagonal half of the edited surface moves that half, or with <paramref name="oppositeDiagonalCorner"/> the
    /// other one (<see cref="SectorHalf.RaisesDiagonalStep"/>). Smoothing takes the whole sector. With <paramref name="grabbedFace"/> the flag names the triangle that a drag grabbed
    /// instead: it moves that triangle of the sectors held whole, and a half moves itself (<see cref="SectorHalf.DragRaisesDiagonalStep"/>).
    /// <para>
    /// An edge, corner or diagonal arrow of the raise keys and of a drag leaves the diagonal steps of a region of several whole sectors in their shape
    /// (<see cref="SectorArrowEdit.KeepsSteps"/>).
    /// </para>
    /// <para>
    /// With <paramref name="raiseConnectedHalves"/>, a raise of the whole floor or ceiling of more than one sector without smoothing and without the other diagonal half (or the step
    /// triangle grabbed by a drag) also moves the halves of the split sectors held whole that meet the sectors around them (<see cref="ConnectedHalvesPlan"/>), so the area does not tear
    /// along its diagonal steps and diagonal walls.
    /// </para>
    /// </remarks>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="increment">The change, in world units; negative lowers.</param>
    /// <param name="smooth">Whether to smooth the edges into the sectors around.</param>
    /// <param name="oppositeDiagonalCorner">Whether to move the other diagonal half.</param>
    /// <param name="autoSwitchDiagonals">Whether a step that turns round switches its diagonal, as the drag tool does.</param>
    /// <param name="autoUpdateThroughPortal">Whether a sector seen through a floor or ceiling portal moves with the sector of the room.</param>
    /// <param name="grabbedFace">Whether <paramref name="oppositeDiagonalCorner"/> names the triangle that a drag grabbed.</param>
    /// <param name="raiseConnectedHalves">Whether a raise of the whole face also moves the connected halves of split sectors.</param>
    /// <param name="rebuild">Rebuilds the geometry of an area of a room: of each sector of another room that moved through a portal, then of the region.</param>
    public static void Apply(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, int increment, bool smooth, bool oppositeDiagonalCorner, bool autoSwitchDiagonals,
        bool autoUpdateThroughPortal, bool grabbedFace, bool raiseConnectedHalves, Action<Room, RectangleInt2> rebuild)
    {
        RectangleInt2 area = region.Bounds;
        bool raisesWholeFace = !smooth && arrow == ArrowType.EntireFace;

        // The keys for the other diagonal half name the steps themselves.
        bool keepsSteps = SectorArrowEdit.KeepsSteps(region) && (grabbedFace || !oppositeDiagonalCorner);

        // Planned before any sector moves, so the plan reads the room as it was.
        ConnectedHalvesPlan connectedHalves = raiseConnectedHalves && raisesWholeFace && !oppositeDiagonalCorner
            ? ConnectedHalvesPlan.Create(room, region, vertical, increment)
            : ConnectedHalvesPlan.None;

        if (smooth)
        {
            arrow = SectorArrowEdit.ForWholeSectors(arrow);

            // Scan selection and decide if the selected zone is wall-only, floor-only, or both.
            // It's needed to force smoothing function to edit either only wall sections or floor sections,
            // in case user wants to smoothly edit only wall splits or actual floor height.

            SmoothGeometryEditingType smoothEditingType = SmoothGeometryEditingType.None;

            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    if (!region.Contains(x, z))
                        continue;

                    if (smoothEditingType != SmoothGeometryEditingType.Wall && room.Sectors[x, z].Type == SectorType.Floor)
                        smoothEditingType = SmoothGeometryEditingType.Floor;
                    else if (smoothEditingType != SmoothGeometryEditingType.Floor && room.Sectors[x, z].Type != SectorType.Floor)
                        smoothEditingType = SmoothGeometryEditingType.Wall;
                    else
                    {
                        smoothEditingType = SmoothGeometryEditingType.Any;
                        break;
                    }
                }
                if (smoothEditingType == SmoothGeometryEditingType.Any)
                    break;
            }

            void SmoothEdit(RoomSectorPair pair, SectorEdge edge)
            {
                if (pair.Sector is null)
                    return;

                if (vertical.IsOnFloor() && (pair.Sector.Floor.DiagonalSplit == DiagonalSplit.None || vertical.IsExtraFloorSplit()) ||
                    vertical.IsOnCeiling() && (pair.Sector.Ceiling.DiagonalSplit == DiagonalSplit.None || vertical.IsExtraCeilingSplit()))
                {
                    if (smoothEditingType == SmoothGeometryEditingType.Any ||
                       !pair.Sector.IsAnyWall && smoothEditingType == SmoothGeometryEditingType.Floor ||
                        pair.Sector.IsAnyWall && smoothEditingType == SmoothGeometryEditingType.Wall)
                    {
                        SectorHeights.ChangeCorner(pair.Room, pair.SectorPosition.X, pair.SectorPosition.Y, vertical, edge, increment);
                        pair.Sector.FixHeights(vertical);
                    }
                }
            }

            if (!region.IsWholeRectangle)
            {
                // A shape has no sides for an arrow to trim: all of it moves, and so do the corners of the sectors around it that it touches.
                foreach (SectorCorner corner in SectorRegionRing.CornersAround(region))
                    SmoothEdit(room.GetSectorTryThroughPortal(corner.Sector), corner.Corner);
            }
            else
            {
                VectorInt2 startCoord = area.Start;
                bool[] corners = new bool[4] { true, true, true, true };

                // Adjust editing area to exclude the side on which the arrow starts
                // This is a superset of the behavior of the old editor to smooth edit a single edge or side.
                switch (arrow)
                {
                    case ArrowType.EdgeE:
                        area = new RectangleInt2(area.X0 + 1, area.Y0, area.X1, area.Y1);
                        break;
                    case ArrowType.EdgeN:
                        area = new RectangleInt2(area.X0, area.Y0 + 1, area.X1, area.Y1);
                        break;
                    case ArrowType.EdgeW:
                        area = new RectangleInt2(area.X0, area.Y0, area.X1 - 1, area.Y1);
                        break;
                    case ArrowType.EdgeS:
                        area = new RectangleInt2(area.X0, area.Y0, area.X1, area.Y1 - 1);
                        break;
                    case ArrowType.CornerNE:
                        area = new RectangleInt2(area.X0 + 1, area.Y0 + 1, area.X1, area.Y1);
                        break;
                    case ArrowType.CornerNW:
                        area = new RectangleInt2(area.X0, area.Y0 + 1, area.X1 - 1, area.Y1);
                        break;
                    case ArrowType.CornerSW:
                        area = new RectangleInt2(area.X0, area.Y0, area.X1 - 1, area.Y1 - 1);
                        break;
                    case ArrowType.CornerSE:
                        area = new RectangleInt2(area.X0 + 1, area.Y0, area.X1, area.Y1 - 1);
                        break;
                }

                var cornerSectors = new RoomSectorPair[4]
                {
                    room.GetSectorTryThroughPortal(area.X1 + 1, area.Y0 - 1),
                    room.GetSectorTryThroughPortal(area.X0 - 1, area.Y0 - 1),
                    room.GetSectorTryThroughPortal(area.X0 - 1, area.Y1 + 1),
                    room.GetSectorTryThroughPortal(area.X1 + 1, area.Y1 + 1)
                };

                // Unique case of editing single corner
                if (area.Width == -1 && area.Height == -1 && arrow > ArrowType.EdgeW)
                {
                    SectorEdge origin = SectorEdge.XnZn;
                    switch (arrow)
                    {
                        case ArrowType.CornerNE: origin = SectorEdge.XpZp; break;
                        case ArrowType.CornerNW: origin = SectorEdge.XnZp; break;
                        case ArrowType.CornerSE: origin = SectorEdge.XpZn; break;
                    }

                    // GetSectorTryThroughPortal can return an empty pair (outside the room, no portal), so
                    // guard the origin and every corner before reading heights. Corners default to true,
                    // hence the explicit reset when the origin itself is missing.
                    var originSector = room.GetSectorTryThroughPortal(startCoord);
                    if (originSector.Sector == null || originSector.Room == null)
                        Array.Fill(corners, false);
                    else
                    {
                        var originHeight = originSector.Sector.GetHeight(vertical, origin) + originSector.Room.Position.Y;

                        // A corner smooths only if it exists and sits at the same height as the edited corner.
                        bool CornerMatchesOriginHeight(RoomSectorPair corner, SectorEdge edge)
                        {
                            if (corner.Sector == null || corner.Room == null)
                                return false;

                            return originHeight == corner.Sector.GetHeight(vertical, edge) + corner.Room.Position.Y;
                        }

                        for (int i = 0; i < 4; i++)
                            corners[i] = CornerMatchesOriginHeight(cornerSectors[i], (SectorEdge)i);
                    }
                }

                // Smoothly change sectors on the corners
                if (corners[0]) SmoothEdit(cornerSectors[0], SectorEdge.XnZp);
                if (corners[1]) SmoothEdit(cornerSectors[1], SectorEdge.XpZp);
                if (corners[2]) SmoothEdit(cornerSectors[2], SectorEdge.XpZn);
                if (corners[3]) SmoothEdit(cornerSectors[3], SectorEdge.XnZn);

                // Smoothly change sectors on the sides
                for (int x = area.X0; x <= area.X1; x++)
                {
                    SmoothEdit(room.GetSectorTryThroughPortal(x, area.Y0 - 1), SectorEdge.XnZp);
                    SmoothEdit(room.GetSectorTryThroughPortal(x, area.Y0 - 1), SectorEdge.XpZp);

                    SmoothEdit(room.GetSectorTryThroughPortal(x, area.Y1 + 1), SectorEdge.XnZn);
                    SmoothEdit(room.GetSectorTryThroughPortal(x, area.Y1 + 1), SectorEdge.XpZn);
                }

                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    SmoothEdit(room.GetSectorTryThroughPortal(area.X0 - 1, z), SectorEdge.XpZp);
                    SmoothEdit(room.GetSectorTryThroughPortal(area.X0 - 1, z), SectorEdge.XpZn);

                    SmoothEdit(room.GetSectorTryThroughPortal(area.X1 + 1, z), SectorEdge.XnZp);
                    SmoothEdit(room.GetSectorTryThroughPortal(area.X1 + 1, z), SectorEdge.XnZn);
                }
            }

            arrow = ArrowType.EntireFace;
        }

        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                var targetSector = room.Sectors[x, z];
                var targetRoom = room;
                var targetPos = new VectorInt2(x, z);

                var lookupSector = room.GetSectorTryThroughPortal(x, z);
                SurfaceHalf half = DiagonalStepOf(targetSector, smooth ? SectorPart.Whole : region.PartAt(x, z), vertical, oppositeDiagonalCorner, grabbedFace) ? SurfaceHalf.Step : SurfaceHalf.Main;
                ConnectedHalfMove connectedMove = connectedHalves.MoveOf(x, z);

                EditSector:
                {
                    if (!ConnectedHalvesPlan.Apply(targetSector, vertical, connectedMove, increment)
                        && !(keepsSteps
                            ? SectorArrowEdit.ApplyKeepingSteps(targetRoom, targetPos.X, targetPos.Y, arrow, vertical, increment, half, autoSwitchDiagonals)
                            : SectorArrowEdit.Apply(targetRoom, targetPos.X, targetPos.Y, arrow, vertical, increment, half, autoSwitchDiagonals)))
                    {
                        continue;
                    }

                    targetSector.FixHeights(vertical);
                }

                if (autoUpdateThroughPortal && lookupSector.Sector != targetSector)
                {
                    targetSector = lookupSector.Sector;
                    targetRoom = lookupSector.Room;
                    targetPos = lookupSector.SectorPosition;
                    goto EditSector;
                }

                // FIXME: VERY SLOW CODE! Since we need to update geometry in adjoining sector through portal, and each sector may contain portal to different room,
                // we need to find a way to quickly update geometry in all possible adjoining rooms in area. Until then, this function is used on per-sector basis.

                if (lookupSector.Room != room)
                    rebuild(lookupSector.Room, new RectangleInt2(lookupSector.SectorPosition, lookupSector.SectorPosition));
            }

        rebuild(room, area);
    }

    // The diagonal step flag of one sector of an edit: the flag of a key, or the triangle that a drag grabbed.
    private static bool DiagonalStepOf(Sector sector, SectorPart part, SectorVerticalPart vertical, bool flag, bool grabbedFace)
        => grabbedFace ? SectorHalf.DragRaisesDiagonalStep(sector, part, vertical, flag) : SectorHalf.RaisesDiagonalStep(sector, part, vertical, flag);
}
