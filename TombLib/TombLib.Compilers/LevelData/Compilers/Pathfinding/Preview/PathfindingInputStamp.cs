#nullable enable

using System;
using System.Collections.Generic;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// A hash of everything the pathfinding generator reads from a level: the game version, the rooms in the order the engine numbers them with their size,
/// position, water, flip rooms, flip map number and pathfinding flag, and every sector's type, its flags for boxes, monkey swings and floors that are not walkable, its floor and ceiling (a detached
/// step half included), ghost block and portals, solid or not. Two stamps that are equal mean the generator gives the same data; a change that the generator does not read (a texture, a light, an
/// object, a climbable wall) keeps the stamp.
/// </summary>
/// <remarks>Rooms are named by their place in the order, so the stamp does not tell two room objects with the same content apart; <see cref="PathfindingSnapshot.Build"/> compares the rooms themselves.</remarks>
internal static class PathfindingInputStamp
{
    // The flags of a sector that the generator reads.
    private const SectorFlags ReadFlags = SectorFlags.Box | SectorFlags.Monkey | SectorFlags.NotWalkableFloor;

    /// <summary>Computes the stamp of a level.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="rooms">The rooms in the order the engine numbers them.</param>
    /// <returns>The stamp.</returns>
    public static ulong Of(TRVersion.Game version, IReadOnlyList<Room?> rooms)
    {
        var slots = new Dictionary<Room, int>(ReferenceEqualityComparer.Instance);

        for (int slot = 0; slot < rooms.Count; slot++)
        {
            if (rooms[slot] is Room room)
                slots[room] = slot;
        }

        var values = new List<int>(4096) { (int)version, rooms.Count };
        var hash = new XxHash64();

        for (int slot = 0; slot < rooms.Count; slot++)
        {
            if (rooms[slot] is not Room room)
            {
                values.Add(-1);
                continue;
            }

            AddRoom(values, room, slots);

            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                    AddSector(values, room.Sectors[x, z], slots);
            }

            // Hashing the values room by room keeps the list small for large levels.
            hash.Append(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(values)));
            values.Clear();
        }

        hash.Append(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(values)));
        return BitConverter.ToUInt64(hash.GetCurrentHash());
    }

    private static void AddRoom(List<int> values, Room room, Dictionary<Room, int> slots)
    {
        values.Add(room.NumXSectors);
        values.Add(room.NumZSectors);
        values.Add(room.Position.X);
        values.Add(room.Position.Y);
        values.Add(room.Position.Z);
        values.Add(room.Properties.Type == RoomType.Water ? 1 : 0);
        values.Add(room.Properties.FlagExcludeFromPathFinding ? 1 : 0);
        values.Add(SlotOf(room.AlternateRoom, slots));
        values.Add(SlotOf(room.AlternateBaseRoom, slots));

        // The floor between two flip rooms is open only when it is in every state they can have together, and rooms of one flip map flip together.
        values.Add(room.AlternateGroup);
    }

    private static void AddSector(List<int> values, Sector sector, Dictionary<Room, int> slots)
    {
        values.Add((int)sector.Type);
        values.Add((int)(sector.Flags & ReadFlags));
        values.Add(sector.ForceFloorSolid ? 1 : 0);
        AddSurface(values, sector.Floor);
        AddSurface(values, sector.Ceiling);

        if (sector.GhostBlock is { } ghostBlock)
        {
            values.Add(1);
            AddSurface(values, ghostBlock.Floor);
            AddSurface(values, ghostBlock.Ceiling);
            values.Add(ghostBlock.HasWallHalf ? 1 : 0);
        }
        else
        {
            values.Add(0);
        }

        AddPortal(values, sector.WallPortal, slots);
        AddPortal(values, sector.FloorPortal, slots);
        AddPortal(values, sector.CeilingPortal, slots);
    }

    private static void AddSurface(List<int> values, SectorSurface surface)
    {
        values.Add(surface.XnZp);
        values.Add(surface.XpZp);
        values.Add(surface.XpZn);
        values.Add(surface.XnZn);
        values.Add((int)surface.DiagonalSplit);
        values.Add(surface.SplitDirectionToggled ? 1 : 0);

        // The generator takes a ceiling from SectorSurface.Max, which includes a detached step half's own heights at the diagonal corners.
        if (surface.StepHalfDetached)
        {
            (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
            values.Add(1);
            values.Add(atLowXEnd);
            values.Add(atHighXEnd);
        }
        else
        {
            values.Add(0);
        }
    }

    private static void AddPortal(List<int> values, PortalInstance? portal, Dictionary<Room, int> slots)
    {
        if (portal is null)
        {
            values.Add(-1);
            return;
        }

        values.Add(SlotOf(portal.AdjoiningRoom, slots));
        values.Add(portal.Opacity == PortalOpacity.SolidFaces ? 1 : 0);
    }

    // A room outside the order (a room removed from the level that a stale portal still names) counts as its own value.
    private static int SlotOf(Room? room, Dictionary<Room, int> slots)
    {
        if (room is null)
            return -1;

        return slots.TryGetValue(room, out int slot) ? slot : -2;
    }
}
