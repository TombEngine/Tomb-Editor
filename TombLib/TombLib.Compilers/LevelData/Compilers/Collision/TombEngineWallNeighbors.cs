#nullable enable

using System;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// Finds the rooms that the walls of a room lead to in the TombEngine level format: the room above a wall, and the room behind the corner of the room. The
/// level file always names the base room, because the engine keeps its number when it flips.
/// </summary>
internal static class TombEngineWallNeighbors
{
    /// <summary>Gets the room above a wall, which a ceiling portal in one of the eight sectors around it opens.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of the wall in the room.</param>
    /// <returns>The room of the first such portal that has a sector above the wall, or <see langword="null"/>.</returns>
    public static Room? RoomAbove(Room room, VectorInt2 position)
    {
        for (int x = Math.Max(0, position.X - 1); x <= Math.Min(room.NumXSectors - 1, position.X + 1); x++)
        {
            for (int z = Math.Max(0, position.Y - 1); z <= Math.Min(room.NumZSectors - 1, position.Y + 1); z++)
            {
                if (x == position.X && z == position.Y)
                    continue;

                if (room.Sectors[x, z].CeilingPortal is { } portal && PortalNeighbors.SectorBehind(portal, position) is not null)
                    return portal.AdjoiningRoom;
            }
        }

        return null;
    }

    /// <summary>Gets the room behind a corner of the room, which an open wall portal beside the corner reaches.</summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of a sector in the room.</param>
    /// <returns>The room, or <see langword="null"/> when the sector is not a corner of the room or nothing is open there.</returns>
    public static Room? RoomBehindCorner(Room room, VectorInt2 position)
    {
        bool isOnBorderX = position.X == 0 || position.X == room.NumXSectors - 1;
        bool isOnBorderZ = position.Y == 0 || position.Y == room.NumZSectors - 1;

        if (!isOnBorderX || !isOnBorderZ)
            return null;

        int xBeside = position.X == 0 ? 1 : room.NumXSectors - 2;
        int zBeside = position.Y == 0 ? 1 : room.NumZSectors - 2;

        return RoomThrough(room.Sectors[xBeside, position.Y].WallPortal, position) ?? RoomThrough(room.Sectors[position.X, zBeside].WallPortal, position);
    }

    private static Room? RoomThrough(PortalInstance? portal, VectorInt2 position)
    {
        if (portal is null || !IsOpen(portal) || PortalNeighbors.SectorBehind(portal, position) is not { } sectorBehind)
            return null;

        return sectorBehind.Type != SectorType.BorderWall || IsOpen(sectorBehind.WallPortal) ? portal.AdjoiningRoom : null;
    }

    private static bool IsOpen(PortalInstance? portal)
        => portal is not null && portal.Opacity != PortalOpacity.SolidFaces;
}
