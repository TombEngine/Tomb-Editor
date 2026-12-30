using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Spatial;
using LaraJump = TombEditor.Extensions.LaraJump;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns places of the level into those of the extensions and back, and the moves of Lara into their records.
/// </summary>
/// <param name="ids">Numbers the rooms.</param>
internal sealed class LaraWayValues(LevelIds ids)
{
    /// <summary>Copies how far Lara jumps, for each click of height that she can jump up or down without harm.</summary>
    /// <param name="profile">The movement limits.</param>
    /// <returns>The copy, from the lowest far side to the highest.</returns>
    public static IReadOnlyList<LaraJumpLimit> Read(MovementProfile profile)
    {
        var limits = new JumpLimits(profile);
        int lowest = (int)MathF.Ceiling(-(float)profile.SafeDropHeight / Level.FullClickHeight);
        int highest = (int)MathF.Floor(MathF.Max(JumpLimits.SwingRise, MathF.Max(profile.JumpLandingRise, profile.JumpGrabRise)) / Level.FullClickHeight);

        return [.. Enumerable.Range(lowest, highest - lowest + 1)
            .Select(static clicks => clicks * Level.FullClickHeight)
            .Select(rise => new LaraJumpLimit(rise) { Gap = limits.Reach(rise), LandingGap = limits.Landing(rise), GrabGap = limits.Grab(rise), SwingGap = limits.Swing(rise) })
            .Where(static limit => limit.Gap is not null || limit.SwingGap is not null)];
    }

    /// <summary>Finds the room of a place.</summary>
    /// <param name="level">The level.</param>
    /// <param name="place">The place.</param>
    /// <returns>The room, or <see langword="null"/> when it is gone or the sector is outside it.</returns>
    public Room? FindRoom(Level level, LevelPlace place)
        => level.ExistingRooms.FirstOrDefault(room => ids.GetId(room) == place.Room) is { } room && !room.CoordinateInvalid(place.X, place.Z) ? room : null;

    /// <summary>Finds the flip maps that must be on for the rooms of places to be there.</summary>
    /// <param name="rooms">The rooms.</param>
    /// <returns>The flip groups.</returns>
    public static IReadOnlySet<int> FindFlipMaps(params Room[] rooms)
        => rooms.Where(static room => room is { IsAlternate: true }).Select(static room => (int)room.AlternateGroup).ToHashSet();

    /// <summary>Finds where Lara is when she is at a place: on the bridge or the floor nearest to its height, or where she falls to through an opening.</summary>
    /// <param name="space">The space of the level.</param>
    /// <param name="room">The room of the place.</param>
    /// <param name="place">The place.</param>
    /// <returns>Where she is, or <see langword="null"/> in a wall.</returns>
    public static RoomCell? Find(LevelSpace space, Room room, LevelPlace place)
    {
        if (space.CellOf(space.VersionOf(room), place.X, place.Z) is not { } cell)
            return null;

        return place.Height is { } height ? space.SupportsOf(cell).MinBy(support => MathF.Abs(HeightOf(support) - height)) : space.Settle(cell);
    }

    /// <summary>Copies a place.</summary>
    /// <param name="cell">The place.</param>
    /// <returns>The copy.</returns>
    public LevelPlace Read(RoomCell cell)
        => new(ids.GetId(cell.Room), cell.X, cell.Z) { Height = cell.Deck is null ? null : HeightOf(cell) };

    /// <summary>Copies a jump.</summary>
    /// <param name="jump">The jump.</param>
    /// <returns>The copy.</returns>
    public LaraJump Read(JumpResult jump)
        => new(ReadEnd(jump.Outcome))
        {
            Obstacle = ReadObstacle(jump.Obstacle),
            Target = jump.Target is { } target ? Read(target) : null,
            Gap = jump.Gap,
            GapMargin = jump.GapMargin,
            Rise = Round(jump.Rise),
            RiseMargin = Round(jump.RiseMargin),
            Hurts = jump.Hurts,
            BlockedAt = jump.BlockedAt is { } blocked ? Read(blocked) : null
        };

    /// <summary>Copies a move that Lara can make.</summary>
    /// <param name="step">The move.</param>
    /// <returns>The copy.</returns>
    public LaraMove Read(RouteStep step)
        => new(Read(step.Move.From), Read(step.Move.To!.Value), ReadKind(step.Move.Kind)) { Rise = Round(step.Move.Rise), Jump = step.Jump is { } jump ? Read(jump) : null };

    /// <summary>Copies a way.</summary>
    /// <param name="route">The way.</param>
    /// <returns>The copy.</returns>
    public LaraWay Read(RouteResult route)
        => new(route.Found) { Steps = [.. route.Steps.Select(Read)], Closest = route.Closest is { } closest ? Read(closest) : null, IsCutShort = route.Exhausted };

    private static LaraMoveKind ReadKind(MoveKind kind) => kind switch
    {
        MoveKind.Walk => LaraMoveKind.Walk,
        MoveKind.Crawl => LaraMoveKind.Crawl,
        MoveKind.Climb => LaraMoveKind.Climb,
        MoveKind.Ladder => LaraMoveKind.Ladder,
        MoveKind.Drop => LaraMoveKind.Drop,
        MoveKind.Jump => LaraMoveKind.Jump,
        MoveKind.Swim => LaraMoveKind.Swim,
        MoveKind.EnterWater => LaraMoveKind.EnterWater,
        MoveKind.LeaveWater => LaraMoveKind.LeaveWater,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "It is no move that Lara can make.")
    };

    private static LaraJumpEnd ReadEnd(JumpOutcome outcome) => outcome switch
    {
        JumpOutcome.Lands => LaraJumpEnd.Lands,
        JumpOutcome.NeedsGrab => LaraJumpEnd.Grabs,
        _ => LaraJumpEnd.Misses
    };

    private static LaraJumpObstacle ReadObstacle(JumpObstacle obstacle) => obstacle switch
    {
        JumpObstacle.None => LaraJumpObstacle.None,
        JumpObstacle.Wall => LaraJumpObstacle.Wall,
        JumpObstacle.Obstacle => LaraJumpObstacle.Floor,
        JumpObstacle.LowCeiling => LaraJumpObstacle.LowCeiling,
        JumpObstacle.TooFar => LaraJumpObstacle.TooFar,
        JumpObstacle.TooHigh => LaraJumpObstacle.TooHigh,
        JumpObstacle.NoEdge => LaraJumpObstacle.NoEdge,
        JumpObstacle.InWater => LaraJumpObstacle.InWater,
        JumpObstacle.Slope => LaraJumpObstacle.Slope,
        _ => throw new ArgumentOutOfRangeException(nameof(obstacle), obstacle, "The obstacle has no name for extensions.")
    };

    private static int HeightOf(RoomCell cell)
        => Round(cell.FloorAt(0.5f, 0.5f));

    private static int Round(float height)
        => (int)MathF.Round(height);
}
