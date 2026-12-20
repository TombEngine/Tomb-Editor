#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>
/// Plans pits and ledges: the floor of an area of a room becomes flat at a depth below, or a height above, the floor around it (the lowest floor corner of the
/// open sectors that touch the area). The plan is checked against the movement limits of Lara, the ceiling of the room and the rooms below before anything
/// changes.
/// </summary>
public static class HeightBlockPlanner
{
    /// <summary>Plans a pit.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the pit, in the room; open floor only.</param>
    /// <param name="depth">How far the bottom is below the floor around the pit, in world units; more than zero.</param>
    /// <param name="deadly">Whether the bottom kills Lara (the death flag).</param>
    /// <param name="escapable">Whether Lara must be able to climb out; the pit is refused when she could not.</param>
    /// <param name="profile">The movement limits of Lara.</param>
    /// <param name="grain">The height unit of the level (<see cref="BuildSite.HeightGrainOf"/>).</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The area is not open floor, the depth is not a whole number of clicks, the pit would cut into another room, or Lara could not climb out of a pit that must let her.</exception>
    public static PitPlan Pit(Room room, RectangleInt2 area, int depth, bool deadly, bool escapable, MovementProfile profile, int grain)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(depth);

        BuildSite.RequireOpenFloor(room, area);
        BuildSite.RequireGrain(depth, grain, "The depth");

        (int Min, int Max)? rim = BuildSite.RimFloor(room, area);
        int reference = rim?.Min ?? room.GetLowestCorner(area);
        int bottom = reference - depth;

        RequireNoRoomCut(room, area, room.Position.Y + bottom, room.Position.Y + room.GetLowestCorner(area), "pit");

        bool canClimbOut = rim is { } edge && FloorChanges.Of(edge.Min - bottom, profile) is not FloorChange.TooHigh;
        bool fallHurts = rim is { } top && FloorChanges.Of(bottom - top.Min, profile) is FloorChange.HurtingDrop;

        if (escapable && !canClimbOut)
        {
            throw new BuildRefusedException(rim is null
                ? "No open floor is around the area for Lara to climb out onto. Leave a floor around the pit, or do not ask for an escapable pit."
                : $"Lara could not climb out: the lowest floor around the pit would be {depth} units above the bottom, more than the {profile.ClimbHeight} she climbs. Make the pit shallower, or do not ask for an escapable pit.");
        }

        var notes = new List<string>();

        if (deadly)
            notes.Add("The bottom kills Lara: its sectors have the death flag.");
        else if (fallHurts)
            notes.Add($"A fall into the pit hurts Lara: it is deeper than the {profile.SafeDropHeight} units she drops without harm.");

        if (!canClimbOut && rim is not null)
            notes.Add($"Lara cannot climb out: the floor around the pit is more than the {profile.ClimbHeight} units she climbs above the bottom.");

        if (rim is null)
            notes.Add("No open floor is around the area, so the depth is measured from the lowest floor corner of the area.");

        AddObjectNote(notes, room, area);

        FloorPlan floor = Flat(area, bottom, deadly ? SectorFlags.DeathFire : SectorFlags.None);

        return new PitPlan(floor, reference, bottom, rim?.Min, rim?.Max, canClimbOut, fallHurts, deadly, notes);
    }

    /// <summary>Plans a ledge: a raised block of floor.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the ledge, in the room; open floor only.</param>
    /// <param name="height">How far the top is above the floor around the ledge, in world units; more than zero.</param>
    /// <param name="reachable">Whether Lara must be able to get onto the ledge from the floor around it; the ledge is refused when she could not.</param>
    /// <param name="profile">The movement limits of Lara.</param>
    /// <param name="grain">The height unit of the level (<see cref="BuildSite.HeightGrainOf"/>).</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The area is not open floor, the height is not a whole number of clicks, the room over the top is less than Lara needs, or a ledge that must be reached is too high.</exception>
    public static LedgePlan Ledge(Room room, RectangleInt2 area, int height, bool reachable, MovementProfile profile, int grain)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        BuildSite.RequireOpenFloor(room, area);
        BuildSite.RequireGrain(height, grain, "The height");

        (int Min, int Max)? rim = BuildSite.RimFloor(room, area);
        int reference = rim?.Min ?? room.GetLowestCorner(area);
        int top = reference + height;
        FloorChange getUp = FloorChanges.Of(height, profile);

        if (reachable && getUp is FloorChange.TooHigh)
        {
            throw new BuildRefusedException(
                $"The ledge would be {height} units above the floor around it, more than the {profile.ClimbHeight} that Lara climbs. Make it lower, or say that it need not be reached from the floor (a ledge that Lara reaches from above or by a jump).");
        }

        int clearance = LeastClearance(room, area, top);

        if (clearance < profile.LeastHeight)
        {
            throw new BuildRefusedException(
                $"The ceiling would be {clearance} units above the top of the ledge, less than the {profile.LeastHeight} that Lara needs {(profile.CanCrawl ? "to crawl" : "to stand")} there. Make the ledge lower or raise the ceiling first.");
        }

        bool crawl = clearance < profile.Headroom;
        var notes = new List<string>();

        if (getUp is FloorChange.Step)
            notes.Add("The ledge is no higher than a step, so Lara walks onto it.");

        if (crawl)
            notes.Add($"Lara has to crawl on top: the ceiling is {clearance} units above it, less than the {profile.Headroom} she stands in.");

        if (rim is null)
            notes.Add("No open floor is around the area, so the height is measured from the lowest floor corner of the area.");

        AddObjectNote(notes, room, area);

        return new LedgePlan(Flat(area, top, SectorFlags.None), reference, top, clearance, crawl, getUp, notes);
    }

    private static FloorPlan Flat(RectangleInt2 area, int height, SectorFlags flags)
    {
        var floors = new List<PlannedFloor>((area.Width + 1) * (area.Height + 1));

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                floors.Add(new PlannedFloor(x, z, FloorCorners.Flat(height)));
        }

        return new FloorPlan(area, floors, flags);
    }

    private static int LeastClearance(Room room, RectangleInt2 area, int height)
    {
        int least = int.MaxValue;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
                least = Math.Min(least, BuildSite.Clearance(room.Sectors[x, z], FloorCorners.Flat(height)));
        }

        return least;
    }

    // A pit goes below the floor of its room, where the space of a room below may be.
    private static void RequireNoRoomCut(Room room, RectangleInt2 area, int worldBottom, int worldTop, string what)
    {
        if (room.Level is not { } level)
            return;

        var worldArea = new RectangleInt2(room.Position.X + area.X0, room.Position.Z + area.Y0, room.Position.X + area.X1, room.Position.Z + area.Y1);
        IReadOnlyList<int> cut = BuildSite.RoomsCutBy(level, worldArea, worldBottom, worldTop, [room]);

        if (cut.Count > 0)
            throw new BuildRefusedException($"The {what} would reach into the space of room {string.Join(", room ", cut)}. Make it shallower, or move it.");
    }

    private static void AddObjectNote(List<string> notes, Room room, RectangleInt2 area)
    {
        int objects = BuildSite.CountObjectsIn(room, area);

        if (objects > 0)
            notes.Add($"{objects} objects stand in the area and keep their heights; move them onto the new floor (objects.move).");
    }
}
