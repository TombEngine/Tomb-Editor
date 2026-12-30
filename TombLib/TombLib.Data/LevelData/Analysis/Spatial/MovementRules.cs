#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>
/// Judges the moves of Lara between neighbouring places of a level by a movement profile: walking, crawling, climbing, ladders, drops and swimming.
/// </summary>
/// <remarks>
/// <para>
/// A place is a sector where Lara can be: a sector with a floor that she stands on (<see cref="LevelSpace.Settle"/> lets her fall through portals to it),
/// or a sector of a water room. A move goes from a place across one side of its sector; heights are compared in the middle of that side, so a sloped
/// floor counts with its height at the side. The room of a place reaches up through ceiling portals to the first solid ceiling (<see cref="LevelSpace.Stack"/>).
/// </para>
/// <para>
/// The rules, all with the heights of the profile: a step up or down no higher than <see cref="MovementProfile.StepHeight"/> is walked, or crawled where
/// the room is too low to stand; a higher floor up to <see cref="MovementProfile.ClimbHeight"/> is climbed when the ceiling over Lara is above it and the
/// room on top is high enough; a climbable wall on her side (a climb flag of her sector toward it) takes her up any height; a lower floor is a drop when
/// she falls no more than <see cref="MovementProfile.SafeDropHeight"/>, or a climb down a climbable wall at its foot. She cannot go up from a slope she
/// slides on, nor across its upper side, and she never steps onto a deadly sector. Water is entered from any height and left onto a floor no higher above the surface than
/// <see cref="MovementProfile.WaterExitHeight"/>. The decks of the space (<see cref="LevelSpace.Lay"/>) are places of their own, and a ceiling for those below. Monkey swings, ropes, poles, other
/// objects (doors, blocks) and flip maps are not taken into account.
/// </para>
/// </remarks>
/// <param name="space">The open space of the level.</param>
/// <param name="profile">The movement limits.</param>
public sealed class MovementRules(LevelSpace space, MovementProfile profile)
{
    /// <summary>
    /// The longest fall that Lara survives with full health, in world units. The speed of a fall grows by 6 a frame up to 128 and by 1 after it; a landing takes health above a speed of 140, more with every unit, and all of
    /// it from 154 on. That is the same in every engine (<c>LaraLandedBad</c> of TR2 to TR5, <c>game/lara/col/jump.c</c> of TRX, <c>DoLaraFallDamage</c> of TombEngine), and 4521 units is the way to the speed of 153.
    /// </summary>
    public const int SurvivedFall = 4521;

    private static readonly Vector2 s_center = new(0.5f, 0.5f);
    private static readonly Vector2[] s_samples = [new(0.5f, 0.5f), new(0.0f, 0.0f), new(1.0f, 0.0f), new(0.0f, 1.0f), new(1.0f, 1.0f)];

    /// <summary>Gets the open space of the level.</summary>
    public LevelSpace Space
        => space;

    /// <summary>Gets the movement limits.</summary>
    public MovementProfile Profile
        => profile;

    /// <summary>Gets how far Lara jumps by the movement limits.</summary>
    public JumpLimits Jumps { get; } = new(profile);

    /// <summary>Gets whether a place kills Lara: its floor burns, is lava or is electrified.</summary>
    /// <param name="place">The place.</param>
    /// <returns><see langword="true"/> for a deadly place.</returns>
    public static bool IsDeadly(RoomCell place)
        => place.Deck is null && IsDeadly(place.Sector);

    /// <summary>Gets whether the floor of a sector kills Lara: it burns, is lava or is electrified.</summary>
    /// <param name="sector">The sector.</param>
    /// <returns><see langword="true"/> for a deadly sector.</returns>
    public static bool IsDeadly(Sector sector)
        => (sector.Flags & (SectorFlags.DeathFire | SectorFlags.DeathLava | SectorFlags.DeathElectricity)) != 0;

    /// <summary>Gets whether Lara slides on the floor of a place. She wades in quicksand and does not slide there.</summary>
    /// <param name="place">The place.</param>
    /// <returns><see langword="true"/> for a slope she slides on.</returns>
    public static bool IsSlope(RoomCell place)
        => place.Deck is { } deck ? deck.IsSteep : !place.IsWater && place.Room.Properties.Type != RoomType.Quicksand && !place.Sector.HasCollisionWall && place.Floor.IsSteep(SlideRuleOf(place));

    /// <summary>
    /// Gets whether the floor of a place is a slope that Lara slides on and rises toward one side. She never gets across that side: the engines let her slide in the first
    /// frame on the slope, and a jump out of a slide goes the way she slides (<c>Lara_Col_TestSlide</c> of TRX, <c>CanSlide</c> of TombEngine).
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="direction">The side, one of the four axis directions.</param>
    /// <returns><see langword="true"/> when the slope rises toward the side, and not more along it.</returns>
    public static bool SlidesAwayFrom(RoomCell place, Direction direction)
    {
        if (!IsSlope(place))
            return false;

        // The floor can be two planes, but the middle of a side and the points close to the line from there to the middle of the sector are on one of them.
        Vector2 side = LevelSpace.EdgeMiddle(direction);
        Vector2 inward = (s_center - side) * 0.5f;
        Vector2 inner = side + inward;
        Vector2 beside = inner + new Vector2(inward.Y, inward.X) * 0.1f;

        float rise = PerSector(place.FloorAt(side.X, side.Y) - place.FloorAt(inner.X, inner.Y), side, inner);
        float sideways = MathF.Abs(PerSector(place.FloorAt(beside.X, beside.Y) - place.FloorAt(inner.X, inner.Y), beside, inner));

        return rise > 0.0f && rise >= sideways && SectorSurface.IsSlide(rise, sideways, SlideRuleOf(place));

        static float PerSector(float difference, Vector2 first, Vector2 second)
            => difference / Vector2.Distance(first, second);
    }

    /// <summary>Gets whether a place has a climbable wall on one side.</summary>
    /// <param name="place">The place.</param>
    /// <param name="direction">The side.</param>
    /// <returns><see langword="true"/> when the wall on that side is climbable.</returns>
    public static bool HasClimbableWall(RoomCell place, Direction direction)
    {
        SectorFlags flag = direction switch
        {
            Direction.PositiveZ => SectorFlags.ClimbPositiveZ,
            Direction.NegativeZ => SectorFlags.ClimbNegativeZ,
            Direction.PositiveX => SectorFlags.ClimbPositiveX,
            Direction.NegativeX => SectorFlags.ClimbNegativeX,
            _ => SectorFlags.None
        };

        return flag != SectorFlags.None && (place.Sector.Flags & flag) != 0;
    }

    /// <summary>Gets the floor and the ceiling of a place at a point, the ceiling through open ceiling portals, up to the first deck.</summary>
    /// <param name="place">The place.</param>
    /// <param name="point">The point, as fractions of the sector.</param>
    /// <returns>The world heights of the floor and the ceiling.</returns>
    public (float Floor, float Ceiling) HeightsAt(RoomCell place, Vector2 point)
        => (place.FloorAt(point.X, point.Y), space.CeilingOver(place, space.Stack(place), point.X, point.Y));

    /// <summary>Gets the least room between the floor and the ceiling of a place, over its middle and its corners that are not in a wall.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The room, in world units.</returns>
    public float Clearance(RoomCell place)
    {
        IReadOnlyList<RoomCell> stack = space.Stack(place);
        float least = float.MaxValue;

        foreach (Vector2 point in s_samples)
        {
            if (!place.IsSolidAt(point.X, point.Y))
                least = Math.Min(least, space.CeilingOver(place, stack, point.X, point.Y) - place.FloorAt(point.X, point.Y));
        }

        return least == float.MaxValue ? 0.0f : least;
    }

    /// <summary>Gets the clearance in the middle of a place.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The room, in world units.</returns>
    public float CenterClearance(RoomCell place)
    {
        (float floor, float ceiling) = HeightsAt(place, s_center);

        return ceiling - floor;
    }

    /// <summary>
    /// Judges the moves from a place across one side of its sector. The sector next to it can hold more than one place (a floor in the room, and a ledge
    /// in the room above that Lara reaches through a ceiling portal, or a deck), so the answer has one move for each, or one wall when there is none.
    /// </summary>
    /// <param name="place">The place.</param>
    /// <param name="direction">The side, one of the four axis directions.</param>
    /// <returns>The moves, the one from the sector of the place itself first.</returns>
    public IReadOnlyList<Move> MovesToward(RoomCell place, Direction direction)
    {
        IReadOnlyList<RoomCell> stack = space.Stack(place);
        var moves = new List<Move>();
        var reached = new HashSet<RoomCell>();

        foreach (RoomCell cell in stack)
        {
            if (space.Step(cell, direction) is not { } next)
                continue;

            foreach (RoomCell target in space.SupportsOf(next))
            {
                if (reached.Add(target))
                    moves.Add(Judge(place, stack, target, direction));
            }
        }

        return moves.Count > 0 ? moves : [new Move(place, null, direction, MoveKind.Wall, 0.0f, 0.0f)];
    }

    /// <summary>Gets the move from a place across one side that tells the most: the first one Lara can make, or else the first one.</summary>
    /// <param name="place">The place.</param>
    /// <param name="direction">The side, one of the four axis directions.</param>
    /// <returns>The move.</returns>
    public Move BestToward(RoomCell place, Direction direction)
    {
        IReadOnlyList<Move> moves = MovesToward(place, direction);

        return moves.FirstOrDefault(static move => move.Kind.IsPassable()) ?? moves[0];
    }

    /// <summary>Gets the moves straight up and down through water from a place in water.</summary>
    /// <param name="place">The place.</param>
    /// <returns>The moves; none for a place on a floor.</returns>
    public IEnumerable<Move> VerticalMoves(RoomCell place)
    {
        if (!place.IsWater)
            yield break;

        if (space.BelowWhole(place) is { IsWater: true } below)
            yield return new Move(place, below, Direction.None, MoveKind.Swim, below.FloorAt(0.5f, 0.5f) - place.FloorAt(0.5f, 0.5f), place.CeilingAt(0.5f, 0.5f) - below.FloorAt(0.5f, 0.5f));

        if (space.AboveWhole(place) is { IsWater: true } above)
            yield return new Move(place, above, Direction.None, MoveKind.Swim, above.FloorAt(0.5f, 0.5f) - place.FloorAt(0.5f, 0.5f), above.CeilingAt(0.5f, 0.5f) - place.FloorAt(0.5f, 0.5f));
    }

    private Move Judge(RoomCell place, IReadOnlyList<RoomCell> stack, RoomCell target, Direction direction)
    {
        Vector2 edge = LevelSpace.EdgeMiddle(direction);
        Vector2 near = LevelSpace.EdgeMiddle(LevelSpace.Opposite(direction));

        var side = new Side(
            place.FloorAt(edge.X, edge.Y),
            space.CeilingOver(place, stack, edge.X, edge.Y),
            target.FloorAt(near.X, near.Y),
            space.CeilingOver(target, space.Stack(target), near.X, near.Y));

        return place.IsWater ? JudgeFromWater(place, stack, target, direction, side, edge) : JudgeFromFloor(place, target, direction, side);
    }

    private Move JudgeFromWater(RoomCell place, IReadOnlyList<RoomCell> stack, RoomCell target, Direction direction, Side side, Vector2 edge)
    {
        if (target.IsWater)
        {
            Vector2 near = LevelSpace.EdgeMiddle(LevelSpace.Opposite(direction));
            float overlap = Math.Min(side.Ceiling, side.TargetCeiling) - Math.Max(side.Floor, side.TargetFloor);

            // Two pools whose surfaces meet join above the water too; below it, the water spaces must overlap.
            float waterOverlap = Math.Min(place.CeilingAt(edge.X, edge.Y), target.CeilingAt(near.X, near.Y)) - Math.Max(side.Floor, side.TargetFloor);
            float opening = Math.Max(overlap, waterOverlap);

            return Make(place, target, direction, opening >= profile.SwimHeight ? MoveKind.Swim : MoveKind.TooLow, side.Rise, opening);
        }

        if (stack.Count == 1)
            return Make(place, target, direction, MoveKind.NoSurface, side.Rise, 0.0f);

        float surface = place.CeilingAt(edge.X, edge.Y);
        float rise = side.TargetFloor - surface;
        float room = Math.Min(side.Ceiling, side.TargetCeiling) - Math.Max(side.TargetFloor, surface);

        if (rise > profile.WaterExitHeight)
            return Make(place, target, direction, MoveKind.TooHigh, rise, room);

        if (IsDeadly(target))
            return Make(place, target, direction, MoveKind.Deadly, rise, room);

        bool fits = room >= profile.LeastHeight && Clearance(target) >= profile.LeastHeight;

        return Make(place, target, direction, fits ? MoveKind.LeaveWater : MoveKind.TooLow, rise, room);
    }

    private Move JudgeFromFloor(RoomCell place, RoomCell target, Direction direction, Side side)
    {
        float rise = side.Rise;
        float opening = Math.Min(side.Ceiling, side.TargetCeiling) - Math.Max(side.Floor, side.TargetFloor);

        if (SlidesAwayFrom(place, direction))
            return Make(place, target, direction, MoveKind.Slope, rise, opening);

        if (target.IsWater)
        {
            float room = Math.Min(side.Ceiling, side.TargetCeiling) - side.Floor;

            if (rise > profile.StepHeight)
                return Make(place, target, direction, MoveKind.TooHigh, rise, room);

            return Make(place, target, direction, room >= profile.LeastHeight ? MoveKind.EnterWater : MoveKind.TooLow, rise, room);
        }

        if (IsDeadly(target))
            return Make(place, target, direction, MoveKind.Deadly, rise, opening);

        float targetRoom = Clearance(target);

        if (Math.Abs(rise) <= profile.StepHeight)
        {
            if (IsSlope(place) && rise > 0.0f)
                return Make(place, target, direction, MoveKind.Slope, rise, opening);

            if (opening >= profile.Headroom && targetRoom >= profile.Headroom)
                return Make(place, target, direction, MoveKind.Walk, rise, opening);

            bool crawls = profile.CanCrawl && opening >= profile.CrawlHeight && targetRoom >= profile.CrawlHeight;

            return Make(place, target, direction, crawls ? MoveKind.Crawl : MoveKind.TooLow, rise, opening);
        }

        return rise > 0.0f ? JudgeClimb(place, target, direction, side, targetRoom) : JudgeDrop(place, target, direction, side, targetRoom);
    }

    private Move JudgeClimb(RoomCell place, RoomCell target, Direction direction, Side side, float targetRoom)
    {
        float rise = side.Rise;
        float top = Math.Min(side.Ceiling, side.TargetCeiling) - side.TargetFloor;

        if (IsSlope(place))
            return Make(place, target, direction, MoveKind.Slope, rise, top);

        bool ladder = HasClimbableWall(place, direction);

        if (rise > profile.ClimbHeight && !ladder)
            return Make(place, target, direction, MoveKind.TooHigh, rise, top);

        // The ceiling over Lara must be above the ledge, or she has no room to pull up or to jump and grab it (M_HasHeadClearance in TRX game/lara/col/vault.c).
        if (side.Ceiling < side.TargetFloor || top < profile.LeastHeight || targetRoom < profile.LeastHeight)
            return Make(place, target, direction, MoveKind.TooLow, rise, top);

        return Make(place, target, direction, rise > profile.ClimbHeight ? MoveKind.Ladder : MoveKind.Climb, rise, top);
    }

    private Move JudgeDrop(RoomCell place, RoomCell target, Direction direction, Side side, float targetRoom)
    {
        float rise = side.Rise;
        float room = Math.Min(side.Ceiling, side.TargetCeiling) - side.Floor;

        if (room < profile.LeastHeight || targetRoom < profile.LeastHeight)
            return Make(place, target, direction, MoveKind.TooLow, rise, room);

        if (-rise <= profile.SafeDropHeight)
            return Make(place, target, direction, MoveKind.Drop, rise, room);

        return Make(place, target, direction, HasClimbableWall(target, LevelSpace.Opposite(direction)) ? MoveKind.Ladder : MoveKind.Fall, rise, room);
    }

    private static Sector.SlopeCalculationMode SlideRuleOf(RoomCell place)
        => place.Room.Level.Settings.Engine.Sectors.SlideRule;

    private static Move Make(RoomCell place, RoomCell target, Direction direction, MoveKind kind, float rise, float opening)
        => new(place, target, direction, kind, rise, opening);

    // The heights at the side that a move crosses: the floor and the ceiling of the place, and those of the target, all world units.
    private readonly record struct Side(float Floor, float Ceiling, float TargetFloor, float TargetCeiling)
    {
        public float Rise
            => TargetFloor - Floor;
    }
}
