#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.RoomEditing;

/// <summary>Gives a room another area of sectors.</summary>
public static class RoomArea
{
    /// <summary>
    /// Gives a room the sectors of an area. The sectors of the room in it stay, with their objects, and those on the new border become border walls. Portals and triggers are cut to the area. Call
    /// <see cref="NeighborPortals.Fixup"/> afterwards when the room has neighbors.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="level">The level of the room.</param>
    /// <param name="area">The area in the sector coordinates of the room, with the border walls. It can reach past the room.</param>
    /// <param name="floor">The floor of new sectors, or how far the floor of all sectors moves when <paramref name="useFloor"/> is <see langword="null"/>.</param>
    /// <param name="ceiling">The ceiling of new sectors, or how far the ceiling of all sectors moves when <paramref name="useFloor"/> is <see langword="null"/>.</param>
    /// <param name="useFloor">
    /// Whether new sectors and old border walls inside the area become floors instead of walls. With <see langword="null"/> the sectors move, and the area must not reach past the room.
    /// </param>
    /// <param name="replaced">Hears of each portal, trigger and ghost block that a copy with the new area takes the place of, first the old one.</param>
    public static void Resize(Room room, Level level, RectangleInt2 area, int floor = 0, int ceiling = Room.DefaultHeight, bool? useFloor = false,
        Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        int numXSectors = area.Width + 1;
        int numZSectors = area.Height + 1;
        VectorInt2 offset = area.Start;

        if (numXSectors < 3 || numZSectors < 3)
            throw new ArgumentOutOfRangeException(nameof(area), area, "Provided area for resizing the room is too small. The area must span at least 3 sectors in X and Z dimension.");

        // Remove sector based objects if there are any
        var sectorObjects = room.Sectors != null ? room.SectorObjects.ToList() : new List<SectorBasedObjectInstance>();
        foreach (var instance in sectorObjects)
            room.RemoveObjectAndSingularPortalAndKeepAlive(level, instance);

        // Build new sectors
        Sector[,] newSectors = new Sector[numXSectors, numZSectors];
        for (int x = 0; x < numXSectors; x++)
            for (int z = 0; z < numZSectors; z++)
            {
                VectorInt2 oldSectorVec = new VectorInt2(x, z) + offset;
                Sector oldSector = room.GetSectorTry(oldSectorVec);
                newSectors[x, z] = oldSector ?? new Sector(floor, ceiling);

                if (oldSector == null || (useFloor.HasValue && newSectors[x, z].Type == SectorType.BorderWall))
                    newSectors[x, z].Type = !useFloor.HasValue || useFloor.Value ? SectorType.Floor : SectorType.Wall;

                if (!useFloor.HasValue)
                {
                    // The whole floor and the whole ceiling move, with both halves of a diagonal split and every corner of the extra splits.
                    oldSector!.Floor.Offset(floor);
                    oldSector.Ceiling.Offset(ceiling);

                    for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                    {
                        foreach (SectorSplit split in oldSector.ExtraFloorSplits)
                            split.SetEdge(edge, split.GetEdge(edge) + floor);

                        foreach (SectorSplit split in oldSector.ExtraCeilingSplits)
                            split.SetEdge(edge, split.GetEdge(edge) + ceiling);
                    }
                }

                if (x == 0 || z == 0 || x == numXSectors - 1 || z == numZSectors - 1)
                {
                    newSectors[x, z].Type = SectorType.BorderWall;
                    newSectors[x, z].Floor.DiagonalSplit = DiagonalSplit.None;
                    newSectors[x, z].Ceiling.DiagonalSplit = DiagonalSplit.None;
                }
            }

        // Update data structures
        room.Sectors = newSectors;

        // Move objects
        room.SectorPos = room.SectorPos + offset;
        foreach (var instance in room.Objects)
            instance.Position -= new Vector3(offset.X * Level.SectorSizeUnit, 0, offset.Y * Level.SectorSizeUnit);

        // Add sector based objects again
        foreach (var instance in sectorObjects)
            AddCutToArea(room, level, area, instance, replaced);
    }

    /// <summary>Adds the part of a portal or a trigger that lies in an area to the room that got the sectors of the area.</summary>
    /// <param name="room">The room that got the sectors.</param>
    /// <param name="level">The level of the room.</param>
    /// <param name="newArea">The area, in the same sector coordinates as the object.</param>
    /// <param name="instance">The object, which stays as it is; the room gets a copy.</param>
    /// <param name="replaced">Hears of the object and its copy.</param>
    /// <returns><see langword="false"/> when no part of the object lies in the area.</returns>
    internal static bool AddCutToArea(Room room, Level level, RectangleInt2 newArea, SectorBasedObjectInstance instance,
        Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        // Determine area
        RectangleInt2 instanceNewAreaConstraint = instance.GetValidArea(newArea);
        if (!instance.Area.Intersects(instanceNewAreaConstraint))
            return false;
        RectangleInt2 instanceNewArea = instance.Area.Intersect(instanceNewAreaConstraint) - newArea.Start;

        // Add object
        SectorBasedObjectInstance copy = instance.Clone(instanceNewArea);

        room.AddObjectAndSingularPortal(level, copy);
        level.ExtensionParts = level.ExtensionParts.Follow(instance, copy);
        replaced?.Invoke(instance, copy);
        return true;
    }
}
