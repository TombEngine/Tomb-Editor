#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Features.Panel3D.ObjectBrush;

/// <summary>
/// The floor under the object brush: its height, the sectors that objects can stand on and the rooms that the brush reaches through portals. Places are X and Z in the coordinates of a room.
/// </summary>
internal static class BrushFloor
{
    /// <summary>Gets the sector of a place.</summary>
    /// <param name="place">The place in a room.</param>
    /// <returns>The sector in the room.</returns>
    public static VectorInt2 SectorOf(Vector2 place)
        => new((int)(place.X / Level.SectorSizeUnit), (int)(place.Y / Level.SectorSizeUnit));

    /// <summary>Gets the height of the floor at a place, between the corners of its sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="place">The place in the room.</param>
    /// <returns>The height in the room, or <see langword="null"/> where no floor is.</returns>
    public static float? GetHeight(Room room, Vector2 place)
    {
        VectorInt2 position = SectorOf(place);

        if (room.GetSectorTry(position) is not { IsAnyWall: false } sector)
            return null;

        float x = place.X / Level.SectorSizeUnit - position.X;
        float z = place.Y / Level.SectorSizeUnit - position.Y;

        return sector.Floor.XnZn * (1 - x) * (1 - z) +
            sector.Floor.XpZn * x * (1 - z) +
            sector.Floor.XnZp * (1 - x) * z +
            sector.Floor.XpZp * x * z;
    }

    /// <summary>
    /// Goes from the side of a step onto the floor above. The side lies on the edge between two sectors, and the one that the ray goes into has that floor. Where it has none, as at a wall or at a step
    /// behind a door, the place is on the floor before the side.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="side">The place on the side, in the level.</param>
    /// <param name="direction">The direction of the ray that hits the side.</param>
    /// <returns>The place one unit behind or before the side, in the level.</returns>
    public static Vector3 GoOntoStep(Room room, Vector3 side, Vector3 direction)
    {
        var step = new Vector3(Math.Sign(direction.X), 0.0f, Math.Sign(direction.Z));
        Vector3 above = side + step - room.WorldPos;

        return GetHeight(room, new Vector2(above.X, above.Z)) is null ? side - step : side + step;
    }

    /// <summary>Gets the height at which an object stands on the lowest floor under the corners of its box.</summary>
    /// <param name="room">The room.</param>
    /// <param name="place">The place of the object in the room.</param>
    /// <param name="rotation">The rotation of the object, in degrees.</param>
    /// <param name="scale">The scale of the object.</param>
    /// <param name="box">The box around the object.</param>
    /// <returns>The height in the room, or <see langword="null"/> when a corner is over no floor.</returns>
    public static float? GetHeight(Room room, Vector2 place, float rotation, float scale, BoundingBox box)
    {
        // One unit less on each side, because a corner on the edge of a sector can fall into the next one.
        Vector2 min = new Vector2(box.Minimum.X * scale, box.Minimum.Z * scale) + Vector2.One;
        Vector2 max = new Vector2(box.Maximum.X * scale, box.Maximum.Z * scale) - Vector2.One;
        ReadOnlySpan<Vector2> corners = [new(min.X, min.Y), new(max.X, min.Y), new(max.X, max.Y), new(min.X, max.Y)];

        float angle = rotation * (float)(Math.PI / 180.0);
        float cos = (float)Math.Cos(angle);
        float sin = (float)Math.Sin(angle);
        float lowest = float.MaxValue;

        foreach (Vector2 corner in corners)
        {
            var turned = new Vector2(corner.X * cos + corner.Y * sin, -corner.X * sin + corner.Y * cos);

            if (GetHeight(room, place + turned) is not { } height)
                return null;

            lowest = Math.Min(lowest, height);
        }

        return lowest - box.Maximum.Y * scale;
    }

    /// <summary>Gets whether a sector is inside the border walls of a room and no wall.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector in the room.</param>
    /// <returns>Whether an object can stand there.</returns>
    public static bool IsFloor(Room room, VectorInt2 sector)
        => sector.X >= 1 && sector.Y >= 1 && sector.X < room.NumXSectors - 1 && sector.Y < room.NumZSectors - 1 &&
            room.GetSectorTry(sector) is { IsAnyWall: false };

    /// <summary>Finds the room in which an object lands that falls at a place: the room below when the whole sector is a portal that objects fall through.</summary>
    /// <param name="room">The room.</param>
    /// <param name="place">The place in the room.</param>
    /// <returns>The room, which can be the same one, and the place in that room.</returns>
    public static (Room Room, Vector2 Place) FindLanding(Room room, Vector2 place)
    {
        VectorInt2 sector = SectorOf(place);

        if (room.GetSectorTry(sector)?.FloorPortal is not { IsTraversable: true } portal ||
            PortalConnections.OfFloor(room, sector, true).TraversableType != RoomConnectionType.FullPortal)
            return (room, place);

        Room below = portal.AdjoiningRoom;
        Vector2 placeBelow = Move(place, room, below);

        return IsFloor(below, SectorOf(placeBelow)) ? (below, placeBelow) : (room, place);
    }

    /// <summary>Gets whether the floor at a place is a portal in part only, as below a diagonal split.</summary>
    /// <param name="room">The room.</param>
    /// <param name="place">The place in the room.</param>
    /// <returns>Whether the sector is a portal in part.</returns>
    public static bool IsPartlyPortal(Room room, Vector2 place)
    {
        VectorInt2 sector = SectorOf(place);

        return room.GetSectorTry(sector)?.FloorPortal is not null &&
            PortalConnections.OfFloor(room, sector, true).TraversableType is not (RoomConnectionType.NoPortal or RoomConnectionType.FullPortal);
    }

    /// <summary>Gets the rooms that the brush reaches from a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="withNextRooms">Whether the brush reaches the next rooms too: the ones behind the walls, and the ones below that objects fall into.</param>
    /// <returns>The room, and the next rooms after it.</returns>
    public static List<Room> GetRooms(Room room, bool withNextRooms)
    {
        var rooms = new List<Room> { room };

        if (!withNextRooms)
            return rooms;

        foreach (PortalInstance portal in room.Portals)
        {
            bool isReached = portal.Direction != PortalDirection.Ceiling && (portal.Direction != PortalDirection.Floor || portal.IsTraversable);

            if (isReached && !rooms.Contains(portal.AdjoiningRoom))
                rooms.Add(portal.AdjoiningRoom);
        }

        return rooms;
    }

    /// <summary>Gets the same place in another room.</summary>
    /// <param name="place">The place in a room.</param>
    /// <param name="from">The room.</param>
    /// <param name="to">The other room.</param>
    /// <returns>The place in the other room.</returns>
    public static Vector2 Move(Vector2 place, Room from, Room to)
        => new(place.X + (from.WorldPos.X - to.WorldPos.X), place.Y + (from.WorldPos.Z - to.WorldPos.Z));
}
