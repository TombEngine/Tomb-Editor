#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>
/// Plans a straight corridor between two rooms that face each other across a gap along X or Z: a new room with a flat floor and ceiling, joined to both
/// rooms by wall portals. The plan is checked against the movement limits of Lara, the rooms it joins and the other rooms of the level before anything changes.
/// </summary>
public static class CorridorPlanner
{
    /// <summary>Plans a corridor.</summary>
    /// <param name="from">The first room, which the corridor starts from; not a flip room.</param>
    /// <param name="to">The second room; not a flip room.</param>
    /// <param name="width">The number of open sectors of the corridor across its way; at least one.</param>
    /// <param name="height">The room between the floor and the ceiling of the corridor, in world units.</param>
    /// <param name="floor">The world height of the floor of the corridor, or <see langword="null"/> for the floor of the first room in front of it.</param>
    /// <param name="at">The first sector of the corridor across its way, in the coordinates of the first room (Z for a corridor along X, X for one along Z), or <see langword="null"/> for the middle of where the rooms face each other.</param>
    /// <param name="profile">The movement limits of Lara.</param>
    /// <param name="grain">The height unit of the level (<see cref="SectorRules.HeightGrain"/>).</param>
    /// <param name="maxRoomSectors">The most sectors that a room may have on a side, border walls included.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The rooms do not face each other across a gap, the corridor does not fit, or Lara could not get through it.</exception>
    public static CorridorPlan Plan(Room from, Room to, int width, int height, int? floor, int? at, MovementProfile profile, int grain, int maxRoomSectors)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Level level = from.Level ?? throw new ArgumentException("The room is in no level.", nameof(from));
        int fromSlot = BuildSite.SlotOf(from);
        int toSlot = BuildSite.SlotOf(to);
        Frame frame = Frame.Between(from, to, fromSlot, toSlot);
        int depth = frame.Gap + 2;

        // The rows where both rooms are open on the axis across the corridor.
        int lo = Math.Max(frame.Across(from) + 1, frame.Across(to) + 1);
        int hi = Math.Min(frame.Across(from) + frame.SizeAcross(from) - 2, frame.Across(to) + frame.SizeAcross(to) - 2);
        int facing = hi - lo + 1;

        if (facing < width)
        {
            throw new BuildRefusedException(facing <= 0
                ? $"Rooms {fromSlot} and {toSlot} do not face each other: their open sectors share no row across the way from one to the other."
                : $"Rooms {fromSlot} and {toSlot} face each other over {facing} sectors only, fewer than the width {width}.");
        }

        int first = at is { } given ? frame.Across(from) + given : lo + (facing - width) / 2;

        if (first < lo || first + width - 1 > hi)
        {
            throw new BuildRefusedException(
                $"A corridor {width} wide at {at} does not fit where the rooms face each other: in the coordinates of room {fromSlot}, start it from {lo - frame.Across(from)} to {hi - width + 1 - frame.Across(from)}.");
        }

        if (depth + 2 > maxRoomSectors || width + 2 > maxRoomSectors)
            throw new BuildRefusedException($"The corridor room would be {depth + 2} by {width + 2} sectors with its border walls, more than the {maxRoomSectors} that a room may have on a side.");

        int fromInner = frame.Positive ? frame.SizeAlong(from) - 2 : 1;
        int toInner = frame.Positive ? 1 : frame.SizeAlong(to) - 2;
        RectangleInt2 fromStrip = frame.Rect(frame.Positive ? frame.SizeAlong(from) - 1 : 0, first - frame.Across(from), width);
        RectangleInt2 toStrip = frame.Rect(frame.Positive ? 0 : frame.SizeAlong(to) - 1, first - frame.Across(to), width);
        RectangleInt2 farStrip = frame.Rect(frame.Positive ? depth + 1 : 0, 1, width);

        RequireFreeBorder(from, fromStrip);
        RequireFreeBorder(to, toStrip);

        (int fromFloor, int fromCeiling) = Opening(from, frame.Rect(fromInner, first - frame.Across(from), width));
        (int toFloor, int toCeiling) = Opening(to, frame.Rect(toInner, first - frame.Across(to), width));
        int floorHeight = floor ?? fromFloor;
        int ceilingHeight = floorHeight + height;

        BuildSite.RequireGrain(floorHeight, grain, "The floor height");
        BuildSite.RequireGrain(height, grain, "The height");

        if (height < profile.LeastHeight)
            throw new BuildRefusedException($"A corridor {height} units high is lower than the {profile.LeastHeight} that Lara needs {(profile.CanCrawl ? "to crawl" : "to walk")} through it.");

        RequireReachable(fromSlot, floorHeight - fromFloor, fromFloor, profile);
        RequireReachable(toSlot, toFloor - floorHeight, toFloor, profile);

        int fromOpening = Math.Min(fromCeiling, ceilingHeight) - Math.Max(fromFloor, floorHeight);
        int toOpening = Math.Min(toCeiling, ceilingHeight) - Math.Max(toFloor, floorHeight);

        RequireOpening(fromSlot, fromOpening, profile);
        RequireOpening(toSlot, toOpening, profile);

        int corridorAlong = frame.Positive ? frame.Along(from) + frame.SizeAlong(from) - 2 : frame.Along(from) - depth;
        VectorInt2 position = frame.Point(corridorAlong, first - 1);
        RectangleInt2 interior = frame.Rect(corridorAlong + 1, first, width, depth);
        IReadOnlyList<int> cut = BuildSite.RoomsCutBy(level, interior, floorHeight, ceilingHeight, [from, to]);

        if (cut.Count > 0)
            throw new BuildRefusedException($"The corridor would run through the space of room {string.Join(", room ", cut)}. Pass another floor height or place across the way, or move the rooms.");

        bool crawl = height < profile.Headroom;
        var notes = new List<string>();

        if (crawl)
            notes.Add($"The corridor is a crawlspace: {height} units is less than the {profile.Headroom} that Lara stands in.");

        AddChange(notes, $"Into the corridor from room {fromSlot}", floorHeight - fromFloor, profile);
        AddChange(notes, $"From the corridor into room {toSlot}", toFloor - floorHeight, profile);

        (int sizeX, int sizeZ) = frame.AlongX ? (depth + 2, width + 2) : (width + 2, depth + 2);

        return new CorridorPlan(
            frame.Direction, depth, width, position, sizeX, sizeZ, fromStrip, toStrip, farStrip,
            floorHeight, ceilingHeight, fromFloor, toFloor, fromOpening, toOpening, crawl, notes);
    }

    private static void RequireFreeBorder(Room room, RectangleInt2 strip)
    {
        for (int x = strip.X0; x <= strip.X1; x++)
        {
            for (int z = strip.Y0; z <= strip.Y1; z++)
            {
                if (room.Sectors[x, z].WallPortal is not null)
                    throw new BuildRefusedException($"The {BuildSite.Name(room, x, z)} has a wall portal already, where the corridor would join the room. Pass another place across the way.");
            }
        }
    }

    // The floor and the ceiling of the open sectors in front of the corridor, in world heights: the highest floor corner and the lowest ceiling corner.
    private static (int Floor, int Ceiling) Opening(Room room, RectangleInt2 inner)
    {
        int floor = int.MinValue;
        int ceiling = int.MaxValue;

        for (int x = inner.X0; x <= inner.X1; x++)
        {
            for (int z = inner.Y0; z <= inner.Y1; z++)
            {
                Sector sector = room.Sectors[x, z];

                if (sector.IsAnyWall)
                    throw new BuildRefusedException($"The {BuildSite.Name(room, x, z)} in front of the corridor is a wall. Open it first, or pass another place across the way.");

                floor = Math.Max(floor, sector.Floor.Max);
                ceiling = sector.CeilingPortal is null ? Math.Min(ceiling, sector.Ceiling.Min) : ceiling;
            }
        }

        return (room.Position.Y + floor, ceiling == int.MaxValue ? int.MaxValue : room.Position.Y + ceiling);
    }

    private static void RequireReachable(int slot, int rise, int roomFloor, MovementProfile profile)
    {
        if (Math.Abs(rise) > profile.ClimbHeight)
        {
            throw new BuildRefusedException(
                $"The floor of the corridor would be {Math.Abs(rise)} units {(rise > 0 ? "above" : "below")} the floor of room {slot} in front of it, more than the {profile.ClimbHeight} that Lara climbs. Pass a floor height from {roomFloor - profile.ClimbHeight} to {roomFloor + profile.ClimbHeight}, or reshape the floor of the room there.");
        }
    }

    private static void RequireOpening(int slot, int opening, MovementProfile profile)
    {
        if (opening < profile.LeastHeight)
        {
            throw new BuildRefusedException(
                $"The opening between room {slot} and the corridor would be {Math.Max(opening, 0)} units high, less than the {profile.LeastHeight} that Lara needs. Pass another floor height or a taller corridor, or raise the ceiling of the room there.");
        }
    }

    private static void AddChange(List<string> notes, string where, int rise, MovementProfile profile)
    {
        if (rise != 0)
            notes.Add($"{where} is {FloorChanges.Describe(rise, profile)}.");
    }

    // The two rooms seen along the axis of the corridor: "along" runs from the first room to the second, "across" is the other axis.
    private sealed class Frame
    {
        private Frame(bool alongX, bool positive, int gap)
        {
            AlongX = alongX;
            Positive = positive;
            Gap = gap;
        }

        public bool AlongX { get; }

        public bool Positive { get; }

        // The number of world sectors between the border walls of the two rooms: -1 when the borders lie on one another.
        public int Gap { get; }

        public Direction Direction
            => AlongX ? (Positive ? Direction.PositiveX : Direction.NegativeX) : (Positive ? Direction.PositiveZ : Direction.NegativeZ);

        public static Frame Between(Room from, Room to, int fromSlot, int toSlot)
        {
            int gapX = Math.Max(After(from.Position.X, from.NumXSectors, to.Position.X), After(to.Position.X, to.NumXSectors, from.Position.X));
            int gapZ = Math.Max(After(from.Position.Z, from.NumZSectors, to.Position.Z), After(to.Position.Z, to.NumZSectors, from.Position.Z));
            bool apartX = gapX >= -2;
            bool apartZ = gapZ >= -2;

            if (apartX && apartZ)
                throw new BuildRefusedException($"Rooms {fromSlot} and {toSlot} are apart on both X and Z. A corridor runs straight along X or Z: move a room so the two face each other.");

            if (!apartX && !apartZ)
                throw new BuildRefusedException($"Rooms {fromSlot} and {toSlot} overlap on X and on Z, so there is no gap for a corridor between them.");

            int gap = apartX ? gapX : gapZ;

            if (gap == -2)
                throw new BuildRefusedException($"Rooms {fromSlot} and {toSlot} touch already (their border walls overlap). Join them with a portal instead (build.connect-rooms).");

            bool positive = apartX ? After(from.Position.X, from.NumXSectors, to.Position.X) == gap : After(from.Position.Z, from.NumZSectors, to.Position.Z) == gap;

            return new Frame(apartX, positive, gap);
        }

        public int Along(Room room)
            => AlongX ? room.Position.X : room.Position.Z;

        public int Across(Room room)
            => AlongX ? room.Position.Z : room.Position.X;

        public int SizeAlong(Room room)
            => AlongX ? room.NumXSectors : room.NumZSectors;

        public int SizeAcross(Room room)
            => AlongX ? room.NumZSectors : room.NumXSectors;

        public VectorInt2 Point(int along, int across)
            => AlongX ? new VectorInt2(along, across) : new VectorInt2(across, along);

        // A rectangle of sectors that starts at an along and an across coordinate, with a size across and along.
        public RectangleInt2 Rect(int along, int across, int sizeAcross, int sizeAlong = 1)
        {
            VectorInt2 start = Point(along, across);
            VectorInt2 end = Point(along + sizeAlong - 1, across + sizeAcross - 1);

            return new RectangleInt2(start, end);
        }

        // The number of sectors from the end of the first span to the start of the second.
        private static int After(int start, int size, int otherStart)
            => otherStart - (start + size);
    }
}
