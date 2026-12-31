using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.SectorEditing;

/// <summary>
/// Pastes copied sectors into a room. It changes the sectors only; the caller records the undo step of the room first and rebuilds the geometry of the area afterwards
/// (<see cref="Room.SmartBuildGeometry"/>).
/// </summary>
public static class SectorPaste
{
    /// <summary>Gets the sectors that a paste covers: the copied size from the corner on, cut off before the last row and the last column of the room, which are border walls.</summary>
    /// <param name="room">The room.</param>
    /// <param name="corner">The sector that takes the first copied sector.</param>
    /// <param name="size">The number of copied sectors along X and Z.</param>
    /// <returns>The area, or <see langword="null"/> when no sector is left.</returns>
    public static RectangleInt2? GetArea(Room room, VectorInt2 corner, VectorInt2 size)
    {
        int lastX = Math.Min(room.NumXSectors - 1, corner.X + size.X) - 1;
        int lastZ = Math.Min(room.NumZSectors - 1, corner.Y + size.Y) - 1;

        return lastX < corner.X || lastZ < corner.Y ? null : new RectangleInt2(corner.X, corner.Y, lastX, lastZ);
    }

    /// <summary>
    /// Gets the other rooms whose geometry a paste can change: those behind the portals of the area and of the ring around it. A wall portal lies on the border beside the sectors that it
    /// opens to, so the room behind it follows a sector that holds no portal itself.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The pasted area.</param>
    /// <returns>The rooms, each once and without the room itself.</returns>
    public static IReadOnlyList<Room> GetNeighborsTouched(Room room, RectangleInt2 area)
    {
        RectangleInt2 areaAndRing = area.Inflate(1);

        return [.. room.Portals.Where(portal => portal.Area.Intersects(areaAndRing)).Select(static portal => portal.AdjoiningRoom).Where(neighbor => neighbor != room).Distinct()];
    }

    /// <summary>Tells whether a paste reaches a sector at all: a piece of outer walls does nothing inside of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, from <see cref="GetArea"/>.</param>
    /// <param name="within">The sectors that the paste may change, or <see langword="null"/> for every sector of the area.</param>
    /// <param name="copied">The copied sectors, the first one for the first corner of the area.</param>
    /// <returns><see langword="false"/> when <see cref="Apply"/> would leave out every sector.</returns>
    public static bool TakesAny(Room room, RectangleInt2 area, SectorRegion? within, Sector[,] copied)
        => FindTaken(room, area, within, copied).Any();

    /// <summary>Replaces the geometry and the textures of the sectors of an area with the copied ones. A copied border wall replaces only a border wall.</summary>
    /// <param name="level">The level, which has the textures that the pasted faces may use.</param>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, from <see cref="GetArea"/>.</param>
    /// <param name="within">The sectors that the paste may change, or <see langword="null"/> for every sector of the area.</param>
    /// <param name="copied">The copied sectors, the first one for the first corner of the area.</param>
    public static void Apply(Level level, Room room, RectangleInt2 area, SectorRegion? within, Sector[,] copied)
    {
        foreach ((Sector target, Sector source) in FindTaken(room, area, within, copied))
            target.ReplaceGeometry(level, source);
    }

    private static IEnumerable<(Sector Target, Sector Source)> FindTaken(Room room, RectangleInt2 area, SectorRegion? within, Sector[,] copied)
    {
        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                Sector source = copied[x - area.X0, z - area.Y0];
                Sector target = room.Sectors[x, z];

                if (source.Type == SectorType.BorderWall && target.Type != SectorType.BorderWall)
                    continue;

                if (within is not { } region || region.Contains(x, z))
                    yield return (target, source);
            }
        }
    }
}
