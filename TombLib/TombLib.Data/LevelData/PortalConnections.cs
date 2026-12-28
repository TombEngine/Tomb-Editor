#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData;

/// <summary>
/// Tells where the floors and the ceilings of sectors are open to the rooms behind their portals: where the ceiling of the lower room and the floor of the upper room meet, and that in every state
/// that their flip rooms can have together.
/// </summary>
public static class PortalConnections
{
    /// <summary>Gets how the floor of a sector is connected to the room below.</summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The sector.</param>
    /// <param name="includeGhostBlock">Whether the rooms meet as they collide, with their ghost blocks, instead of as they are drawn.</param>
    /// <returns>The connection. It has no portal when no room lies below.</returns>
    public static RoomConnectionInfo OfFloor(Room room, VectorInt2 pos, bool includeGhostBlock = false)
    {
        Sector sector = room.GetSector(pos);
        if (sector.FloorPortal != null)
        {
            Room adjoiningRoom = sector.FloorPortal.AdjoiningRoom;
            VectorInt2 adjoiningPos = pos + (room.SectorPos - adjoiningRoom.SectorPos);
            Sector adjoiningSector = adjoiningRoom.GetSectorTry(adjoiningPos);
            if (adjoiningSector?.CeilingPortal != null)
                return new RoomConnectionInfo(sector.FloorPortal, Calculate(adjoiningRoom, room, adjoiningPos, pos, true, includeGhostBlock));
        }
        return new RoomConnectionInfo();
    }

    /// <summary>Gets how the ceiling of a sector is connected to the room above.</summary>
    /// <param name="room">The room.</param>
    /// <param name="pos">The sector.</param>
    /// <param name="includeGhostBlock">Whether the rooms meet as they collide, with their ghost blocks, instead of as they are drawn.</param>
    /// <returns>The connection. It has no portal when no room lies above.</returns>
    public static RoomConnectionInfo OfCeiling(Room room, VectorInt2 pos, bool includeGhostBlock = false)
    {
        Sector sector = room.GetSector(pos);
        if (sector.CeilingPortal != null)
        {
            Room adjoiningRoom = sector.CeilingPortal.AdjoiningRoom;
            VectorInt2 adjoiningPos = pos + (room.SectorPos - adjoiningRoom.SectorPos);
            Sector adjoiningSector = adjoiningRoom.GetSectorTry(adjoiningPos);
            if (adjoiningSector?.FloorPortal != null)
                return new RoomConnectionInfo(sector.CeilingPortal, Calculate(room, adjoiningRoom, pos, adjoiningPos, false, includeGhostBlock));
        }
        return new RoomConnectionInfo();
    }

    /// <summary>Gets where two sectors above each other meet, without a look at the flip rooms.</summary>
    /// <param name="roomBelow">The lower room.</param>
    /// <param name="roomAbove">The upper room.</param>
    /// <param name="sectorBelow">The sector of the lower room.</param>
    /// <param name="sectorAbove">The sector of the upper room.</param>
    /// <param name="includeGhostBlock">Whether the rooms meet as they collide, with their ghost blocks, instead of as they are drawn.</param>
    /// <returns>The part of the sector that is open.</returns>
    public static RoomConnectionType CalculateWithoutAlternates(Room roomBelow, Room roomAbove, Sector sectorBelow, Sector sectorAbove, bool includeGhostBlock = false)
    {
        // Evaluate force floor solid
        if (sectorAbove.ForceFloorSolid)
            return RoomConnectionType.NoPortal;

        PortalSide above = PortalSide.Of(sectorAbove, floor: true, includeGhostBlock);
        PortalSide below = PortalSide.Of(sectorBelow, floor: false, includeGhostBlock);

        // Check walls
        if (above.IsWall && above.DiagonalSplit == DiagonalSplit.None)
            return RoomConnectionType.NoPortal;
        if (below.IsWall && below.DiagonalSplit == DiagonalSplit.None)
            return RoomConnectionType.NoPortal;
        if (below.IsWall && above.IsWall && above.DiagonalSplit != below.DiagonalSplit)
            return RoomConnectionType.NoPortal;

        bool isMoved = includeGhostBlock && (sectorBelow.GhostBlock?.ValidCeiling == true || sectorAbove.GhostBlock?.ValidFloor == true);

        bool isCrossing = HasCrossingStep(sectorBelow, floor: false) || HasCrossingStep(sectorAbove, floor: true);

        if (!isMoved && !isCrossing)
            return MatchPortalSurfaces(roomBelow, roomAbove, below, above, sectorBelow.Ceiling, sectorAbove.Floor);

        var result = RoomConnectionType.NoPortal;

        foreach (SectorSurface ceilingBelow in GetPortalSurfaces(sectorBelow, floor: false, includeGhostBlock, isCrossing))
        {
            foreach (SectorSurface floorAbove in GetPortalSurfaces(sectorAbove, floor: true, includeGhostBlock, isCrossing))
            {
                RoomConnectionType connection = MatchPortalSurfaces(roomBelow, roomAbove, below, above, ceilingBelow, floorAbove);

                // Two different triangles are the whole portal: opposite steps that meet with both of their halves.
                if (result == RoomConnectionType.NoPortal)
                    result = connection;
                else if (connection != RoomConnectionType.NoPortal && connection != result)
                    return RoomConnectionType.FullPortal;
            }
        }

        return result;
    }

    // The pairs of versions of two rooms that can exist at the same time in the game. Flip rooms of one group flip together.
    internal static IEnumerable<KeyValuePair<Room, Room>> GetPossibleAlternateRoomPairs(Room firstRoom, Room secondRoom, bool lookingFromSecond = false)
    {
        if (firstRoom.AlternateOpposite == null)
        {
            if (secondRoom.AlternateOpposite == null)
                yield return new KeyValuePair<Room, Room>(firstRoom, secondRoom);
            else
            {
                yield return new KeyValuePair<Room, Room>(firstRoom, secondRoom);
                yield return new KeyValuePair<Room, Room>(firstRoom, secondRoom.AlternateOpposite);
            }
        }
        else
        {
            if (secondRoom.AlternateOpposite == null)
            {
                yield return new KeyValuePair<Room, Room>(firstRoom, secondRoom);
                yield return new KeyValuePair<Room, Room>(firstRoom.AlternateOpposite, secondRoom);
            }
            else if (firstRoom.AlternateGroup == secondRoom.AlternateGroup)
            {
                bool isAlternateCurrently = lookingFromSecond ? secondRoom.AlternateBaseRoom != null : firstRoom.AlternateBaseRoom != null;
                if (isAlternateCurrently)
                    yield return new KeyValuePair<Room, Room>(firstRoom.AlternateRoom ?? firstRoom, secondRoom.AlternateRoom ?? secondRoom);
                else
                    yield return new KeyValuePair<Room, Room>(firstRoom.AlternateBaseRoom ?? firstRoom, secondRoom.AlternateBaseRoom ?? secondRoom);
            }
            else
            {
                yield return new KeyValuePair<Room, Room>(firstRoom, secondRoom);
                yield return new KeyValuePair<Room, Room>(firstRoom.AlternateOpposite, secondRoom);
                yield return new KeyValuePair<Room, Room>(firstRoom, secondRoom.AlternateOpposite);
                yield return new KeyValuePair<Room, Room>(firstRoom.AlternateOpposite, secondRoom.AlternateOpposite);
            }
        }
    }

    private static RoomConnectionType Calculate(Room roomBelow, Room roomAbove, VectorInt2 posBelow, VectorInt2 posAbove, bool lookingFromAbove, bool includeGhostBlock = false)
    {
        // Checkout all possible alternate room combinations and combine the results
        RoomConnectionType result = RoomConnectionType.FullPortal;
        foreach (var roomPair in GetPossibleAlternateRoomPairs(roomBelow, roomAbove, lookingFromAbove))
            result = Combine(result,
                CalculateWithoutAlternates(roomPair.Key, roomPair.Value,
                    roomPair.Key.GetSector(posBelow), roomPair.Value.GetSector(posAbove), includeGhostBlock));
        return result;
    }

    private static RoomConnectionType Combine(RoomConnectionType first, RoomConnectionType second)
    {
        if (first == second || first == RoomConnectionType.FullPortal)
            return second;
        else
            return RoomConnectionType.NoPortal;
    }

    // How the floor or the ceiling at a portal is cut, and whether the sector is a wall there: as it is drawn, or as a ghost block with a diagonal of its own cuts it in the collision.
    private readonly record struct PortalSide(DiagonalSplit DiagonalSplit, bool SplitXEqualsZ, bool IsWall)
    {
        public static PortalSide Of(Sector sector, bool floor, bool includeGhostBlock)
        {
            bool isCutByGhostBlock = includeGhostBlock && sector.GhostBlock?.HasActingDiagonal(floor) == true;
            SectorSurface surface = isCutByGhostBlock ? sector.GetCollisionSurface(floor) : floor ? sector.Floor : sector.Ceiling;

            return new(surface.DiagonalSplit, surface.SplitDirectionIsXEqualsZWithDiagonalSplit, isCutByGhostBlock ? sector.HasCollisionWall : sector.IsAnyWall);
        }
    }

    // Gets whether the halves of a drawn diagonal step cross or meet at one end, so that neither of them is the nearest to the other side of a portal along the whole diagonal.
    private static bool HasCrossingStep(Sector sector, bool floor)
        => !sector.IsAnyWall && (floor ? sector.Floor : sector.Ceiling).HasReverseWall(floor);

    // Gets the surfaces of a sector that can meet the sector on the other side of a portal when the halves of a step cross there or a ghost block moves the collision. The halves of a
    // diagonal split come one by one, because heights of both together can meet the other side while neither half does.
    private static IEnumerable<SectorSurface> GetPortalSurfaces(Sector sector, bool floor, bool includeGhostBlock, bool isCrossing)
    {
        GhostBlockInstance? ghostBlock = includeGhostBlock ? sector.GhostBlock : null;
        SectorSurface collision = ghostBlock is not null ? sector.GetCollisionSurface(floor) : floor ? sector.Floor : sector.Ceiling;

        if (collision.DiagonalSplit == DiagonalSplit.None)
        {
            yield return collision;
            yield break;
        }

        // Neither of two halves that cross is the nearer one, and the halves that a ghost block cuts have no corners in common, so each of them meets the other side for itself.
        if (isCrossing || ghostBlock?.HasActingDiagonal(floor) == true)
        {
            if (!sector.IsAnyWall && ghostBlock?.ActsAsWallHalf != true)
                yield return GetHalf(SurfaceHalf.Main, collision.DiagonalSplit.GetApex());

            yield return GetHalf(SurfaceHalf.Step, collision.DiagonalSplit.GetMainCorner());
            yield break;
        }

        bool isMoved = floor ? ghostBlock?.ValidFloor == true : ghostBlock?.ValidCeiling == true;

        // The handles of a ghost block on a diagonal step sit on the four stored corners, so a ghost block that brings all of them to the plane of a portal opens
        // the whole portal, whatever that makes of the step half.
        if (isMoved && !sector.IsAnyWall)
            yield return new SectorSurface { XnZp = collision.XnZp, XpZp = collision.XpZp, XpZn = collision.XpZn, XnZn = collision.XnZn };

        // Without a ghost block of its own, a sector meets the other side only with the half that comes nearest to it, as in a drawn portal: a ghost block that
        // brings the other side to the raised half of a step leaves the floor there closed.
        if (!isMoved && !sector.IsAnyWall && IsNearestHalf(SurfaceHalf.Main))
            yield return GetHalf(SurfaceHalf.Main, collision.DiagonalSplit.GetApex());

        if (isMoved || IsNearestHalf(SurfaceHalf.Step))
            yield return GetHalf(SurfaceHalf.Step, collision.DiagonalSplit.GetMainCorner());

        bool IsNearestHalf(SurfaceHalf half)
        {
            (SectorEdge atLowXEnd, SectorEdge atHighXEnd) = collision.DiagonalSplit.GetDiagonalCorners();
            return IsNearest(atLowXEnd) && IsNearest(atHighXEnd);

            bool IsNearest(SectorEdge corner)
                => collision.GetHeight(corner, half) == (floor ? collision.GetActualMin(corner) : collision.GetActualMax(corner));
        }

        // A half does not have the corner of the other half, so nothing may match there, not even a half on the other side.
        SectorSurface GetHalf(SurfaceHalf half, SectorEdge missingCorner)
        {
            var surface = new SectorSurface();

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
                surface.SetHeight(corner, corner == missingCorner ? (floor ? int.MaxValue / 2 : int.MinValue / 2) : collision.GetHeight(corner, half));

            return surface;
        }
    }

    // Gets where the ceiling of the room below and the floor of the room above meet, as they are drawn or with their ghost blocks.
    private static RoomConnectionType MatchPortalSurfaces(Room roomBelow, Room roomAbove, PortalSide below, PortalSide above, SectorSurface ceilingBelow, SectorSurface floorAbove)
    {
        // Gather split data
        bool belowSplitXEqualsZ = below.SplitXEqualsZ;
        bool aboveSplitXEqualsZ = above.SplitXEqualsZ;
        bool isAnyWall = above.IsWall || below.IsWall;

        bool belowIsQuad = ceilingBelow.IsQuad;
        bool aboveIsQuad = floorAbove.IsQuad;

        // Check where the geometry matches to create a portal
        if (belowIsQuad || aboveIsQuad || belowSplitXEqualsZ == aboveSplitXEqualsZ)
        {
            DiagonalSplit diagonalSplit = above.DiagonalSplit != DiagonalSplit.None ? above.DiagonalSplit : below.DiagonalSplit;
            bool splitXEqualsZ = belowIsQuad ? aboveSplitXEqualsZ : belowSplitXEqualsZ;

            bool matchesAtXnYn = roomBelow.Position.Y + ceilingBelow.GetActualMax(SectorEdge.XnZn) == roomAbove.Position.Y + floorAbove.GetActualMin(SectorEdge.XnZn);
            bool matchesAtXpYn = roomBelow.Position.Y + ceilingBelow.GetActualMax(SectorEdge.XpZn) == roomAbove.Position.Y + floorAbove.GetActualMin(SectorEdge.XpZn);
            bool matchesAtXnYp = roomBelow.Position.Y + ceilingBelow.GetActualMax(SectorEdge.XnZp) == roomAbove.Position.Y + floorAbove.GetActualMin(SectorEdge.XnZp);
            bool matchesAtXpYp = roomBelow.Position.Y + ceilingBelow.GetActualMax(SectorEdge.XpZp) == roomAbove.Position.Y + floorAbove.GetActualMin(SectorEdge.XpZp);

            if (matchesAtXnYn && matchesAtXpYn && matchesAtXnYp && matchesAtXpYp && !isAnyWall)
                return RoomConnectionType.FullPortal;
            if ((belowIsQuad || belowSplitXEqualsZ) && (aboveIsQuad || splitXEqualsZ))
            { // Try to make a triangular portal split which is parallel to X=Z
                if (matchesAtXnYn && matchesAtXnYp && matchesAtXpYp && (diagonalSplit == DiagonalSplit.XpZn || !isAnyWall))
                    return RoomConnectionType.TriangularPortalXnZp;
                if (matchesAtXnYn && matchesAtXpYn && matchesAtXpYp && (diagonalSplit == DiagonalSplit.XnZp || !isAnyWall))
                    return RoomConnectionType.TriangularPortalXpZn;
            }
            if ((belowIsQuad || !belowSplitXEqualsZ) && (aboveIsQuad || !splitXEqualsZ))
            { // Try to make a triangular portal split which is perpendicular to X=Z
                if (matchesAtXpYn && matchesAtXnYp && matchesAtXpYp && (diagonalSplit == DiagonalSplit.XnZn || !isAnyWall))
                    return RoomConnectionType.TriangularPortalXpZp;
                if (matchesAtXnYn && matchesAtXpYn && matchesAtXnYp && (diagonalSplit == DiagonalSplit.XpZp || !isAnyWall))
                    return RoomConnectionType.TriangularPortalXnZn;
            }
        }
        return RoomConnectionType.NoPortal;
    }
}
