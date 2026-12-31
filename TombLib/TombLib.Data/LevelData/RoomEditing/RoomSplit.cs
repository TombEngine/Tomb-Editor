#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.RoomEditing;

/// <summary>Makes a room of its own out of a part of a room.</summary>
public static class RoomSplit
{
    /// <summary>
    /// Makes a new room out of an area of a room. An area that spans the room from one side to the other is cut off, with a portal between the two rooms; the sectors of any other area become
    /// walls in the old room. The objects in the area move to the new room. Call <see cref="NeighborPortals.Fixup"/> for both rooms afterwards when the room has neighbors.
    /// </summary>
    /// <param name="room">The room to split.</param>
    /// <param name="level">The level of the room.</param>
    /// <param name="area">The area in the sector coordinates of the room, with the border walls of the new room.</param>
    /// <param name="alternateOppositeSplitRoom">The room that was split off the other room of a flip room pair, to pair the new room with it.</param>
    /// <param name="replaced">Hears of each portal, trigger and ghost block of the old room that a cut copy takes the place of there, first the old one. One that is cut into several parts comes once for each.</param>
    /// <returns>The new room, which has no place in the level yet.</returns>
    public static Room Split(Room room, Level level, RectangleInt2 area, Room? alternateOppositeSplitRoom = null,
        Action<SectorBasedObjectInstance, SectorBasedObjectInstance>? replaced = null)
    {
        var newRoom = RoomCopy.Create(room, level, instance => !(instance is PositionBasedObjectInstance) && !(instance is PortalInstance));
        newRoom.Name = "Room split from " + room.Name;
        RoomArea.Resize(newRoom, level, area);

        // Setup alternate rooms
        newRoom.AlternateGroup = room.AlternateGroup;
        if (alternateOppositeSplitRoom != null)
            if (room.AlternateRoom != null)
            {
                alternateOppositeSplitRoom.AlternateBaseRoom = newRoom;
                newRoom.AlternateRoom = alternateOppositeSplitRoom;
            }
            else if (room.AlternateBaseRoom != null)
            {
                alternateOppositeSplitRoom.AlternateRoom = newRoom;
                newRoom.AlternateBaseRoom = alternateOppositeSplitRoom;
            }

        // Detect if the room was split by a straight line
        // If this is the case, resize the original room
        List<PortalInstance> portals = room.Portals.ToList();
        if (area.X0 == 0 && area.Y0 == 0 && area.X1 == room.NumXSectors - 1 && area.Y1 < room.NumZSectors - 1)
        {
            RoomArea.Resize(room, level, new RectangleInt2(area.X0, area.Y1 - 1, area.X1, room.NumZSectors - 1), replaced: replaced);
            room.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(area.X0 + 1, 0, area.X1 - 1, 0), PortalDirection.WallNegativeZ, newRoom));
            newRoom.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(area.X0 + 1, newRoom.NumZSectors - 1, area.X1 - 1, newRoom.NumZSectors - 1), PortalDirection.WallPositiveZ, room));

            // Move objects
            foreach (PortalInstance portal in portals)
                RoomArea.AddCutToArea(newRoom, level, area, portal);
            foreach (PositionBasedObjectInstance instance in room.Objects.ToList())
                if (instance.Position.Z < Level.SectorSizeUnit)
                    newRoom.MoveObjectFrom(level, room, instance);
        }
        else if (area.X0 == 0 && area.Y0 == 0 && area.X1 < room.NumXSectors - 1 && area.Y1 == room.NumZSectors - 1)
        {
            RoomArea.Resize(room, level, new RectangleInt2(area.X1 - 1, area.Y0, room.NumXSectors - 1, area.Y1), replaced: replaced);
            room.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(0, area.Y0 + 1, 0, area.Y1 - 1), PortalDirection.WallNegativeX, newRoom));
            newRoom.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(newRoom.NumXSectors - 1, area.Y0 + 1, newRoom.NumXSectors - 1, area.Y1 - 1), PortalDirection.WallPositiveX, room));

            // Move objects
            foreach (PortalInstance portal in portals)
                RoomArea.AddCutToArea(newRoom, level, area, portal);
            foreach (PositionBasedObjectInstance instance in room.Objects.ToList())
                if (instance.Position.X < Level.SectorSizeUnit)
                    newRoom.MoveObjectFrom(level, room, instance);
        }
        else if (area.X0 == 0 && area.Y0 > 0 && area.X1 == room.NumXSectors - 1 && area.Y1 == room.NumZSectors - 1)
        {
            RoomArea.Resize(room, level, new RectangleInt2(area.X0, 0, area.X1, area.Y0 + 1), replaced: replaced);
            room.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(area.X0 + 1, room.NumZSectors - 1, area.X1 - 1, room.NumZSectors - 1), PortalDirection.WallPositiveZ, newRoom));
            newRoom.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(area.X0 + 1, 0, area.X1 - 1, 0), PortalDirection.WallNegativeZ, room));

            // Move objects
            foreach (PortalInstance portal in portals)
                RoomArea.AddCutToArea(newRoom, level, area, portal);
            foreach (PositionBasedObjectInstance instance in room.Objects.ToList())
                if (instance.Position.Z > (room.NumZSectors - 1) * Level.SectorSizeUnit)
                    newRoom.MoveObjectFrom(level, room, instance);
        }
        else if (area.X0 > 0 && area.Y0 == 0 && area.X1 == room.NumXSectors - 1 && area.Y1 == room.NumZSectors - 1)
        {
            RoomArea.Resize(room, level, new RectangleInt2(0, area.Y0, area.X0 + 1, area.Y1), replaced: replaced);
            room.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(room.NumXSectors - 1, area.Y0 + 1, room.NumXSectors - 1, area.Y1 - 1), PortalDirection.WallPositiveX, newRoom));
            newRoom.AddObjectAndSingularPortal(level, new PortalInstance(new RectangleInt2(0, area.Y0 + 1, 0, area.Y1 - 1), PortalDirection.WallNegativeX, room));

            // Move objects
            foreach (PortalInstance portal in portals)
                RoomArea.AddCutToArea(newRoom, level, area, portal);
            foreach (PositionBasedObjectInstance instance in room.Objects.ToList())
                if (instance.Position.X > (room.NumXSectors - 1) * Level.SectorSizeUnit)
                    newRoom.MoveObjectFrom(level, room, instance);
        }
        else
        {
            // Resize area
            for (int z = area.Y0 + 1; z < area.Y1; ++z)
                for (int x = area.X0 + 1; x < area.X1; ++x)
                {
                    // A full wall: with the diagonal split of a step or a diagonal wall, half of the sector would stay open.
                    Sector sector = room.Sectors[x, z];
                    sector.Type = SectorType.Wall;
                    sector.Floor.DiagonalSplit = DiagonalSplit.None;
                    sector.Ceiling.DiagonalSplit = DiagonalSplit.None;
                    sector.Floor.JoinStepHalf();
                    sector.Ceiling.JoinStepHalf();
                }

            // Move objects
            Vector2 start = (area.Start + new Vector2(1, 1)) * Level.SectorSizeUnit;
            Vector2 end = (area.End - new Vector2(0, 0)) * Level.SectorSizeUnit;
            foreach (PortalInstance portal in portals)
            {
                room.RemoveObjectAndSingularPortalAndKeepAlive(level, portal);
                RectangleInt2 validPortalArea = portal.GetValidArea(area);
                foreach (PortalInstance splitPortal in portal.SplitIntoRectangles(pos => !validPortalArea.Contains(pos), new VectorInt2()))
                {
                    room.AddObjectAndSingularPortal(level, splitPortal);
                    level.ExtensionParts = level.ExtensionParts.Follow(portal, splitPortal);
                    replaced?.Invoke(portal, splitPortal);
                }
                RoomArea.AddCutToArea(newRoom, level, area, portal);
            }
            foreach (PositionBasedObjectInstance instance in room.Objects.ToList())
                if (instance.Position.X > start.X && instance.Position.Z > start.Y &&
                    instance.Position.X < end.X && instance.Position.Z < end.Y)
                    newRoom.MoveObjectFrom(level, room, instance);
        }

        newRoom.Rebuild(relight: true, highQualityLighting: true);
        room.Rebuild(relight: true, highQualityLighting: true);
        return newRoom;
    }
}
