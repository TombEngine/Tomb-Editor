#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>Whether a running jump gets Lara to a target.</summary>
public enum JumpOutcome
{
    /// <summary>She lands on her feet on the target, or in its water.</summary>
    Lands,

    /// <summary>She reaches the target only by grabbing its edge and pulling up.</summary>
    NeedsGrab,

    /// <summary>She does not reach the target.</summary>
    CannotReach
}

/// <summary>What keeps a jump from reaching its target.</summary>
public enum JumpObstacle
{
    /// <summary>Nothing: the jump reaches the target.</summary>
    None,

    /// <summary>A wall stands between the take-off and the target.</summary>
    Wall,

    /// <summary>A floor between the take-off and the target is higher than the take-off.</summary>
    Obstacle,

    /// <summary>A ceiling over the take-off, the gap or the target is too low: Lara has no room there, or she hits it as she rises and falls short.</summary>
    LowCeiling,

    /// <summary>The gap is longer than Lara clears even with a grab.</summary>
    TooFar,

    /// <summary>The target is higher than Lara lands on or grabs.</summary>
    TooHigh,

    /// <summary>The target has no edge to grab: the floor meets it about as high as the target, as at the top of a slope, so Lara lands short of it.</summary>
    NoEdge,

    /// <summary>The take-off is in water, where Lara cannot jump.</summary>
    InWater,

    /// <summary>The take-off is a slope that Lara slides on, and the jump goes up it.</summary>
    Slope
}

/// <summary>The answer of a jump from a take-off sector toward a target sector.</summary>
/// <param name="TakeOff">The place Lara jumps from.</param>
/// <param name="Target">The place in the target sector that the jump reaches or falls short of, or <see langword="null"/> when the jump is blocked before it.</param>
/// <param name="Outcome">Whether she lands, needs a grab or cannot reach the target.</param>
/// <param name="Obstacle">What keeps her from it, or <see cref="JumpObstacle.None"/>.</param>
/// <param name="Gap">The gap between the edge she leaves and the edge she reaches, in sectors along the line of the jump.</param>
/// <param name="GapMargin">How much longer the gap could be, in sectors, for the same outcome (for <see cref="JumpOutcome.CannotReach"/>, compared with the longest jump to a floor of this height; negative when too far).</param>
/// <param name="Rise">How much higher the floor (or the water surface) of the target is than the take-off, in world units.</param>
/// <param name="RiseMargin">How much higher the target could be, in world units, for the same outcome (for <see cref="JumpOutcome.CannotReach"/>, compared with the highest grab).</param>
/// <param name="Hurts">Whether the landing is a longer fall than Lara takes without harm.</param>
/// <param name="BlockedAt">The sector where a wall, an obstacle or a low ceiling stops the jump or cuts it short, or <see langword="null"/>.</param>
/// <param name="Front">
/// The place in front of the target, for a jump that needs a grab or falls short of its target; <see langword="null"/> for a target beside the take-off and for the other answers.
/// </param>
public sealed record JumpResult(
    RoomCell TakeOff,
    RoomCell? Target,
    JumpOutcome Outcome,
    JumpObstacle Obstacle,
    float Gap,
    float GapMargin,
    float Rise,
    float RiseMargin,
    bool Hurts,
    RoomCell? BlockedAt,
    RoomCell? Front = null)
{
    /// <summary>Gets the steps from sector to sector along the line of the jump, from the take-off to the target (<see cref="JumpReach.Path"/>).</summary>
    public IReadOnlyList<Direction> Path { get; init; } = [];
}

/// <summary>
/// Judges a running jump of Lara from a take-off sector toward a target sector by the builders' rules of thumb of a movement profile: the gap is counted
/// in sectors between the edge of the take-off and the edge of the target, along the straight line between their middles.
/// </summary>
/// <remarks>
/// <para>
/// The gap and the height of the target are judged together (<see cref="JumpLimits"/>). A jump lands when the gap is at most <see cref="MovementProfile.LandingGap"/> and the target is no more than
/// <see cref="MovementProfile.JumpLandingRise"/> above the take-off; it needs a grab when the gap is at most <see cref="MovementProfile.GrabGap"/>, the target edge is no more than
/// <see cref="MovementProfile.JumpGrabRise"/> above the take-off, and the floor in front of the target is lower where it meets the target, so there is an edge to hang
/// from. Both gaps are those to a floor one click higher; for a higher one they are shorter and for a lower one longer. An edge that lies so low that she falls too fast to grab it is landed on without a
/// grab. The edge: the engines let her grab only with 200 units of air below her feet (<c>M_TestHangJump</c> of TRX, <c>TestLaraHangJump</c> of TombEngine), which the top of a
/// slope that runs up to the target never has. The sectors in between must be open at the height of the take-off, with no floor above it and room for Lara to stand above it.
/// </para>
/// <para>
/// Where decks lie over the target sector, every one of them and the floor below them is a target of its own, and a deck on the way is in the way as a floor or a ceiling is.
/// </para>
/// <para>
/// Under a ceiling that Lara hits as she rises (<see cref="LaraJump.Hits"/>), the jump must also get across by the flight of
/// <see cref="LaraJump.Running"/>, frame by frame: the ceiling cuts it short.
/// </para>
/// <para>
/// The limits are rules of thumb: the exact reach comes from the animations of Lara in the wad (<see cref="LaraJump"/> has the numbers of the wad of the editor). A running jump also needs a run-up, which
/// is not checked.
/// </para>
/// </remarks>
public static class JumpReach
{
    /// <summary>Judges a jump from a take-off place toward a world sector.</summary>
    /// <param name="rules">The movement rules, with the space of the level and the profile.</param>
    /// <param name="takeOff">The place Lara jumps from.</param>
    /// <param name="target">The world sector she jumps to, in sectors on X and Z; not the sector of the take-off.</param>
    /// <returns>The answer: of the floors of the target sector the first one that she gets to, or else the lowest one.</returns>
    /// <exception cref="ArgumentException">The target is the sector of the take-off.</exception>
    public static JumpResult Judge(MovementRules rules, RoomCell takeOff, VectorInt2 target)
    {
        IReadOnlyList<JumpResult> jumps = JudgeEach(rules, takeOff, target);

        return jumps.FirstOrDefault(static jump => jump.Outcome != JumpOutcome.CannotReach) ?? jumps[0];
    }

    /// <summary>Judges a jump from a take-off place toward a world sector, for every floor of the sector: the one of the rooms and the decks over it.</summary>
    /// <param name="rules">The movement rules, with the space of the level and the profile.</param>
    /// <param name="takeOff">The place Lara jumps from.</param>
    /// <param name="target">The world sector she jumps to, in sectors on X and Z; not the sector of the take-off.</param>
    /// <returns>The answers, the floor of the rooms first; one for a jump that ends before the sector.</returns>
    /// <exception cref="ArgumentException">The target is the sector of the take-off.</exception>
    public static IReadOnlyList<JumpResult> JudgeEach(MovementRules rules, RoomCell takeOff, VectorInt2 target)
    {
        VectorInt2 delta = target - takeOff.WorldSector;

        if (delta.X == 0 && delta.Y == 0)
            throw new ArgumentException("A jump goes to another sector than the one it starts from.", nameof(target));

        IReadOnlyList<Direction> path = Path(delta);
        IReadOnlyList<JumpResult> jumps = Judge(rules, takeOff, delta, path);

        if (jumps[0].Target is not null)
            return jumps;

        // At a corner she can pass on either side of it.
        IReadOnlyList<Direction> other = Path(delta, zFirst: true);

        if (other.SequenceEqual(path))
            return jumps;

        IReadOnlyList<JumpResult> around = Judge(rules, takeOff, delta, other);

        return around[0].Target is null ? jumps : around;
    }

    /// <summary>Gets the gap of a jump: the length of the straight line between the middles of the two sectors, without the parts in these sectors.</summary>
    /// <param name="delta">The offset of the target from the take-off, in sectors; not zero.</param>
    /// <returns>The gap, in sectors.</returns>
    public static float GapOf(VectorInt2 delta)
    {
        int longest = Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y));

        return MathF.Sqrt(delta.X * delta.X + delta.Y * delta.Y) * (longest - 1) / longest;
    }

    private static IReadOnlyList<JumpResult> Judge(MovementRules rules, RoomCell takeOff, VectorInt2 delta, IReadOnlyList<Direction> path)
    {
        MovementProfile profile = rules.Profile;
        int longest = Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y));
        float gap = GapOf(delta);

        // The line leaves the take-off and enters the target where its longer axis crosses their sides.
        float exitU = 0.5f + 0.5f * delta.X / longest;
        float exitV = 0.5f + 0.5f * delta.Y / longest;
        float entryU = 0.5f - 0.5f * delta.X / longest;
        float entryV = 0.5f - 0.5f * delta.Y / longest;

        float takeOffFloor = takeOff.FloorAt(exitU, exitV);
        var blocked = new Blocked(takeOff, gap, profile, path);

        if (takeOff.IsWater)
            return blocked.By(JumpObstacle.InWater, null);

        if (GoesUpASlope(takeOff, delta))
            return blocked.By(JumpObstacle.Slope, null);

        float takeOffCeiling = rules.HeightsAt(takeOff, new(exitU, exitV)).Ceiling;

        if (takeOffCeiling - takeOffFloor < profile.Headroom)
            return blocked.By(JumpObstacle.LowCeiling, takeOff);

        var ceilings = new JumpCeilings(takeOff, delta, gap, takeOffFloor, takeOffCeiling);

        LevelSpace space = rules.Space;
        float flight = takeOffFloor + 1.0f;
        RoomCell? front = null;
        RoomCell current = takeOff with { Deck = null };

        for (int index = 0; index < path.Count; index++)
        {
            RoomCell from = space.Locate(current, 0.5f, 0.5f, flight) ?? current;

            if (space.Step(from, path[index]) is not { } next)
                return blocked.By(JumpObstacle.Wall, from);

            if (index == path.Count - 1)
            {
                IReadOnlyList<RoomCell> targets = space.SupportsOf(space.Locate(next, entryU, entryV, flight) ?? next);

                if (targets.Count == 1)
                    return [Land(rules, takeOff, targets[0], ceilings, takeOffFloor, front, entryU, entryV) with { Path = path }];

                // A floor under a deck that lies lower than the take-off is not under her flight.
                JumpResult[] jumps = [.. targets
                    .Where(target => rules.HeightsAt(target, new(entryU, entryV)).Ceiling > flight)
                    .Select(target => Land(rules, takeOff, target, ceilings.Copy(), takeOffFloor, front, entryU, entryV) with { Path = path })];

                return jumps.Length > 0 ? jumps : blocked.By(JumpObstacle.Obstacle, next);
            }

            if (space.Locate(next, 0.5f, 0.5f, flight) is not { } open)
            {
                bool underFloor = flight < space.ColumnAt(next, 0.5f, 0.5f).Floor;

                return blocked.By(underFloor ? JumpObstacle.Obstacle : JumpObstacle.LowCeiling, next);
            }

            (float floor, float ceiling) = space.OpeningAt(open, 0.5f, 0.5f, flight);

            if (floor > flight)
                return blocked.By(JumpObstacle.Obstacle, open);

            if (ceiling < takeOffFloor + profile.Headroom)
                return blocked.By(JumpObstacle.LowCeiling, open);

            ceilings.Add(open, ceiling);
            front = open;
            current = open;
        }

        throw new InvalidOperationException("The path of a jump ends at its target.");
    }

    /// <summary>
    /// Gets the axis steps from one sector to another along the straight line between their middles: every sector the line passes through. Where the
    /// line passes exactly through a corner, the path goes by the sector beside it on X, or by the one on Z.
    /// </summary>
    /// <param name="delta">The offset of the last sector from the first, in sectors.</param>
    /// <param name="zFirst">Whether the path goes by the sector on Z at a corner.</param>
    /// <returns>The steps, one sector each.</returns>
    public static IReadOnlyList<Direction> Path(VectorInt2 delta, bool zFirst = false)
    {
        int countX = Math.Abs(delta.X);
        int countZ = Math.Abs(delta.Y);
        Direction stepX = delta.X >= 0 ? Direction.PositiveX : Direction.NegativeX;
        Direction stepZ = delta.Y >= 0 ? Direction.PositiveZ : Direction.NegativeZ;
        var steps = new List<Direction>(countX + countZ);
        int doneX = 0;
        int doneZ = 0;

        while (doneX < countX || doneZ < countZ)
        {
            // Compare where the line crosses the next side on X and on Z, as (0.5 + done) / count, without dividing.
            long crossX = doneX < countX ? (1L + 2 * doneX) * Math.Max(countZ, 1) : long.MaxValue;
            long crossZ = doneZ < countZ ? (1L + 2 * doneZ) * Math.Max(countX, 1) : long.MaxValue;

            if (countZ == 0 || (zFirst ? crossX < crossZ : crossX <= crossZ) && doneX < countX)
            {
                steps.Add(stepX);
                doneX++;
            }
            else
            {
                steps.Add(stepZ);
                doneZ++;
            }
        }

        return steps;
    }

    /// <summary>
    /// Gets how much the edge that a jump comes to rises from one side of the target sector to the other, in world units. The engines let Lara grab an edge only when it differs by
    /// less than 60 units (75 in TombEngine) across the 200 units between her hands.
    /// </summary>
    /// <param name="jump">The jump.</param>
    /// <returns>The rise across a whole sector; zero for a jump that is blocked before its target.</returns>
    public static float EdgeRise(JumpResult jump)
    {
        if (jump.Target is not { } target)
            return 0.0f;

        VectorInt2 delta = target.WorldSector - jump.TakeOff.WorldSector;
        bool alongX = Math.Abs(delta.X) >= Math.Abs(delta.Y);
        float near = (alongX ? delta.X : delta.Y) > 0 ? 0.0f : 1.0f;

        return MathF.Abs(alongX ? target.FloorAt(near, 0.0f) - target.FloorAt(near, 1.0f) : target.FloorAt(0.0f, near) - target.FloorAt(1.0f, near));
    }

    // Whether Lara slides on the take-off, away from the way of the jump.
    private static bool GoesUpASlope(RoomCell takeOff, VectorInt2 delta)
    {
        bool alongX = Math.Abs(delta.X) >= Math.Abs(delta.Y);
        bool alongZ = Math.Abs(delta.Y) >= Math.Abs(delta.X);

        return (!alongX || MovementRules.SlidesAwayFrom(takeOff, delta.X > 0 ? Direction.PositiveX : Direction.NegativeX))
            && (!alongZ || MovementRules.SlidesAwayFrom(takeOff, delta.Y > 0 ? Direction.PositiveZ : Direction.NegativeZ));
    }

    // The floor in front of the target where the line of the jump crosses from there to the target: a slope can be low in its middle and meet the target at the same height.
    private static float FrontFloor(LevelSpace space, RoomCell target, RoomCell front, float u, float v, float flight)
    {
        VectorInt2 offset = target.WorldSector - front.WorldSector;

        return space.OpeningAt(front, Math.Clamp(u + offset.X, 0.0f, 1.0f), Math.Clamp(v + offset.Y, 0.0f, 1.0f), flight).Floor;
    }

    private static JumpResult Land(MovementRules rules, RoomCell takeOff, RoomCell target, JumpCeilings ceilings, float takeOffFloor, RoomCell? front, float u, float v)
    {
        MovementProfile profile = rules.Profile;
        float gap = ceilings.Gap;

        if (target.IsWater)
        {
            // A jump into water ends in the water wherever it comes down, so the longest gap with a grab is the least reach.
            float surfaceRise = target.CeilingAt(u, v) - takeOffFloor;
            float waterReach = Math.Max(profile.GrabGap, rules.Jumps.Reach(surfaceRise) ?? 0.0f);
            RoomCell? low = null;

            JumpObstacle obstacle = gap > waterReach ? JumpObstacle.TooFar
                : surfaceRise > profile.JumpLandingRise ? JumpObstacle.TooHigh
                : ceilings.CutShort(surfaceRise, grab: false, out low) ? JumpObstacle.LowCeiling
                : JumpObstacle.None;

            return new JumpResult(takeOff, target, obstacle == JumpObstacle.None ? JumpOutcome.Lands : JumpOutcome.CannotReach, obstacle, gap, waterReach - gap, surfaceRise,
                profile.JumpLandingRise - surfaceRise, false, low);
        }

        (float floor, float ceiling) = rules.HeightsAt(target, new(u, v));
        float rise = floor - takeOffFloor;
        float targetRoom = rules.Clearance(target);
        RoomCell? cutShortAt = null;

        float frontFloor = front is { } before ? FrontFloor(rules.Space, target, before, u, v, takeOffFloor + 1.0f) : takeOffFloor;
        RoomCell? frontPlace = front is { } entered ? rules.Space.Settle(entered) : null;

        ceilings.Add(target, ceiling);

        float? grabReach = rules.Jumps.Grab(rise);
        float? reach = rules.Jumps.Reach(rise);

        // Below the edges that she can grab she falls onto the target, as far as the jump goes.
        float? landing = grabReach is null ? reach : rules.Jumps.Landing(rise);

        if (gap <= landing && targetRoom >= profile.Headroom && !ceilings.CutShort(rise, grab: false, out cutShortAt))
        {
            return new JumpResult(takeOff, target, JumpOutcome.Lands, JumpObstacle.None, gap, landing.Value - gap, rise, profile.JumpLandingRise - rise,
                -rise > profile.SafeDropHeight, null);
        }

        if (reach is null)
            return Short(JumpObstacle.TooHigh);

        if (gap > reach)
            return Short(JumpObstacle.TooFar);

        if (grabReach is null)
            return Short(JumpObstacle.LowCeiling, cutShortAt);

        if (frontFloor >= floor - profile.StepHeight)
            return Short(cutShortAt is null ? JumpObstacle.NoEdge : JumpObstacle.LowCeiling, cutShortAt);

        if (ceiling - floor < profile.LeastHeight || targetRoom < profile.LeastHeight)
            return Short(JumpObstacle.LowCeiling);

        // A lower target is reached by the shorter flight too: she falls onto it without a grab.
        if (ceilings.CutShort(rise, grab: true, out cutShortAt) && ceilings.CutShort(rise, grab: false, out _))
            return Short(JumpObstacle.LowCeiling, cutShortAt);

        return new JumpResult(takeOff, target, JumpOutcome.NeedsGrab, JumpObstacle.None, gap, grabReach.Value - gap, rise, profile.JumpGrabRise - rise, -rise > profile.SafeDropHeight, null, frontPlace);

        JumpResult Short(JumpObstacle obstacle, RoomCell? at = null)
            => new(takeOff, target, JumpOutcome.CannotReach, obstacle, gap, (reach ?? profile.GrabGap) - gap, rise, profile.JumpGrabRise - rise, false, at, frontPlace);
    }

    // The answer of a jump that ends before its target.
    private readonly record struct Blocked(RoomCell TakeOff, float Gap, MovementProfile Profile, IReadOnlyList<Direction> Path)
    {
        public IReadOnlyList<JumpResult> By(JumpObstacle obstacle, RoomCell? at)
            => [new(TakeOff, null, JumpOutcome.CannotReach, obstacle, Gap, Profile.GrabGap - Gap, 0.0f, 0.0f, false, at) { Path = Path }];
    }

    // The ceilings over the line of a jump, from the take-off to the target, by the offset of each sector from the take-off.
    private sealed class JumpCeilings
    {
        private readonly VectorInt2 _start;
        private readonly VectorInt2 _delta;
        private readonly float _takeOffFloor;
        private readonly float _exit;
        private readonly float _length;
        private readonly Dictionary<VectorInt2, float> _ceilings;
        private RoomCell _lowest;
        private float _lowestCeiling;

        public JumpCeilings(RoomCell takeOff, VectorInt2 delta, float gap, float takeOffFloor, float takeOffCeiling)
        {
            _start = takeOff.WorldSector;
            _delta = delta;
            _takeOffFloor = takeOffFloor;
            _exit = 0.5f / Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y));
            _length = MathF.Sqrt(delta.X * delta.X + delta.Y * delta.Y) * Level.SectorSizeUnit;
            _lowest = takeOff;
            _lowestCeiling = float.MaxValue;
            _ceilings = [];
            Gap = gap;

            Add(takeOff, takeOffCeiling);
        }

        private JumpCeilings(JumpCeilings other)
        {
            _start = other._start;
            _delta = other._delta;
            _takeOffFloor = other._takeOffFloor;
            _exit = other._exit;
            _length = other._length;
            _lowest = other._lowest;
            _lowestCeiling = other._lowestCeiling;
            _ceilings = new(other._ceilings);
            Gap = other.Gap;
        }

        public float Gap { get; }

        // The same ceilings, to which those of one of several targets can be added.
        public JumpCeilings Copy()
            => new(this);

        public void Add(RoomCell cell, float ceiling)
        {
            _ceilings[cell.WorldSector - _start] = ceiling - _takeOffFloor;

            if (ceiling - _takeOffFloor >= _lowestCeiling)
                return;

            _lowest = cell;
            _lowestCeiling = ceiling - _takeOffFloor;
        }

        // Whether Lara hits a ceiling as she rises and so falls short of the target, and the sector of the lowest one.
        public bool CutShort(float rise, bool grab, out RoomCell? at)
        {
            LaraJump jump = LaraJump.Running;
            bool cutShort = jump.Hits(_lowestCeiling, grab) && !jump.Crosses(Gap, (int)MathF.Ceiling(rise), grab, HeightAt);

            at = cutShort ? _lowest : null;
            return cutShort;
        }

        // The ceiling above the take-off at a distance from the edge she leaves. Past the sectors of the jump nothing is in the way.
        private int HeightAt(float distance)
        {
            float part = _exit + distance / _length;
            var offset = new VectorInt2((int)MathF.Floor(0.5f + _delta.X * part), (int)MathF.Floor(0.5f + _delta.Y * part));

            return _ceilings.TryGetValue(offset, out float ceiling) ? (int)ceiling : int.MaxValue;
        }
    }
}
