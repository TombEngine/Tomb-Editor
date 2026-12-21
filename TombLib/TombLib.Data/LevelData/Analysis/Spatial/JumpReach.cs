#nullable enable

using System;
using System.Collections.Generic;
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

    /// <summary>A ceiling over the take-off, the gap or the target is too low for the jump or for Lara on the target.</summary>
    LowCeiling,

    /// <summary>The gap is longer than Lara clears even with a grab.</summary>
    TooFar,

    /// <summary>The target is higher than Lara lands on or grabs.</summary>
    TooHigh,

    /// <summary>The target has no edge to grab: the floor in front of it is about as high as the target, so Lara lands short of it.</summary>
    NoEdge,

    /// <summary>The take-off is in water, where Lara cannot jump.</summary>
    InWater
}

/// <summary>The answer of a jump from a take-off sector toward a target sector.</summary>
/// <param name="TakeOff">The place Lara jumps from.</param>
/// <param name="Target">The place in the target sector that the jump reaches or falls short of, or <see langword="null"/> when the jump is blocked before it.</param>
/// <param name="Outcome">Whether she lands, needs a grab or cannot reach the target.</param>
/// <param name="Obstacle">What keeps her from it, or <see cref="JumpObstacle.None"/>.</param>
/// <param name="Gap">The gap between the edge she leaves and the edge she reaches, in sectors along the line of the jump.</param>
/// <param name="GapMargin">How much longer the gap could be, in sectors, for the same outcome (for <see cref="JumpOutcome.CannotReach"/>, compared with the longest jump with a grab; negative when too far).</param>
/// <param name="Rise">How much higher the floor (or the water surface) of the target is than the take-off, in world units.</param>
/// <param name="RiseMargin">How much higher the target could be, in world units, for the same outcome (for <see cref="JumpOutcome.CannotReach"/>, compared with the highest grab).</param>
/// <param name="Hurts">Whether the landing is a longer fall than Lara takes without harm.</param>
/// <param name="BlockedAt">The sector where a wall, an obstacle or a low ceiling stops the jump, or <see langword="null"/>.</param>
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
    RoomCell? BlockedAt);

/// <summary>
/// Judges a running jump of Lara from a take-off sector toward a target sector by the builders' rules of thumb of a movement profile: the gap is counted
/// in sectors between the edge of the take-off and the edge of the target, along the straight line between their middles.
/// </summary>
/// <remarks>
/// <para>
/// A jump lands when the gap is at most <see cref="MovementProfile.LandingGap"/> and the target is no more than <see cref="MovementProfile.JumpLandingRise"/>
/// above the take-off; it needs a grab when the gap is at most <see cref="MovementProfile.GrabGap"/>, the target edge is no more than
/// <see cref="MovementProfile.JumpGrabRise"/> above the take-off, and the floor in front of the target is lower, so there is an edge to hang from. The
/// sectors in between must be open at the height of the take-off, with no floor above it and room for Lara to stand above it.
/// </para>
/// <para>
/// The limits are rules of thumb: the exact reach comes from the animations of Lara in the wad, and a target lower than the take-off is reached a little
/// further than the rule says. A running jump also needs a run-up, which is not checked.
/// </para>
/// </remarks>
public static class JumpReach
{
    /// <summary>Judges a jump from a take-off place toward a world sector.</summary>
    /// <param name="rules">The movement rules, with the space of the level and the profile.</param>
    /// <param name="takeOff">The place Lara jumps from.</param>
    /// <param name="target">The world sector she jumps to, in sectors on X and Z; not the sector of the take-off.</param>
    /// <returns>The answer.</returns>
    /// <exception cref="ArgumentException">The target is the sector of the take-off.</exception>
    public static JumpResult Judge(MovementRules rules, RoomCell takeOff, VectorInt2 target)
    {
        VectorInt2 delta = target - takeOff.WorldSector;

        if (delta.X == 0 && delta.Y == 0)
            throw new ArgumentException("A jump goes to another sector than the one it starts from.", nameof(target));

        MovementProfile profile = rules.Profile;
        int longest = Math.Max(Math.Abs(delta.X), Math.Abs(delta.Y));
        float gap = MathF.Sqrt(delta.X * delta.X + delta.Y * delta.Y) * (longest - 1) / longest;

        // The line leaves the take-off and enters the target where its longer axis crosses their sides.
        float exitU = 0.5f + 0.5f * delta.X / longest;
        float exitV = 0.5f + 0.5f * delta.Y / longest;
        float entryU = 0.5f - 0.5f * delta.X / longest;
        float entryV = 0.5f - 0.5f * delta.Y / longest;

        float takeOffFloor = takeOff.FloorAt(exitU, exitV);
        var blocked = new Blocked(takeOff, gap, profile);

        if (takeOff.IsWater)
            return blocked.By(JumpObstacle.InWater, null);

        if (rules.HeightsAt(takeOff, new(exitU, exitV)).Ceiling - takeOffFloor < profile.Headroom)
            return blocked.By(JumpObstacle.LowCeiling, takeOff);

        IReadOnlyList<Direction> path = Path(delta);
        LevelSpace space = rules.Space;
        float flight = takeOffFloor + 1.0f;
        float frontFloor = takeOffFloor;
        RoomCell current = takeOff;

        for (int index = 0; index < path.Count; index++)
        {
            RoomCell from = space.Locate(current, 0.5f, 0.5f, flight) ?? current;

            if (space.Step(from, path[index]) is not { } next)
                return blocked.By(JumpObstacle.Wall, from);

            if (index == path.Count - 1)
                return Land(rules, takeOff, space.Settle(space.Locate(next, entryU, entryV, flight) ?? next), gap, takeOffFloor, frontFloor, entryU, entryV);

            if (space.Locate(next, 0.5f, 0.5f, flight) is not { } open)
            {
                bool underFloor = flight < space.ColumnAt(next, 0.5f, 0.5f).Floor;

                return blocked.By(underFloor ? JumpObstacle.Obstacle : JumpObstacle.LowCeiling, next);
            }

            ColumnSpan column = space.ColumnAt(open, 0.5f, 0.5f);

            if (column.Ceiling < takeOffFloor + profile.Headroom)
                return blocked.By(JumpObstacle.LowCeiling, open);

            frontFloor = column.Floor;
            current = open;
        }

        throw new InvalidOperationException("The path of a jump ends at its target.");
    }

    /// <summary>
    /// Gets the axis steps from one sector to another along the straight line between their middles: every sector the line passes through. Where the
    /// line passes exactly through a corner, the path goes by the sector beside it on X.
    /// </summary>
    /// <param name="delta">The offset of the last sector from the first, in sectors.</param>
    /// <returns>The steps, one sector each.</returns>
    public static IReadOnlyList<Direction> Path(VectorInt2 delta)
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

            if (countZ == 0 || crossX <= crossZ && doneX < countX)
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

    private static JumpResult Land(MovementRules rules, RoomCell takeOff, RoomCell target, float gap, float takeOffFloor, float frontFloor, float u, float v)
    {
        MovementProfile profile = rules.Profile;

        if (target.IsWater)
        {
            // A jump into water ends in the water wherever it comes down, so the longest gap with a grab is the reach.
            float surfaceRise = target.CeilingAt(u, v) - takeOffFloor;
            bool reaches = gap <= profile.GrabGap && surfaceRise <= profile.JumpLandingRise;
            JumpObstacle obstacle = reaches ? JumpObstacle.None : gap > profile.GrabGap ? JumpObstacle.TooFar : JumpObstacle.TooHigh;

            return new JumpResult(takeOff, target, reaches ? JumpOutcome.Lands : JumpOutcome.CannotReach, obstacle, gap, profile.GrabGap - gap, surfaceRise,
                profile.JumpLandingRise - surfaceRise, false, null);
        }

        (float floor, float ceiling) = rules.HeightsAt(target, new(u, v));
        float rise = floor - takeOffFloor;
        float targetRoom = rules.Clearance(target);

        if (gap <= profile.LandingGap && rise <= profile.JumpLandingRise)
        {
            if (targetRoom < profile.Headroom)
                return Short(JumpObstacle.LowCeiling);

            return new JumpResult(takeOff, target, JumpOutcome.Lands, JumpObstacle.None, gap, profile.LandingGap - gap, rise, profile.JumpLandingRise - rise,
                -rise > profile.SafeDropHeight, null);
        }

        if (gap > profile.GrabGap)
            return Short(JumpObstacle.TooFar);

        if (rise > profile.JumpGrabRise)
            return Short(JumpObstacle.TooHigh);

        if (frontFloor >= floor - profile.StepHeight)
            return Short(JumpObstacle.NoEdge);

        if (ceiling - floor < profile.LeastHeight || targetRoom < profile.LeastHeight)
            return Short(JumpObstacle.LowCeiling);

        return new JumpResult(takeOff, target, JumpOutcome.NeedsGrab, JumpObstacle.None, gap, profile.GrabGap - gap, rise, profile.JumpGrabRise - rise, false, null);

        JumpResult Short(JumpObstacle obstacle)
            => new(takeOff, target, JumpOutcome.CannotReach, obstacle, gap, profile.GrabGap - gap, rise, profile.JumpGrabRise - rise, false, null);
    }

    // The answer of a jump that ends before its target.
    private readonly record struct Blocked(RoomCell TakeOff, float Gap, MovementProfile Profile)
    {
        public JumpResult By(JumpObstacle obstacle, RoomCell? at)
            => new(TakeOff, null, JumpOutcome.CannotReach, obstacle, Gap, Profile.GrabGap - Gap, 0.0f, 0.0f, false, at);
    }
}
