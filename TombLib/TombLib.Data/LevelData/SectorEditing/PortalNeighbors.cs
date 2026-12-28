#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.SectorEditing;

/// <summary>
/// The sectors that the walls of a room meet through its wall portals. When the room behind a portal has a flip room and this one has none, this room stays when the other one flips, so its
/// splits are drawn against both versions.
/// </summary>
internal static class PortalNeighbors
{
    /// <summary>Gets the lowest floor that a sector meets through the wall portals beside it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <returns>The height in the level, or <see cref="int.MaxValue"/> when there is none.</returns>
    public static int GetLowestFloor(Room room, int x, int z)
    {
        int lowest = int.MaxValue;

        foreach ((Room behind, Sector sector) in GetSectors(room, x, z))
        {
            if (sector.Type == SectorType.Floor || (sector.Type == SectorType.Wall && sector.Floor.DiagonalSplit != DiagonalSplit.None))
                lowest = Math.Min(lowest, sector.Floor.Min + behind.Position.Y);
        }

        return lowest;
    }

    /// <summary>Gets the highest ceiling that a sector meets through the wall portals beside it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <returns>The height in the level, or <see cref="int.MinValue"/> when there is none.</returns>
    public static int GetHighestCeiling(Room room, int x, int z)
    {
        int highest = int.MinValue;

        foreach ((Room behind, Sector sector) in GetSectors(room, x, z))
        {
            if (sector.Type == SectorType.Floor || (sector.Type == SectorType.Wall && sector.Ceiling.DiagonalSplit != DiagonalSplit.None))
                highest = Math.Max(highest, sector.Ceiling.Max + behind.Position.Y);
        }

        return highest;
    }

    // The sectors behind the wall portals on the four sides of a sector, in each room that can be behind them.
    private static IEnumerable<(Room Behind, Sector Sector)> GetSectors(Room room, int x, int z)
    {
        foreach (VectorInt2 beside in new[] { new VectorInt2(x - 1, z), new VectorInt2(x + 1, z), new VectorInt2(x, z - 1), new VectorInt2(x, z + 1) })
        {
            if (room.GetSectorTry(beside)?.WallPortal is not { } portal)
                continue;

            foreach (Room behind in GetRoomsBehind(room, portal))
            {
                if (behind.GetSectorTry(beside + (room.SectorPos - behind.SectorPos)) is { } sector)
                    yield return (behind, sector);
            }
        }
    }

    // Two rooms that both have a flip room flip together, as their walls are drawn.
    private static Room[] GetRoomsBehind(Room room, PortalInstance portal)
    {
        Room behind = portal.AdjoiningRoom;

        if (room.Alternated)
            return [room.IsAlternate ? behind.AlternateRoom ?? behind : behind];

        return behind.AlternateOpposite is { } otherVersion ? [behind, otherVersion] : [behind];
    }
}
