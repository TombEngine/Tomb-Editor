using TombLib;
using TombLib.LevelData;

namespace TombEditor.Rooms;

/// <summary>Where a new room at a side of a room is and how large it is, so that a portal over the chosen sectors connects both.</summary>
/// <param name="Position">The position of the new room.</param>
/// <param name="Size">The size of the new room, in sectors with its border walls.</param>
/// <param name="Height">The height of the ceiling of the new room.</param>
/// <param name="PortalArea">The sectors of the new room that the portal is over.</param>
/// <param name="WallArea">The sectors of the new room without the row or the column that holds a portal in a wall.</param>
/// <param name="Place">Where the new room is, in words that follow "dug".</param>
public sealed record AdjoiningRoomPlan(VectorInt3 Position, VectorInt2 Size, int Height, RectangleInt2 PortalArea, RectangleInt2 WallArea, string Place)
{
    /// <summary>Tells whether sectors touch the wall at a side of a room, which a new room at that side needs.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors.</param>
    /// <param name="direction">The side; the floor and the ceiling need no wall.</param>
    /// <returns><see langword="true"/> when the first or the last row or column of the area is the wall.</returns>
    public static bool TouchesWall(Room room, RectangleInt2 area, PortalDirection direction)
        => direction switch
        {
            PortalDirection.WallNegativeX => area.Start.X == 0 || area.End.X == 0,
            PortalDirection.WallPositiveX => area.Start.X == room.NumXSectors - 1 || area.End.X == room.NumXSectors - 1,
            PortalDirection.WallNegativeZ => area.Start.Y == 0 || area.End.Y == 0,
            PortalDirection.WallPositiveZ => area.Start.Y == room.NumZSectors - 1 || area.End.Y == room.NumZSectors - 1,
            _ => true
        };

    /// <summary>Plans a room at a side of a room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="selected">The sectors that were chosen. A room above or below starts at their highest or lowest corner.</param>
    /// <param name="inside">The chosen sectors without the ones that a portal at the side cannot be over (<see cref="SectorSelection.ClampToRoom"/>).</param>
    /// <param name="direction">The side.</param>
    /// <param name="depth">How far the new room reaches from the room: in sectors at a wall, in world units above and below.</param>
    /// <returns>The plan.</returns>
    public static AdjoiningRoomPlan At(Room room, RectangleInt2 selected, SectorSelection inside, PortalDirection direction, int depth)
        => direction switch
        {
            PortalDirection.WallNegativeX or PortalDirection.WallPositiveX => AtWallOnX(room, inside, direction == PortalDirection.WallNegativeX, depth),
            PortalDirection.WallNegativeZ or PortalDirection.WallPositiveZ => AtWallOnZ(room, inside, direction == PortalDirection.WallNegativeZ, depth),
            _ => AboveOrBelow(room, selected, inside.Bounds, direction == PortalDirection.Floor, depth)
        };

    private static AdjoiningRoomPlan AtWallOnX(Room room, SectorSelection inside, bool atLowSide, int depth)
    {
        RectangleInt2 area = inside.Bounds;

        // A wall has no heights of its own, so the new room takes the ones of the sectors before it.
        if (area.Size.X == 0)
            area = new SectorSelection { Region = area.Inflate(1, 0) }.ClampToRoom(room).Value.Bounds;

        int floor = room.GetLowestCorner(area);
        var size = new VectorInt2(depth + 2, area.Size.Y + 3);

        return new AdjoiningRoomPlan(
            room.Position + new VectorInt3(atLowSide ? -depth : room.NumXSectors - 2, floor, area.Start.Y - 1),
            size,
            room.GetHighestCorner(area) - floor,
            atLowSide ? new RectangleInt2(size.X - 1, 1, size.X - 1, size.Y - 2) : new RectangleInt2(0, 1, 0, size.Y - 2),
            atLowSide ? new RectangleInt2(0, 0, size.X - 2, size.Y - 1) : new RectangleInt2(1, 0, size.X - 1, size.Y - 1),
            atLowSide ? "left" : "right");
    }

    private static AdjoiningRoomPlan AtWallOnZ(Room room, SectorSelection inside, bool atLowSide, int depth)
    {
        RectangleInt2 area = inside.Bounds;

        if (area.Size.Y == 0)
            area = new SectorSelection { Region = area.Inflate(0, 1) }.ClampToRoom(room).Value.Bounds;

        int floor = room.GetLowestCorner(area);
        var size = new VectorInt2(area.Size.X + 3, depth + 2);

        return new AdjoiningRoomPlan(
            room.Position + new VectorInt3(area.Start.X - 1, floor, atLowSide ? -depth : room.NumZSectors - 2),
            size,
            room.GetHighestCorner(area) - floor,
            atLowSide ? new RectangleInt2(1, size.Y - 1, size.X - 2, size.Y - 1) : new RectangleInt2(1, 0, size.X - 2, 0),
            atLowSide ? new RectangleInt2(0, 0, size.X - 1, size.Y - 2) : new RectangleInt2(0, 1, size.X - 1, size.Y - 1),
            atLowSide ? "back" : "in front");
    }

    private static AdjoiningRoomPlan AboveOrBelow(Room room, RectangleInt2 selected, RectangleInt2 area, bool isBelow, int depth)
    {
        var size = new VectorInt2(area.Size.X + 3, area.Size.Y + 3);
        int height = isBelow ? room.GetLowestCorner(selected) - depth : room.GetHighestCorner(selected);

        return new AdjoiningRoomPlan(
            room.Position + new VectorInt3(area.Start.X - 1, height, area.Start.Y - 1),
            size,
            depth,
            new RectangleInt2(1, 1, size.X - 2, size.Y - 2),
            new RectangleInt2(0, 0, size.X - 1, size.Y - 1),
            isBelow ? "below" : "above");
    }
}
