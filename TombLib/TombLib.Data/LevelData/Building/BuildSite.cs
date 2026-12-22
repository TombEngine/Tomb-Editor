#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>The checks and measures of the sectors of a room that the building blocks share.</summary>
public static class BuildSite
{
    /// <summary>
    /// Gets the unit that the heights of a level are whole multiples of: one click (256 units) for the classic engines, whose floor data holds heights in clicks
    /// (<c>Clicks.FromWorld</c> in the floor data of the level compiler rounds every height to a click), and one unit for TombEngine.
    /// </summary>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The unit, in world units.</returns>
    public static int HeightGrainOf(TRVersion.Game game)
        => game == TRVersion.Game.TombEngine ? 1 : Level.FullClickHeight;

    /// <summary>Gets the slot of a room in its level, or <c>-1</c> when the room is in no level.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The slot.</returns>
    public static int SlotOf(Room room)
        => room.Level is { } level ? Array.IndexOf(level.Rooms, room) : -1;

    /// <summary>Names a sector of a room for a message: <c>(x, z) of room n</c>.</summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The sector on X.</param>
    /// <param name="z">The sector on Z.</param>
    /// <returns>The words.</returns>
    public static string Name(Room room, int x, int z)
        => $"sector ({x}, {z}) of room {SlotOf(room)}";

    /// <summary>
    /// Checks that a height is a whole number of the height unit of the level.
    /// </summary>
    /// <param name="value">The height or the rise, in world units.</param>
    /// <param name="grain">The unit (<see cref="HeightGrainOf"/>).</param>
    /// <param name="what">What the value is, for the message.</param>
    /// <exception cref="BuildRefusedException">The value is not a whole number of the unit.</exception>
    public static void RequireGrain(int value, int grain, string what)
    {
        if (GrainProblem(value, grain, what) is { } problem)
            throw new BuildRefusedException(problem);
    }

    /// <summary>Gets what is wrong with a height that is not a whole number of the height unit of the level, with the nearest heights that are.</summary>
    /// <param name="value">The height or the rise, in world units.</param>
    /// <param name="grain">The unit (<see cref="HeightGrainOf"/>).</param>
    /// <param name="what">What the value is, for the message.</param>
    /// <returns>The message, or <see langword="null"/> when the value is fine.</returns>
    public static string? GrainProblem(int value, int grain, string what)
    {
        if (value % grain == 0)
            return null;

        int below = (int)Math.Floor((double)value / grain) * grain;

        return $"{what} is {value} units, which is not a whole number of clicks ({grain} units): the engine of the level holds heights in clicks, so what is drawn at another height collides "
            + $"at a whole click, and Lara sinks into it or floats over it. The nearest whole clicks are {below} and {below + grain} units.";
    }

    /// <summary>
    /// Checks that every sector of an area is open floor that a block can reshape: inside the border walls, no wall, no floor portal, no ghost block and no
    /// diagonal floor step.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors, in the room.</param>
    /// <exception cref="BuildRefusedException">A sector is not open floor; the message names the first one and why.</exception>
    public static void RequireOpenFloor(Room room, RectangleInt2 area)
    {
        RectangleInt2 interior = new(1, 1, room.NumXSectors - 2, room.NumZSectors - 2);

        if (!interior.Contains(area))
            throw new BuildRefusedException($"The area ({area.X0}, {area.Y0})-({area.X1}, {area.Y1}) reaches the border walls of room {SlotOf(room)}: keep it within ({interior.X0}, {interior.Y0})-({interior.X1}, {interior.Y1}).");

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                Sector sector = room.Sectors[x, z];
                string? problem = sector switch
                {
                    { IsAnyWall: true } => "is a wall",
                    { FloorPortal: not null } => "has a floor portal",
                    { HasGhostBlock: true } => "has a ghost block",
                    _ when sector.Floor.DiagonalSplit != DiagonalSplit.None => "has a diagonal floor step",
                    _ => null
                };

                if (problem is not null)
                    throw new BuildRefusedException($"The {Name(room, x, z)} {problem}; a block reshapes open floor only. Leave it out of the area.");
            }
        }
    }

    /// <summary>
    /// Checks that a planned floor stays at or below the ceiling of a sector under a ceiling portal: the ceiling there is the plane of the portal, and a floor cannot rise
    /// through it into the room above (the editor would clamp it to the plane). Under a solid ceiling the headroom check of the planner refuses such a floor.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="x">The x of the sector.</param>
    /// <param name="z">The z of the sector.</param>
    /// <param name="floor">The planned floor, relative to the room.</param>
    /// <exception cref="BuildRefusedException">A corner of the floor is above the ceiling portal.</exception>
    public static void RequireBelowCeilingPortal(Room room, int x, int z, FloorCorners floor)
    {
        Sector sector = room.Sectors[x, z];

        if (sector.CeilingPortal is null)
            return;

        int over = Math.Max(
            Math.Max(floor.XnZp - sector.Ceiling.XnZp, floor.XpZp - sector.Ceiling.XpZp),
            Math.Max(floor.XpZn - sector.Ceiling.XpZn, floor.XnZn - sector.Ceiling.XnZn));

        if (over > 0)
        {
            throw new BuildRefusedException(
                $"The new floor of {Name(room, x, z)} would rise {over} units above its ceiling portal (at {sector.Ceiling.Min}), into the room above; a floor cannot rise through a portal. "
                + "Make it lower, or leave the sector out.");
        }
    }

    /// <summary>
    /// Gets the room between a floor and the ceiling of a sector: the least of the four corners. A ceiling portal opens the sector upward, so its room has no
    /// limit here; the planners keep the floor at or below the portal with <see cref="RequireBelowCeilingPortal"/>.
    /// </summary>
    /// <param name="sector">The sector.</param>
    /// <param name="floor">The floor, relative to the room.</param>
    /// <returns>The clearance in world units, or <see cref="int.MaxValue"/> under a ceiling portal.</returns>
    public static int Clearance(Sector sector, FloorCorners floor)
    {
        if (sector.CeilingPortal is not null)
            return int.MaxValue;

        return Math.Min(
            Math.Min(sector.Ceiling.XnZp - floor.XnZp, sector.Ceiling.XpZp - floor.XpZp),
            Math.Min(sector.Ceiling.XpZn - floor.XpZn, sector.Ceiling.XnZn - floor.XnZn));
    }

    /// <summary>Gets the current floor of a sector.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns>The corners, relative to the room.</returns>
    public static FloorCorners FloorOf(Sector sector)
        => new(sector.Floor.XnZp, sector.Floor.XpZp, sector.Floor.XpZn, sector.Floor.XnZn);

    /// <summary>
    /// Gets the heights of the floor next to one side of an area: of the open sectors just outside the area on that side, the corners on their edge that touches the
    /// area. Sectors outside the room and walls are left out.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, in the room.</param>
    /// <param name="side">The side of the area (one of the four axis directions).</param>
    /// <returns>The lowest and the highest of those corners, relative to the room, or <see langword="null"/> when no open sector is there.</returns>
    public static (int Min, int Max)? EdgeFloor(Room room, RectangleInt2 area, Direction side)
    {
        RectangleInt2 strip = side switch
        {
            Direction.PositiveX => new RectangleInt2(area.X1 + 1, area.Y0, area.X1 + 1, area.Y1),
            Direction.NegativeX => new RectangleInt2(area.X0 - 1, area.Y0, area.X0 - 1, area.Y1),
            Direction.PositiveZ => new RectangleInt2(area.X0, area.Y1 + 1, area.X1, area.Y1 + 1),
            Direction.NegativeZ => new RectangleInt2(area.X0, area.Y0 - 1, area.X1, area.Y0 - 1),
            _ => throw new ArgumentOutOfRangeException(nameof(side), side, "A side of an area is one of the four axis directions.")
        };

        var heights = new List<int>();

        foreach (Sector sector in OpenSectors(room, strip))
        {
            // The corners of the edge that faces the area, which is on the side opposite to where the strip lies.
            heights.AddRange(side switch
            {
                Direction.PositiveX => [sector.Floor.XnZp, sector.Floor.XnZn],
                Direction.NegativeX => [sector.Floor.XpZp, sector.Floor.XpZn],
                Direction.PositiveZ => [sector.Floor.XnZn, sector.Floor.XpZn],
                _ => [sector.Floor.XnZp, sector.Floor.XpZp]
            });
        }

        return heights.Count == 0 ? null : (heights.Min(), heights.Max());
    }

    /// <summary>Gets the lowest and the highest floor corners of the open sectors around an area (the ring of sectors that touch it, corners included).</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, in the room.</param>
    /// <returns>The heights, relative to the room, or <see langword="null"/> when no open sector is around the area.</returns>
    public static (int Min, int Max)? RimFloor(Room room, RectangleInt2 area)
    {
        RectangleInt2 ring = area.Inflate(1).Intersect(room.LocalArea);
        var rim = new List<Sector>();

        for (int x = ring.X0; x <= ring.X1; x++)
        {
            for (int z = ring.Y0; z <= ring.Y1; z++)
            {
                if (!area.Contains(new VectorInt2(x, z)) && !room.Sectors[x, z].IsAnyWall)
                    rim.Add(room.Sectors[x, z]);
            }
        }

        return rim.Count == 0 ? null : (rim.Min(static sector => sector.Floor.Min), rim.Max(static sector => sector.Floor.Max));
    }

    /// <summary>Gets the open sectors of an area that lie in a room: no walls, no sectors outside the room.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, which may reach outside the room.</param>
    /// <returns>The sectors.</returns>
    public static IEnumerable<Sector> OpenSectors(Room room, RectangleInt2 area)
    {
        RectangleInt2 inside = area.Intersect(room.LocalArea);

        for (int x = inside.X0; x <= inside.X1; x++)
        {
            for (int z = inside.Y0; z <= inside.Y1; z++)
            {
                if (!room.Sectors[x, z].IsAnyWall)
                    yield return room.Sectors[x, z];
            }
        }
    }

    /// <summary>Gets the position-based objects of a room that stand in an area.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The area, in the room.</param>
    /// <returns>The number of objects.</returns>
    public static int CountObjectsIn(Room room, RectangleInt2 area)
    {
        return room.Objects.Count(instance =>
        {
            int x = (int)Math.Floor(instance.Position.X / Level.SectorSizeUnit);
            int z = (int)Math.Floor(instance.Position.Z / Level.SectorSizeUnit);

            return area.Contains(new VectorInt2(x, z));
        });
    }

    /// <summary>Gets the lowest floor corner and the highest ceiling corner of a room in world units, over its open sectors, or of its whole interior when all are walls.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The world heights.</returns>
    public static (int Bottom, int Top) WorldExtent(Room room)
        => (room.Position.Y + room.GetLowestCorner(), room.Position.Y + room.GetHighestCorner());

    /// <summary>Gets the interior of a room (its sectors inside the border walls) in world sectors.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The world area.</returns>
    public static RectangleInt2 WorldInterior(Room room)
        => new(room.Position.X + 1, room.Position.Z + 1, room.Position.X + room.NumXSectors - 2, room.Position.Z + room.NumZSectors - 2);

    /// <summary>
    /// Checks that a floor lowered below the current floor of its room does not reach into the space of another room below it, which is how a block that goes down
    /// would cut into a room under this one.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the block, in the room.</param>
    /// <param name="bottom">The lowest height of the new floor, relative to the room.</param>
    /// <param name="top">The lowest height of the current floor of the area, relative to the room.</param>
    /// <param name="what">What the block is, for the message: pit, stairs or slope.</param>
    /// <param name="advice">What to change, for the message.</param>
    /// <exception cref="BuildRefusedException">The new floor reaches into the space of another room.</exception>
    public static void RequireNoRoomCut(Room room, RectangleInt2 area, int bottom, int top, string what, string advice)
    {
        if (bottom >= top || room.Level is not { } level)
            return;

        var worldArea = new RectangleInt2(room.Position.X + area.X0, room.Position.Z + area.Y0, room.Position.X + area.X1, room.Position.Z + area.Y1);
        IReadOnlyList<int> cut = RoomsCutBy(level, worldArea, room.Position.Y + bottom, room.Position.Y + top, [room]);

        if (cut.Count > 0)
            throw new BuildRefusedException($"The {what} would reach into the space of room {string.Join(", room ", cut)}. {advice}");
    }

    /// <summary>
    /// Finds the rooms whose open space a box would cut into: rooms whose interior shares world sectors with the box and whose height range overlaps the box.
    /// Flip rooms are judged by their base rooms, and touching is no overlap.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="worldArea">The world sectors of the box.</param>
    /// <param name="bottom">The world height of the bottom of the box.</param>
    /// <param name="top">The world height of the top of the box.</param>
    /// <param name="except">The rooms that the box may share space with (their flip rooms too).</param>
    /// <returns>The slots of the rooms that the box cuts into.</returns>
    public static IReadOnlyList<int> RoomsCutBy(Level level, RectangleInt2 worldArea, int bottom, int top, IEnumerable<Room> except)
    {
        HashSet<Room> allowed = [.. except.SelectMany(static room => room.Versions)];
        var slots = new List<int>();

        for (int slot = 0; slot < level.Rooms.Length; slot++)
        {
            Room? room = level.Rooms[slot];

            if (room is null || room.AlternateBaseRoom is not null || allowed.Contains(room) || !WorldInterior(room).Intersects(worldArea))
                continue;

            (int roomBottom, int roomTop) = WorldExtent(room);

            if (bottom < roomTop && top > roomBottom)
                slots.Add(slot);
        }

        return slots;
    }
}
