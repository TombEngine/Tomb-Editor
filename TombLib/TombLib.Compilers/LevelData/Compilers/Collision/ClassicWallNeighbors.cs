#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Collision;

/// <summary>
/// Finds the rooms that the walls of a room lead up to in the classic level formats. A wall under a ceiling portal or beside one names the room above it in the
/// level file, so that Lara can climb from the wall into that room.
/// </summary>
internal sealed class ClassicWallNeighbors
{
    private readonly Room _room;
    private readonly IProgressReporter _progressReporter;

    // The ceiling portals in the order of their first sectors, along X first. The first one that leads up from a wall counts.
    private readonly List<PortalInstance> _ceilingPortals = [];

    /// <summary>Initializes a new instance of the <see cref="ClassicWallNeighbors"/> class.</summary>
    /// <param name="room">The room.</param>
    /// <param name="progressReporter">Receives a warning for a portal that does not reach its room.</param>
    public ClassicWallNeighbors(Room room, IProgressReporter progressReporter)
    {
        _room = room;
        _progressReporter = progressReporter;

        for (int z = 0; z < room.NumZSectors; z++)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                if (room.Sectors[x, z].CeilingPortal is { } portal && !_ceilingPortals.Contains(portal))
                    _ceilingPortals.Add(portal);
            }
        }
    }

    /// <summary>Gets the room above a wall, which a ceiling portal at the wall or beside it opens.</summary>
    /// <param name="position">The position of the sector in the room.</param>
    /// <returns>The room as the level file names it, or <see langword="null"/> when the sector is no wall or its wall leads nowhere.</returns>
    public Room? RoomAbove(VectorInt2 position)
    {
        Sector sector = _room.Sectors[position.X, position.Y];

        if (!sector.IsAnyWall)
            return null;

        foreach (PortalInstance portal in _ceilingPortals)
        {
            if (!portal.Area.Inflate(1).Contains(position) || !IsOpenAbove(sector, portal, position) || IsSurroundedByWalls(position))
                continue;

            if (PortalNeighbors.SectorBehind(portal, position) is { } sectorAbove && RoomThrough(portal, sector, sectorAbove) is { } roomAbove)
                return roomAbove;
        }

        return null;
    }

    // The sector comes from the room that is in the game together with this one, but the level file always names the base room, because the engines keep its
    // number when they flip.
    private static Room? RoomThrough(PortalInstance portal, Sector sector, Sector sectorAbove)
    {
        // A border wall can also stand under a wall portal of the room above. It then leads into the room behind that portal.
        if (sector.Type == SectorType.BorderWall && sectorAbove.Type == SectorType.BorderWall)
            return sectorAbove.WallPortal?.AdjoiningRoom;

        return sectorAbove.IsAnyWall ? null : portal.AdjoiningRoom;
    }

    // A wall inside the room is closed above where its ceiling has no opening and the sector above is a wall as well. A border wall never is.
    private bool IsOpenAbove(Sector sector, PortalInstance nearPortal, VectorInt2 position)
    {
        bool isOnBorder = position.X == 0 || position.Y == 0 || position.X == _room.NumXSectors - 1 || position.Y == _room.NumZSectors - 1;

        if (isOnBorder || _room.GetCeilingRoomConnectionInfo(position).TraversableType != Room.RoomConnectionType.NoPortal)
            return true;

        if (PortalNeighbors.SectorBehind(sector.CeilingPortal ?? nearPortal, position) is { } sectorAbove)
            return !sectorAbove.IsAnyWall;

        // Portals can be broken when a room was split or merged.
        _progressReporter.ReportWarn("Disjointed portal found in room " + _room + " at sector (" + position.X + "," + position.Y + "). Try to find and remove it.");
        return false;
    }

    private bool IsSurroundedByWalls(VectorInt2 position)
        => IsWallOrOutside(position.X - 1, position.Y) && IsWallOrOutside(position.X + 1, position.Y)
        && IsWallOrOutside(position.X, position.Y - 1) && IsWallOrOutside(position.X, position.Y + 1);

    private bool IsWallOrOutside(int x, int z)
        => _room.GetSectorTry(x, z) is not { IsAnyWall: false };
}
