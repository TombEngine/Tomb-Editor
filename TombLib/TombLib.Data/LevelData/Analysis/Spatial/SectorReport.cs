#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>How Lara can be in a place.</summary>
public enum Stance
{
    /// <summary>She stands: the room is at least the headroom.</summary>
    Stands,

    /// <summary>She only crawls: the room is lower than the headroom but enough to crawl.</summary>
    Crawls,

    /// <summary>The room is too low for her even to crawl.</summary>
    TooLow,

    /// <summary>She swims: the place is in water.</summary>
    Swims
}

/// <summary>The room and the step heights of a sector, as Lara meets them.</summary>
/// <param name="Sector">The sector that was asked about.</param>
/// <param name="Place">The place Lara is in at that sector: the sector itself, or the floor or water below it that she falls to through floor portals.</param>
/// <param name="FloorCenter">The world height of the floor in the middle of the place.</param>
/// <param name="FloorLowest">The world height of the lowest corner of the floor, the corners of a detached step half included.</param>
/// <param name="FloorHighest">The world height of the highest corner of the floor, the corners of a detached step half included.</param>
/// <param name="FloorStepHalf">The world heights of a detached step half of the floor at its two diagonal corners, or <see langword="null"/>.</param>
/// <param name="CeilingCenter">The world height of the ceiling in the middle, through open ceiling portals.</param>
/// <param name="CeilingLowest">The world height of the lowest corner of that ceiling, the corners of a detached step half included.</param>
/// <param name="CeilingHighest">The world height of the highest corner of that ceiling, the corners of a detached step half included.</param>
/// <param name="CeilingStepHalf">The world heights of a detached step half of that ceiling at its two diagonal corners, or <see langword="null"/>.</param>
/// <param name="Clearance">The least room between floor and ceiling over the middle and the corners, in world units.</param>
/// <param name="Stance">Whether Lara stands, crawls or swims there, or cannot fit.</param>
/// <param name="Slope">Whether the floor is steep enough for Lara to slide.</param>
/// <param name="Deadly">Whether the floor kills Lara.</param>
/// <param name="Sides">The best move across each side, in the order +Z, +X, -Z, -X.</param>
/// <param name="Vertical">The moves straight up and down through water.</param>
public sealed record SectorReport(
    RoomCell Sector,
    RoomCell Place,
    float FloorCenter,
    float FloorLowest,
    float FloorHighest,
    StepHalfHeights? FloorStepHalf,
    float CeilingCenter,
    float CeilingLowest,
    float CeilingHighest,
    StepHalfHeights? CeilingStepHalf,
    float Clearance,
    Stance Stance,
    bool Slope,
    bool Deadly,
    IReadOnlyList<Move> Sides,
    IReadOnlyList<Move> Vertical)
{
    /// <summary>Reads a sector by the movement rules.</summary>
    /// <param name="rules">The movement rules, with the space of the level and the profile.</param>
    /// <param name="sector">An open sector of a room.</param>
    /// <returns>The report.</returns>
    public static SectorReport Read(MovementRules rules, RoomCell sector)
    {
        RoomCell place = rules.Space.Settle(sector);
        RoomCell top = rules.Space.Stack(place)[^1];
        float clearance = rules.Clearance(place);
        MovementProfile profile = rules.Profile;

        Stance stance;

        if (place.IsWater)
            stance = Stance.Swims;
        else if (clearance >= profile.Headroom)
            stance = Stance.Stands;
        else if (profile.CanCrawl && clearance >= profile.CrawlHeight)
            stance = Stance.Crawls;
        else
            stance = Stance.TooLow;

        int floorBase = place.Room.Position.Y;
        int ceilingBase = top.Room.Position.Y;
        SurfaceShape floor = place.Floor;
        SurfaceShape ceiling = top.Ceiling;

        return new SectorReport(
            sector,
            place,
            place.FloorAt(0.5f, 0.5f),
            floorBase + floor.Min,
            floorBase + floor.Max,
            floor.StepHalf?.Offset(floorBase),
            top.CeilingAt(0.5f, 0.5f),
            ceilingBase + ceiling.Min,
            ceilingBase + ceiling.Max,
            ceiling.StepHalf?.Offset(ceilingBase),
            clearance,
            stance,
            MovementRules.IsSlope(place),
            MovementRules.IsDeadly(place),
            [.. LevelSpace.AxisDirections.Select(direction => rules.BestToward(place, direction))],
            [.. rules.VerticalMoves(place)]);
    }
}
