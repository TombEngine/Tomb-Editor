#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>
/// Plans stairs and slopes over an area of a room: the rows of sectors across the direction of the ramp rise one after the other, from a base height to the base
/// plus the rise. The plan is checked against the movement limits of Lara and the room before anything changes.
/// </summary>
/// <remarks>
/// <para>
/// Stairs are one flat step per row: the first row is one step above the base, the last row is at the base plus the rise, so the base is the floor that Lara
/// walks up from. A step is at most <see cref="MovementProfile.StepHeight"/>, or she would climb instead of walking.
/// </para>
/// <para>
/// A slope rises evenly from the base at the low edge of the area to the base plus the rise at the high edge. Whether Lara walks on it or slides is the
/// rule of the engine (<see cref="SectorRules.SlideRule"/>): she slides on more than two clicks over one sector, in TombEngine from 36 degrees on.
/// </para>
/// <para>
/// Without a base height, the ramp starts from the floor just before the first row (the highest corner on the edge it touches), or, when a wall or the border
/// is there, from the lowest floor corner of the first row.
/// </para>
/// </remarks>
public static class RampPlanner
{
    /// <summary>Plans stairs.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the stairs, in the room; open floor only.</param>
    /// <param name="up">The direction in which the stairs rise (one of the four axis directions).</param>
    /// <param name="rise">The height from the base to the top step, in world units; more than zero.</param>
    /// <param name="baseHeight">The floor height that the stairs start from, relative to the room, or <see langword="null"/> for the floor before the first row.</param>
    /// <param name="profile">The movement limits of Lara.</param>
    /// <param name="grain">The height unit of the level (<see cref="SectorRules.HeightGrain"/>).</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The area is not open floor, a step would be too high or not a whole number of clicks, the ceiling is too low, or the floor would rise above a ceiling portal.</exception>
    public static RampPlan Stairs(Room room, RectangleInt2 area, Direction up, int rise, int? baseHeight, MovementProfile profile, int grain)
        => Plan(room, area, up, rise, baseHeight, profile, grain, RampKind.Stairs);

    /// <summary>Plans an even slope.</summary>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the slope, in the room; open floor only.</param>
    /// <param name="up">The direction in which the slope rises (one of the four axis directions).</param>
    /// <param name="rise">The height from the low edge to the high edge, in world units; more than zero.</param>
    /// <param name="slide">Whether the slope is meant to be steep enough for Lara to slide on; otherwise it is meant to be walked.</param>
    /// <param name="baseHeight">The height of the low edge, relative to the room, or <see langword="null"/> for the floor before the first row.</param>
    /// <param name="profile">The movement limits of Lara.</param>
    /// <param name="grain">The height unit of the level (<see cref="SectorRules.HeightGrain"/>).</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The area is not open floor, the slope is not of the kind asked for, the rise is not a whole number of clicks per row, the ceiling is too low, or the floor would rise above a ceiling portal.</exception>
    public static RampPlan Slope(Room room, RectangleInt2 area, Direction up, int rise, bool slide, int? baseHeight, MovementProfile profile, int grain)
        => Plan(room, area, up, rise, baseHeight, profile, grain, slide ? RampKind.SlideSlope : RampKind.Slope);

    private static RampPlan Plan(Room room, RectangleInt2 area, Direction up, int rise, int? baseHeight, MovementProfile profile, int grain, RampKind kind)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rise);

        Direction down = LevelSpace.Opposite(up);

        BuildSite.RequireOpenFloor(room, area);

        int rows = up is Direction.PositiveX or Direction.NegativeX ? area.Width + 1 : area.Height + 1;
        int perRow = RisePerRow(rise, rows, kind, profile, grain, room.Level.Settings.Engine.Sectors.SlideRule);
        (int Min, int Max)? approach = BuildSite.EdgeFloor(room, area, down);
        (int Min, int Max)? exit = BuildSite.EdgeFloor(room, area, up);
        int start = baseHeight ?? approach?.Max ?? FirstRowLowest(room, area, up);

        BuildSite.RequireGrain(start, grain, "The base height");

        var floors = new List<PlannedFloor>((area.Width + 1) * (area.Height + 1));
        int leastClearance = int.MaxValue;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                int row = RowOf(area, up, x, z);
                int low = start + row * perRow;
                FloorCorners corners = kind == RampKind.Stairs ? FloorCorners.Flat(low + perRow) : Rising(up, low, low + perRow);
                BuildSite.RequireBelowCeilingPortal(room, x, z, corners);

                int clearance = BuildSite.Clearance(room.Sectors[x, z], corners);

                if (clearance < profile.Headroom)
                {
                    throw new BuildRefusedException(
                        $"The ceiling of {BuildSite.Name(room, x, z)} would be {clearance} units above the new floor, less than the {profile.Headroom} that Lara needs to walk there. Raise the ceiling, lower the rise or the base, or leave the sector out.");
                }

                leastClearance = Math.Min(leastClearance, clearance);
                floors.Add(new PlannedFloor(x, z, corners));
            }
        }

        string what = kind == RampKind.Stairs ? "stairs" : "slope";
        BuildSite.RequireNoRoomCut(room, area, floors.Min(static floor => floor.Corners.Min), room.GetLowestCorner(area), what, "Raise the base, or move it.");

        int top = start + rise;
        int entry = kind == RampKind.Stairs ? start + perRow : start;
        List<string> notes = Notes(room, area, approach, exit, entry, top, start, profile);

        return new RampPlan(new FloorPlan(area, floors), kind, up, rows, perRow, start, top, approach?.Max, exit?.Max, leastClearance, notes);
    }

    // The rise of one row, checked against the kind of ramp: a step Lara walks, a slope she walks, or a slope she slides on.
    private static int RisePerRow(int rise, int rows, RampKind kind, MovementProfile profile, int grain, Sector.SlopeCalculationMode slideRule)
    {
        int unit = rows * Math.Max(grain, 1);

        if (rise % unit != 0)
        {
            int lower = rise / unit * unit;
            string choices = lower > 0 ? $"{lower} or {lower + unit}" : $"{unit}";

            throw new BuildRefusedException(
                $"A rise of {rise} units does not divide into {rows} equal rows{(grain > 1 ? " of whole clicks" : string.Empty)}. Pass a rise such as {choices}, or change the length of the area.");
        }

        int perRow = rise / rows;

        bool steep = new SurfaceShape(perRow, perRow, 0, 0, DiagonalSplit.None, false).IsSteep(slideRule);
        string slides = slideRule == Sector.SlopeCalculationMode.TombEngine ? "that is 36 degrees steep or more" : $"that rises more than {2 * Level.FullClickHeight} over a sector";

        switch (kind)
        {
            case RampKind.Stairs when perRow > profile.StepHeight:
                throw new BuildRefusedException(
                    $"Each of the {rows} steps would be {perRow} units high, more than the {profile.StepHeight} that Lara walks up; she would have to climb. Make the area longer or the rise smaller (build.ledge makes a climb).");

            case RampKind.Slope when steep:
                throw new BuildRefusedException(
                    $"The slope would rise {perRow} units over each sector; Lara slides on a floor {slides}. Make the area longer or the rise smaller, or ask for a slide.");

            case RampKind.SlideSlope when !steep:
                throw new BuildRefusedException(
                    $"The slope would rise only {perRow} units over each sector; Lara slides only on a floor {slides}. Make the area shorter or the rise bigger, or ask for a walkable slope.");
        }

        return perRow;
    }

    private static List<string> Notes(Room room, RectangleInt2 area, (int Min, int Max)? approach, (int Min, int Max)? exit, int entry, int top, int start, MovementProfile profile)
    {
        var notes = new List<string>();

        if (approach is { } before)
        {
            if (before.Min != before.Max)
                notes.Add($"The floor before the first row is uneven, from {before.Min} to {before.Max} units.");

            AddChange(notes, "From the floor before the first row onto the first row", entry - before.Max, profile);
        }
        else
        {
            notes.Add($"A wall or the border is before the first row, so the ramp starts at {start} units.");
        }

        if (exit is { } after)
        {
            AddChange(notes, "From the top onto the floor past the last row", after.Min - top, profile);

            if (after.Max != after.Min)
                AddChange(notes, "From the top onto the highest floor past the last row", after.Max - top, profile);
        }
        else
        {
            notes.Add("A wall or the border is past the last row.");
        }

        int objects = BuildSite.CountObjectsIn(room, area);

        if (objects > 0)
            notes.Add($"{objects} objects stand in the area and keep their heights; move them onto the new floor (objects.move).");

        return notes;
    }

    private static void AddChange(List<string> notes, string where, int rise, MovementProfile profile)
    {
        if (FloorChanges.Of(rise, profile) is not (FloorChange.Level or FloorChange.Step))
            notes.Add($"{where} is {FloorChanges.Describe(rise, profile)}.");
    }

    // The lowest floor corner of the row of the area that the ramp starts with.
    private static int FirstRowLowest(Room room, RectangleInt2 area, Direction up)
    {
        int lowest = int.MaxValue;

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (RowOf(area, up, x, z) == 0)
                    lowest = Math.Min(lowest, room.Sectors[x, z].Floor.Min);
            }
        }

        return lowest;
    }

    // The number of rows between a sector and the low edge of the area, counted toward the rising direction.
    private static int RowOf(RectangleInt2 area, Direction up, int x, int z) => up switch
    {
        Direction.PositiveX => x - area.X0,
        Direction.NegativeX => area.X1 - x,
        Direction.PositiveZ => z - area.Y0,
        Direction.NegativeZ => area.Y1 - z,
        _ => throw new ArgumentOutOfRangeException(nameof(up), up, "A ramp rises toward one of the four axis directions.")
    };

    // A floor that rises from low to high toward a direction: the two corners on the rising side are high.
    private static FloorCorners Rising(Direction up, int low, int high) => up switch
    {
        Direction.PositiveX => new FloorCorners(XnZp: low, XpZp: high, XpZn: high, XnZn: low),
        Direction.NegativeX => new FloorCorners(XnZp: high, XpZp: low, XpZn: low, XnZn: high),
        Direction.PositiveZ => new FloorCorners(XnZp: high, XpZp: high, XpZn: low, XnZn: low),
        _ => new FloorCorners(XnZp: low, XpZp: low, XpZn: high, XnZn: high)
    };
}
