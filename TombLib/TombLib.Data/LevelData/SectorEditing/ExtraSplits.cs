#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorEditing;

/// <summary>Tells which extra splits of a sector cut a wall that is drawn.</summary>
public static class ExtraSplits
{
    /// <summary>
    /// Gets the extra floor splits of a sector that are saved: those that reach above the lowest floor beside it. A sector with a wall portal keeps all of them, because
    /// the wall below its opening is drawn with them.
    /// </summary>
    public static IEnumerable<SectorVerticalPart> GetValidFloorSplits(Room room, int x, int z)
    {
        Sector sector = room.Sectors[x, z];
        int lowestNeighborFloor = GetLowestNeighborFloor(room, x, z);

        for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
        {
            if (sector.WallPortal is not null || sector.ExtraFloorSplits[i].Max + room.Position.Y > lowestNeighborFloor)
                yield return SectorVerticalPartExtensions.GetExtraFloorSplit(i);
        }
    }

    /// <summary>
    /// Tells whether a floor surface or an extra floor split does not reach past the lowest floor beside the sector, so that no wall is drawn between them. At a wall portal, the
    /// surface and the splits of the sector behind it count.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="vertical"><see cref="SectorVerticalPart.QA"/> or the split.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="lowestNeighborFloor">The lowest floor beside the sector, seen from the room whose heights count.</param>
    /// <returns><see langword="true"/> when it does not, or when the split does not exist.</returns>
    public static bool IsFloorSplitInVoid(Room room, SectorVerticalPart vertical, int x, int z, out int lowestNeighborFloor)
    {
        Room targetRoom = room;
        Sector targetSector = room.Sectors[x, z];

        if (targetSector.WallPortal != null)
        {
            RoomSectorPair pair = room.GetSectorTryThroughPortal(x, z);

            if (pair.Room != room)
            {
                targetRoom = pair.Room;
                targetSector = pair.Sector;
            }
        }

        int relativeLowestNeighborFloor = GetLowestNeighborFloor(room, x, z);
        lowestNeighborFloor = relativeLowestNeighborFloor - targetRoom.Position.Y;

        if (vertical is SectorVerticalPart.QA)
        {
            bool isInVoid = targetSector.Floor.Max + targetRoom.Position.Y <= relativeLowestNeighborFloor;
            return isInVoid;
        }
        else
        {
            SectorSplit? split = targetSector.ExtraFloorSplits.ElementAtOrDefault(vertical.GetExtraSplitIndex());

            if (split is null)
                return true;

            bool isInVoid = split.Max + targetRoom.Position.Y <= relativeLowestNeighborFloor;
            return isInVoid;
        }
    }

    /// <summary>
    /// Gets the extra ceiling splits of a sector that are saved: those that reach below the highest ceiling beside it. A sector with a wall portal keeps all of them,
    /// because the wall above its opening is drawn with them.
    /// </summary>
    public static IEnumerable<SectorVerticalPart> GetValidCeilingSplits(Room room, int x, int z)
    {
        Sector sector = room.Sectors[x, z];
        int highestNeighborCeiling = GetHighestNeighborCeiling(room, x, z);

        for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
        {
            if (sector.WallPortal is not null || sector.ExtraCeilingSplits[i].Min + room.Position.Y < highestNeighborCeiling)
                yield return SectorVerticalPartExtensions.GetExtraCeilingSplit(i);
        }
    }

    /// <summary>
    /// Tells whether a ceiling surface or an extra ceiling split does not reach past the highest ceiling beside the sector, so that no wall is drawn between them. At a wall portal, the
    /// surface and the splits of the sector behind it count.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="vertical"><see cref="SectorVerticalPart.WS"/> or the split.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <param name="highestNeighborCeiling">The highest ceiling beside the sector, seen from the room whose heights count.</param>
    /// <returns><see langword="true"/> when it does not, or when the split does not exist.</returns>
    public static bool IsCeilingSplitInVoid(Room room, SectorVerticalPart vertical, int x, int z, out int highestNeighborCeiling)
    {
        Room targetRoom = room;
        Sector targetSector = room.Sectors[x, z];

        if (targetSector.WallPortal != null)
        {
            RoomSectorPair pair = room.GetSectorTryThroughPortal(x, z);

            if (pair.Room != room)
            {
                targetRoom = pair.Room;
                targetSector = pair.Sector;
            }
        }

        int relativeHighestNeighborCeiling = GetHighestNeighborCeiling(room, x, z);
        highestNeighborCeiling = relativeHighestNeighborCeiling - targetRoom.Position.Y;

        if (vertical is SectorVerticalPart.WS)
        {
            bool isInVoid = targetSector.Ceiling.Min + targetRoom.Position.Y >= relativeHighestNeighborCeiling;
            return isInVoid;
        }
        else
        {
            SectorSplit? split = targetSector.ExtraCeilingSplits.ElementAtOrDefault(vertical.GetExtraSplitIndex());

            if (split is null)
                return true;

            bool isInVoid = split.Min + targetRoom.Position.Y >= relativeHighestNeighborCeiling;
            return isInVoid;
        }
    }

    // The highest ceiling of the four sectors around a sector, in the height of the level.
    [MethodImpl(MethodImplOptions.AggressiveOptimization | MethodImplOptions.AggressiveInlining)]
    internal static int GetHighestNeighborCeiling(Room room, int x, int z)
    {
        RoomSectorPair p1 = room.GetSectorTryThroughPortal(x - 1, z),
            p2 = room.GetSectorTryThroughPortal(x + 1, z),
            p3 = room.GetSectorTryThroughPortal(x, z - 1),
            p4 = room.GetSectorTryThroughPortal(x, z + 1);

        int max = int.MinValue;

        if (p1.Sector is not null && (p1.Sector.Type == SectorType.Floor || (p1.Sector.Type == SectorType.Wall && p1.Sector.Ceiling.DiagonalSplit != DiagonalSplit.None)))
            max = Math.Max(max, p1.Sector.Ceiling.Max + p1.Room.Position.Y);

        if (p2.Sector is not null && (p2.Sector.Type == SectorType.Floor || (p2.Sector.Type == SectorType.Wall && p2.Sector.Ceiling.DiagonalSplit != DiagonalSplit.None)))
            max = Math.Max(max, p2.Sector.Ceiling.Max + p2.Room.Position.Y);

        if (p3.Sector is not null && (p3.Sector.Type == SectorType.Floor || (p3.Sector.Type == SectorType.Wall && p3.Sector.Ceiling.DiagonalSplit != DiagonalSplit.None)))
            max = Math.Max(max, p3.Sector.Ceiling.Max + p3.Room.Position.Y);

        if (p4.Sector is not null && (p4.Sector.Type == SectorType.Floor || (p4.Sector.Type == SectorType.Wall && p4.Sector.Ceiling.DiagonalSplit != DiagonalSplit.None)))
            max = Math.Max(max, p4.Sector.Ceiling.Max + p4.Room.Position.Y);

        return max;
    }

    // The lowest floor of the four sectors around a sector, in the height of the level.
    [MethodImpl(MethodImplOptions.AggressiveOptimization | MethodImplOptions.AggressiveInlining)]
    internal static int GetLowestNeighborFloor(Room room, int x, int z)
    {
        RoomSectorPair p1 = room.GetSectorTryThroughPortal(x - 1, z),
            p2 = room.GetSectorTryThroughPortal(x + 1, z),
            p3 = room.GetSectorTryThroughPortal(x, z - 1),
            p4 = room.GetSectorTryThroughPortal(x, z + 1);

        int min = int.MaxValue;

        if (p1.Sector is not null && (p1.Sector.Type == SectorType.Floor || (p1.Sector.Type == SectorType.Wall && p1.Sector.Floor.DiagonalSplit != DiagonalSplit.None)))
            min = Math.Min(min, p1.Sector.Floor.Min + p1.Room.Position.Y);

        if (p2.Sector is not null && (p2.Sector.Type == SectorType.Floor || (p2.Sector.Type == SectorType.Wall && p2.Sector.Floor.DiagonalSplit != DiagonalSplit.None)))
            min = Math.Min(min, p2.Sector.Floor.Min + p2.Room.Position.Y);

        if (p3.Sector is not null && (p3.Sector.Type == SectorType.Floor || (p3.Sector.Type == SectorType.Wall && p3.Sector.Floor.DiagonalSplit != DiagonalSplit.None)))
            min = Math.Min(min, p3.Sector.Floor.Min + p3.Room.Position.Y);

        if (p4.Sector is not null && (p4.Sector.Type == SectorType.Floor || (p4.Sector.Type == SectorType.Wall && p4.Sector.Floor.DiagonalSplit != DiagonalSplit.None)))
            min = Math.Min(min, p4.Sector.Floor.Min + p4.Room.Position.Y);

        return min;
    }
}
