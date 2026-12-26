using System.Collections.Generic;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.SectorEditing;

/// <summary>
/// The edits of the flags of the sectors of a region (box, death, monkey swing, climbing and the others) and of their forced solid floor. They change the sectors only; the caller records the
/// undo step of <see cref="RoomsOf"/>, rebuilds what needs it and announces the change.
/// </summary>
public static class SectorFlagEdits
{
    /// <summary>Gets the rooms whose sectors a flag edit of a region changes: the room, and with probing the rooms of the lowest sectors under the floor portals of the region.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="probeThroughPortals">Whether a sector over a floor portal hands the flag to the lowest sector below it.</param>
    /// <returns>The rooms, the room first.</returns>
    public static List<Room> RoomsOf(Room room, SectorRegion region, bool probeThroughPortals)
    {
        RectangleInt2 area = region.Bounds;

        List<Room> roomsToUpdate = new List<Room>();
        roomsToUpdate.Add(room);

        // Collect all affected rooms for undo
        for (int x = area.X0; x <= area.X1; x++)
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                var currentSector = room.ProbeLowestSector(x, z, probeThroughPortals);
                if (!roomsToUpdate.Contains(currentSector.Room))
                    roomsToUpdate.Add(currentSector.Room);
            }

        return roomsToUpdate;
    }

    /// <summary>
    /// Toggles a flag of the sectors of a region. At once, every sector takes the same state: set when at most half of the sectors have it, cleared otherwise; else each sector toggles its own.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="flag">The flag.</param>
    /// <param name="probeThroughPortals">Whether a sector over a floor portal hands the flag to the lowest sector below it.</param>
    /// <param name="setAtOnce">Whether every sector takes the same state.</param>
    public static void Toggle(Room room, SectorRegion region, SectorFlags flag, bool probeThroughPortals, bool setAtOnce)
    {
        RectangleInt2 area = region.Bounds;

        if (setAtOnce)
        {
            // Set or unset flag, based on already existing flag prevalence in selected area
            int amount = region.Count;
            int prevalence = 0;

            for (int x = area.X0; x <= area.X1; x++)
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    if (!region.Contains(x, z))
                        continue;

                    var currentSector = room.ProbeLowestSector(x, z, probeThroughPortals);
                    if ((currentSector.Sector.Flags & flag) != SectorFlags.None) prevalence++;
                }

            bool toggle = (prevalence == 0 || prevalence <= (amount / 2));

            // Do actual flag editing
            for (int x = area.X0; x <= area.X1; x++)
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    if (!region.Contains(x, z))
                        continue;

                    var currentSector = room.ProbeLowestSector(x, z, probeThroughPortals);
                    if (toggle) currentSector.Sector.Flags |= flag;
                    else currentSector.Sector.Flags &= ~flag;
                }
        }
        else
        {
            // Do actual flag editing
            for (int x = area.X0; x <= area.X1; x++)
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    if (!region.Contains(x, z))
                        continue;

                    var currentSector = room.ProbeLowestSector(x, z, probeThroughPortals);
                    currentSector.Sector.Flags ^= flag;
                }
        }
    }

    /// <summary>Sets or clears a flag of every sector of a region.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="flag">The flag.</param>
    /// <param name="isOn">Whether the sectors have the flag afterwards.</param>
    /// <param name="probeThroughPortals">Whether a sector over a floor portal hands the flag to the lowest sector below it.</param>
    public static void Set(Room room, SectorRegion region, SectorFlags flag, bool isOn, bool probeThroughPortals)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (!region.Contains(x, z))
                    continue;

                Sector sector = room.ProbeLowestSector(x, z, probeThroughPortals).Sector;
                sector.Flags = isOn ? sector.Flags | flag : sector.Flags & ~flag;
            }
        }
    }

    /// <summary>Toggles the forced solid floor of each sector of a region.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    public static void ToggleForceFloorSolid(Room room, SectorRegion region)
    {
        RectangleInt2 area = region.Bounds;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (region.Contains(x, z))
                    room.Sectors[x, z].ForceFloorSolid = !room.Sectors[x, z].ForceFloorSolid;
            }
        }
    }
}
