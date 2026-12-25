#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Portals;

/// <summary>
/// Finds the floors before a wall portal that one corner at the portal spoils: it stands so far off that Lara slides there or cannot pass, though the other three corners make a floor to walk
/// on, and the floor behind the portal does not follow it. An edit that moved the corner in one of the two rooms only leaves such a corner behind.
/// </summary>
/// <remarks>
/// A slope, a step, a ditch and a heap of rubble are left alone: they raise two corners of a sector or meet the floor of the other room.
/// </remarks>
public static class TornFloorCorners
{
    /// <summary>Finds the torn corners at a wall portal, on the side of its room.</summary>
    /// <param name="space">The open space of the level.</param>
    /// <param name="portal">The portal.</param>
    /// <returns>The sectors, in the coordinates of the room of the portal, each with the height by which its corner misses the floor of the other room, in world units.</returns>
    public static IEnumerable<(VectorInt2 Sector, float Gap)> At(LevelSpace space, PortalInstance portal)
    {
        if (InwardOf(portal.Direction) is not { } inward)
            yield break;

        Direction outward = LevelSpace.Opposite(inward);
        VectorInt2 step = LevelSpace.OffsetOf(inward);

        for (int z = portal.Area.Y0; z <= portal.Area.Y1; z++)
        {
            for (int x = portal.Area.X0; x <= portal.Area.X1; x++)
            {
                var sector = new VectorInt2(x + step.X, z + step.Y);

                if (portal.Room.CoordinateInvalid(sector) || space.CellOf(portal.Room, sector.X, sector.Y) is not { } before || before.Room != portal.Room
                    || space.Step(before, outward) is not { } behind || !IsPlainFloor(before) || !IsPlainFloor(behind))
                    continue;

                foreach ((float u, float v) in CornersAt(outward))
                {
                    if (GapAt(before, behind, outward, u, v) is { } gap)
                    {
                        yield return (sector, gap);
                        break;
                    }
                }
            }
        }
    }

    // By how much a corner at the portal stands off the floor of the other room, or null when it is not torn.
    private static float? GapAt(RoomCell before, RoomCell behind, Direction outward, float u, float v)
    {
        bool isAlongX = outward is Direction.PositiveX or Direction.NegativeX;

        // The other corner at the portal, and the corner that is next to this one on the side away from the portal.
        (float besideU, float besideV) = isAlongX ? (u, 1.0f - v) : (1.0f - u, v);
        (float awayU, float awayV) = isAlongX ? (1.0f - u, v) : (u, 1.0f - v);

        float gap = before.FloorAt(u, v) - behind.FloorAt(awayU, awayV);

        // Seen from the sector behind the portal, the edge at the portal is its opposite edge.
        if (gap == 0.0f || before.FloorAt(besideU, besideV) != behind.FloorAt(1.0f - u, 1.0f - v))
            return null;

        Sector.SlopeCalculationMode rule = before.Room.Level.Settings.Engine.Sectors.SlideRule;
        float level = before.FloorAt(besideU, besideV) + before.FloorAt(awayU, awayV) - before.FloorAt(1.0f - u, 1.0f - v);

        return before.Floor.IsSteep(rule) && !With(before, u, v, level).IsSteep(rule) ? gap : null;
    }

    // The floor with one of its corners at another height.
    private static SurfaceShape With(RoomCell cell, float u, float v, float worldHeight)
    {
        SurfaceShape floor = cell.Floor;
        int height = (int)(worldHeight - cell.Room.Position.Y);

        return (u, v) switch
        {
            (0.0f, 1.0f) => floor with { XnZp = height },
            (1.0f, 1.0f) => floor with { XpZp = height },
            (1.0f, 0.0f) => floor with { XpZn = height },
            _ => floor with { XnZn = height }
        };
    }

    // A whole floor of one surface that Lara stands on: no diagonal step, no wall and no way down.
    private static bool IsPlainFloor(RoomCell cell)
        => !cell.Sector.HasCollisionWall && !cell.IsWater && cell.Floor.DiagonalSplit == DiagonalSplit.None && cell.Sector.FloorPortal is null;

    private static (float U, float V)[] CornersAt(Direction outward) => outward switch
    {
        Direction.PositiveX => [(1.0f, 0.0f), (1.0f, 1.0f)],
        Direction.NegativeX => [(0.0f, 0.0f), (0.0f, 1.0f)],
        Direction.PositiveZ => [(0.0f, 1.0f), (1.0f, 1.0f)],
        _ => [(0.0f, 0.0f), (1.0f, 0.0f)]
    };

    private static Direction? InwardOf(PortalDirection direction) => direction switch
    {
        PortalDirection.WallPositiveX => Direction.NegativeX,
        PortalDirection.WallNegativeX => Direction.PositiveX,
        PortalDirection.WallPositiveZ => Direction.NegativeZ,
        PortalDirection.WallNegativeZ => Direction.PositiveZ,
        _ => null
    };
}
