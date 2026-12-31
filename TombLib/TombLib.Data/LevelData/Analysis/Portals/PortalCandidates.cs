#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Portals;

/// <summary>
/// Finds the rooms that a new portal could connect a room to.
/// </summary>
public static class PortalCandidates
{
    /// <summary>
    /// Finds the rooms that a portal over an area of a room could lead to, with the direction of the portal for each. A room that touches the area in two ways is listed once for each.
    /// </summary>
    /// <remarks>
    /// A floor or ceiling portal leads to a room above or below the area. A wall portal leads only to a room whose facing wall lies right behind the wall of the area (the two rooms
    /// overlap by their two wall rows), because the other side of the portal goes on that wall. It does not go on a corner of that room, which belongs to two walls.
    /// </remarks>
    /// <param name="level">The level of the room.</param>
    /// <param name="room">The room of the portal.</param>
    /// <param name="area">The sectors of the portal, in the coordinates of the room.</param>
    /// <returns>The direction and the room of each candidate.</returns>
    public static List<Tuple<PortalDirection, Room>> Find(Level level, Room room, RectangleInt2 area)
        => Find(level.ExistingRooms, room, area);

    /// <summary>Finds which of some rooms a portal over an area of a room could lead to, as <see cref="Find(Level, Room, RectangleInt2)"/> does for all rooms of a level.</summary>
    /// <param name="neighborRooms">The rooms to look at.</param>
    /// <param name="room">The room of the portal.</param>
    /// <param name="area">The sectors of the portal, in the coordinates of the room.</param>
    /// <returns>The direction and the room of each candidate.</returns>
    public static List<Tuple<PortalDirection, Room>> Find(IEnumerable<Room> neighborRooms, Room room, RectangleInt2 area)
    {
        // Check vertical space
        int floorLevel = int.MaxValue;
        int ceilingLevel = int.MinValue;
        for (int y = area.Y0; y <= area.Y1 + 1; ++y)
            for (int x = area.X0; x <= area.X1 + 1; ++x)
            {
                floorLevel = room.GetHeightsAtPoint(x, y, SectorVerticalPart.QA).Select(v => v + room.Position.Y).Concat(new int[] { floorLevel }).Min();
                ceilingLevel = room.GetHeightsAtPoint(x, y, SectorVerticalPart.WS).Select(v => v + room.Position.Y).Concat(new int[] { ceilingLevel }).Max();
            }

        // Check for possible candidates ...
        List<Tuple<PortalDirection, Room>> candidates = new List<Tuple<PortalDirection, Room>>();
        if (floorLevel != int.MaxValue && ceilingLevel != int.MinValue)
        {
            bool couldBeFloorCeilingPortal = false;
            if (new RectangleInt2(1, 1, room.NumXSectors - 2, room.NumZSectors - 2).Contains(area))
                for (int z = area.Y0; z <= area.Y1; ++z)
                    for (int x = area.X0; x <= area.X1; ++x)
                        if (!room.Sectors[x, z].IsAnyWall)
                            couldBeFloorCeilingPortal = true;

            foreach (var neighborRoom in neighborRooms)
            {
                // Don't make a portal to the room itself
                // Don't list alternate rooms as seperate candidates
                if (neighborRoom == room || neighborRoom == room.AlternateOpposite || neighborRoom.AlternateBaseRoom is not null)
                    continue;
                RectangleInt2 neighborArea = area + (room.SectorPos - neighborRoom.SectorPos);
                if (!new RectangleInt2(0, 0, neighborRoom.NumXSectors - 1, neighborRoom.NumZSectors - 1).Contains(neighborArea))
                    continue;

                // Check if they vertically touch
                int neighborFloorLevel = int.MaxValue;
                int neighborCeilingLevel = int.MinValue;
                for (int y = neighborArea.Y0; y <= neighborArea.Y1 + 1; ++y)
                    for (int x = neighborArea.X0; x <= neighborArea.X1 + 1; ++x)
                    {
                        neighborFloorLevel = neighborRoom.GetHeightsAtPoint(x, y, SectorVerticalPart.QA).Select(v => v + neighborRoom.Position.Y).Concat(new int[] { neighborFloorLevel }).Min();
                        neighborCeilingLevel = neighborRoom.GetHeightsAtPoint(x, y, SectorVerticalPart.WS).Select(v => v + neighborRoom.Position.Y).Concat(new int[] { neighborCeilingLevel }).Max();
                        if (neighborRoom.AlternateOpposite is not null)
                        {
                            neighborFloorLevel = neighborRoom.AlternateOpposite.GetHeightsAtPoint(x, y, SectorVerticalPart.QA).Select(v => v + neighborRoom.AlternateOpposite.Position.Y).Concat(new int[] { neighborFloorLevel }).Min();
                            neighborCeilingLevel = neighborRoom.AlternateOpposite.GetHeightsAtPoint(x, y, SectorVerticalPart.WS).Select(v => v + neighborRoom.AlternateOpposite.Position.Y).Concat(new int[] { neighborCeilingLevel }).Max();
                        }
                    }
                if (neighborFloorLevel == int.MaxValue || neighborCeilingLevel == int.MinValue)
                    continue;
                if (!(floorLevel <= neighborCeilingLevel && ceilingLevel >= neighborFloorLevel))
                    continue;

                // Decide on a direction
                if (couldBeFloorCeilingPortal &&
                    new RectangleInt2(1, 1, neighborRoom.NumXSectors - 2, neighborRoom.NumZSectors - 2).Contains(neighborArea))
                {
                    if (Math.Abs(neighborCeilingLevel - floorLevel) <
                        Math.Abs(neighborFloorLevel - ceilingLevel))
                    { // Consider floor portal
                        candidates.Add(new Tuple<PortalDirection, Room>(PortalDirection.Floor, neighborRoom));
                    }
                    else
                    { // Consider ceiling portal
                        candidates.Add(new Tuple<PortalDirection, Room>(PortalDirection.Ceiling, neighborRoom));
                    }
                }
                foreach (PortalDirection wall in WallsOf(room, area))
                {
                    if (FacesOppositeWall(wall, neighborArea, neighborRoom))
                        candidates.Add(new Tuple<PortalDirection, Room>(wall, neighborRoom));
                }
            }
        }

        return candidates;
    }

    // The walls of the room that the area lies on: one row of sectors along an outer edge.
    private static IEnumerable<PortalDirection> WallsOf(Room room, RectangleInt2 area)
    {
        if (area.Width == 0 && area.X0 == 0)
            yield return PortalDirection.WallNegativeX;

        if (area.Width == 0 && area.X0 == room.NumXSectors - 1)
            yield return PortalDirection.WallPositiveX;

        if (area.Height == 0 && area.Y0 == 0)
            yield return PortalDirection.WallNegativeZ;

        if (area.Height == 0 && area.Y0 == room.NumZSectors - 1)
            yield return PortalDirection.WallPositiveZ;
    }

    // Whether the other side of a wall portal lies on the facing wall of the other room, where the portal code puts it: the wall row of each room covers the
    // last row of sectors inside the other. An area anywhere else in the other room has no wall there to open, and one over a corner would open the corner.
    private static bool FacesOppositeWall(PortalDirection wall, RectangleInt2 neighborArea, Room neighborRoom)
    {
        RectangleInt2 opposite = PortalInstance.GetOppositePortalArea(wall, neighborArea);
        bool isBetweenCornersOnX = opposite.X0 > 0 && opposite.X1 < neighborRoom.NumXSectors - 1;
        bool isBetweenCornersOnZ = opposite.Y0 > 0 && opposite.Y1 < neighborRoom.NumZSectors - 1;

        return wall switch
        {
            PortalDirection.WallNegativeX => opposite.X0 == neighborRoom.NumXSectors - 1 && isBetweenCornersOnZ,
            PortalDirection.WallPositiveX => opposite.X0 == 0 && isBetweenCornersOnZ,
            PortalDirection.WallNegativeZ => opposite.Y0 == neighborRoom.NumZSectors - 1 && isBetweenCornersOnX,
            PortalDirection.WallPositiveZ => opposite.Y0 == 0 && isBetweenCornersOnX,
            _ => false
        };
    }
}
