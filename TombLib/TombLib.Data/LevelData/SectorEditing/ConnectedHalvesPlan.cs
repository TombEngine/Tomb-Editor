#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorEditing;

/// <summary>
/// The plan of a raise of the whole floor or ceiling of a selection for its diagonally split sectors: which halves follow the sectors around them, so that a
/// raised area does not tear along the diagonal steps and diagonal walls in it. A sector the plan does not name moves as a raise of that sector alone moves it.
/// </summary>
/// <remarks>
/// <para>
/// The rule is local: a half of a split sector is <i>connected</i> when, across at least one of its two outer (cardinal) edges, the neighbour is in the selection,
/// its facing edge is open floor (open ceiling) and not wall, and the two edges have the same heights at both corners. The heights are read per half
/// (<see cref="SectorSurface.GetEdgeHeight"/>), so a step half is read at its apex, or at its own heights while it is detached. Both halves connected move the
/// whole surface, so the step between them is kept; the step half alone moves only the step half. The main half alone and no half connected leave the
/// sector to the raise of one sector, which moves the main half.
/// </para>
/// <para>
/// Moving the step half alone never takes it past the main half: when it would rise above the main half of a floor (sink below that of a ceiling) at a
/// diagonal corner, the whole surface moves instead. The solid half of a diagonal wall is never open, so only the open half of a diagonal wall can connect;
/// it then moves alone, whatever the height of the solid half.
/// </para>
/// <para>
/// A neighbour outside the selection never counts, since it does not move, and neither does a neighbour with a wall portal: the sector across a portal belongs
/// to another room. A neighbour that the selection holds as one half counts only across the edges of that half, since only that half moves. A sector that the
/// selection holds as one half is moved as that half and is not planned. A selection of one sector is not planned: there the raise edits that sector on
/// purpose, and the key for the other diagonal half moves the other half.
/// </para>
/// <para>The plan reads the room once, before any sector moves, so the order of the edits does not change it.</para>
/// </remarks>
public sealed class ConnectedHalvesPlan
{
    private static readonly Direction[] s_sides = [Direction.PositiveZ, Direction.PositiveX, Direction.NegativeZ, Direction.NegativeX];

    private readonly Dictionary<VectorInt2, ConnectedHalfMove> _moves;

    private ConnectedHalvesPlan(Dictionary<VectorInt2, ConnectedHalfMove> moves)
        => _moves = moves;

    /// <summary>Gets the plan that names no sector: every sector moves as a raise of that sector alone moves it.</summary>
    public static ConnectedHalvesPlan None { get; } = new([]);

    /// <summary>Gets the number of sectors that the plan moves by their connected halves.</summary>
    public int Count => _moves.Count;

    /// <summary>
    /// Plans a raise of the whole floor or ceiling of a selection.
    /// </summary>
    /// <param name="room">The room of the selection, before the raise.</param>
    /// <param name="region">The selection, in the coordinates of the room.</param>
    /// <param name="surface">The surface that the raise changes: <see cref="SectorVerticalPart.QA"/> (the floor) or <see cref="SectorVerticalPart.WS"/> (the ceiling).
    /// The extra splits have no diagonal halves and give <see cref="None"/>.</param>
    /// <param name="increment">The change, in world units; a positive change raises the surface.</param>
    /// <returns>The plan; <see cref="None"/> for a selection of one sector or fewer, and for a change of zero.</returns>
    public static ConnectedHalvesPlan Create(Room room, SectorRegion region, SectorVerticalPart surface, int increment)
    {
        if (surface is not (SectorVerticalPart.QA or SectorVerticalPart.WS) || increment == 0 || region.Count <= 1)
            return None;

        var moves = new Dictionary<VectorInt2, ConnectedHalfMove>();

        foreach (VectorInt2 position in region.SectorsWidened())
        {
            if (room.CoordinateInvalid(position.X, position.Y))
                continue;

            Sector sector = room.Sectors[position.X, position.Y];

            // A held half of the surface is already a target of the raise; only sectors held whole are planned.
            if (region.PartAt(position).HalfOn(sector, surface) is not null)
                continue;

            ConnectedHalfMove move = Plan(room, region, surface, position, increment);

            if (move != ConnectedHalfMove.PerSector)
                moves.Add(position, move);
        }

        return moves.Count == 0 ? None : new ConnectedHalvesPlan(moves);
    }

    /// <summary>Gets what the raise does with a sector.</summary>
    /// <param name="x">The X of the sector in the room.</param>
    /// <param name="z">The Z of the sector in the room.</param>
    /// <returns>The move; <see cref="ConnectedHalfMove.PerSector"/> for a sector the plan does not name.</returns>
    public ConnectedHalfMove MoveOf(int x, int z)
        => _moves.GetValueOrDefault(new VectorInt2(x, z), ConnectedHalfMove.PerSector);

    /// <summary>
    /// Moves a surface of a sector by a move of a plan. The caller fixes the heights afterwards (<see cref="Sector.FixHeights"/>).
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="surface">The surface: <see cref="SectorVerticalPart.QA"/> or <see cref="SectorVerticalPart.WS"/>.</param>
    /// <param name="move">The move.</param>
    /// <param name="increment">The change, in world units; a positive change raises the surface.</param>
    /// <returns>
    /// <see langword="false"/> when the move leaves the sector to the raise of one sector: <see cref="ConnectedHalfMove.PerSector"/>, and the step half of a surface
    /// that has no diagonal split (the sector across a wall portal can differ from the planned one).
    /// </returns>
    public static bool Apply(Sector sector, SectorVerticalPart surface, ConnectedHalfMove move, int increment)
    {
        ref SectorSurface target = ref surface == SectorVerticalPart.QA ? ref sector.Floor : ref sector.Ceiling;

        switch (move)
        {
            case ConnectedHalfMove.WholeSurface:
                target.Offset(increment);
                return true;

            case ConnectedHalfMove.StepHalf when target.DiagonalSplit != DiagonalSplit.None:
                MoveStepHalf(ref target, increment);
                return true;

            default:
                return false;
        }
    }

    private static ConnectedHalfMove Plan(Room room, SectorRegion region, SectorVerticalPart surface, VectorInt2 position, int increment)
    {
        Sector sector = room.Sectors[position.X, position.Y];
        SectorSurface own = SurfaceOf(sector, surface);

        if (own.DiagonalSplit == DiagonalSplit.None || sector.Type == SectorType.BorderWall)
            return ConnectedHalfMove.PerSector;

        bool mainConnected = false;
        bool stepConnected = false;

        foreach (Direction side in s_sides)
        {
            if (!IsConnected(room, region, surface, position, side))
                continue;

            if (own.HalfOf(side) == SurfaceHalf.Main)
                mainConnected = true;
            else
                stepConnected = true;
        }

        if (!stepConnected)
            return ConnectedHalfMove.PerSector;

        if (mainConnected)
            return ConnectedHalfMove.WholeSurface;

        // The solid half of a diagonal wall is no step for the open half to stay on its side of.
        if (sector.Type == SectorType.Wall)
            return ConnectedHalfMove.StepHalf;

        return StepHalfPassesMainHalf(own, surface == SectorVerticalPart.QA, increment) ? ConnectedHalfMove.WholeSurface : ConnectedHalfMove.StepHalf;
    }

    // Whether the edge of a sector on one side and the facing edge of its neighbour are open, move together and meet at the same heights.
    private static bool IsConnected(Room room, SectorRegion region, SectorVerticalPart surface, VectorInt2 position, Direction side)
    {
        Sector sector = room.Sectors[position.X, position.Y];
        VectorInt2 neighbourPosition = position + Offset(side);

        if (room.CoordinateInvalid(neighbourPosition.X, neighbourPosition.Y) || !region.Contains(neighbourPosition))
            return false;

        Sector neighbour = room.Sectors[neighbourPosition.X, neighbourPosition.Y];
        Direction facing = Opposite(side);

        if (neighbour.WallPortal is not null || !IsOpen(sector, surface, side) || !IsOpen(neighbour, surface, facing))
            return false;

        SectorSurface own = SurfaceOf(sector, surface);
        SectorSurface other = SurfaceOf(neighbour, surface);

        // A neighbour held as one half moves only that half.
        if (region.PartAt(neighbourPosition).HalfOn(neighbour, surface) is { } heldHalf && other.HalfOf(facing) != heldHalf)
            return false;

        (SectorEdge first, SectorEdge second) = EdgeCorners(side);

        return own.GetEdgeHeight(side, first) == other.GetEdgeHeight(facing, AcrossEdge(first, side))
            && own.GetEdgeHeight(side, second) == other.GetEdgeHeight(facing, AcrossEdge(second, side));
    }

    // Whether an edge of a surface is open floor or ceiling: no full wall, and not the solid half of a diagonal wall.
    private static bool IsOpen(Sector sector, SectorVerticalPart surface, Direction side)
    {
        SectorSurface target = SurfaceOf(sector, surface);

        return sector.Type switch
        {
            SectorType.Floor => true,
            SectorType.Wall => target.DiagonalSplit != DiagonalSplit.None && target.HalfOf(side) == SurfaceHalf.Step,
            _ => false
        };
    }

    // Whether moving the step half alone would take it past the main half at a diagonal corner: above it on a floor, below it on a ceiling.
    private static bool StepHalfPassesMainHalf(SectorSurface surface, bool isFloor, int increment)
    {
        if (isFloor ? increment < 0 : increment > 0)
            return false;

        (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = surface.DiagonalSplit.GetDiagonalCorners();

        return StepPassesMainAt(surface, atLowXEnd, isFloor, increment)
            || StepPassesMainAt(surface, atHighXEnd, isFloor, increment);
    }

    private static bool StepPassesMainAt(SectorSurface surface, SectorEdge corner, bool isFloor, int increment)
    {
        int step = surface.GetHeight(corner, SurfaceHalf.Step) + increment;
        int main = surface.GetHeight(corner, SurfaceHalf.Main);

        return isFloor ? step > main : step < main;
    }

    // The apex and, while the step half is detached, its own heights at the diagonal corners.
    private static void MoveStepHalf(ref SectorSurface surface, int increment)
    {
        SectorEdge apex = surface.DiagonalSplit.GetApex();

        if (surface.StepHalfDetached)
        {
            (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
            surface.SetStepDiagonal(atLowXEnd + increment, atHighXEnd + increment);
        }

        surface.SetHeight(apex, surface.GetHeight(apex) + increment);
    }

    private static SectorSurface SurfaceOf(Sector sector, SectorVerticalPart surface)
        => surface == SectorVerticalPart.QA ? sector.Floor : sector.Ceiling;

    private static VectorInt2 Offset(Direction side) => side switch
    {
        Direction.PositiveZ => new VectorInt2(0, 1),
        Direction.PositiveX => new VectorInt2(1, 0),
        Direction.NegativeZ => new VectorInt2(0, -1),
        _ => new VectorInt2(-1, 0)
    };

    private static Direction Opposite(Direction side) => side switch
    {
        Direction.PositiveZ => Direction.NegativeZ,
        Direction.PositiveX => Direction.NegativeX,
        Direction.NegativeZ => Direction.PositiveZ,
        _ => Direction.PositiveX
    };

    private static (SectorEdge First, SectorEdge Second) EdgeCorners(Direction side) => side switch
    {
        Direction.PositiveZ => (SectorEdge.XnZp, SectorEdge.XpZp),
        Direction.PositiveX => (SectorEdge.XpZp, SectorEdge.XpZn),
        Direction.NegativeZ => (SectorEdge.XpZn, SectorEdge.XnZn),
        _ => (SectorEdge.XnZn, SectorEdge.XnZp)
    };

    // The same point of the grid as a corner of the neighbour across the edge: the corner mirrored over that edge.
    private static SectorEdge AcrossEdge(SectorEdge corner, Direction side) => (side, corner) switch
    {
        (Direction.PositiveZ or Direction.NegativeZ, SectorEdge.XnZp) => SectorEdge.XnZn,
        (Direction.PositiveZ or Direction.NegativeZ, SectorEdge.XpZp) => SectorEdge.XpZn,
        (Direction.PositiveZ or Direction.NegativeZ, SectorEdge.XpZn) => SectorEdge.XpZp,
        (Direction.PositiveZ or Direction.NegativeZ, _) => SectorEdge.XnZp,
        (_, SectorEdge.XnZp) => SectorEdge.XpZp,
        (_, SectorEdge.XpZp) => SectorEdge.XnZp,
        (_, SectorEdge.XpZn) => SectorEdge.XnZn,
        _ => SectorEdge.XpZn
    };
}
