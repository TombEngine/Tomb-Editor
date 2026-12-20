#nullable enable

namespace TombLib.LevelData.Analysis.Spatial;

/// <summary>How Lara gets from one sector to the next, or what stops her.</summary>
public enum MoveKind
{
    /// <summary>She walks across, up or down a step.</summary>
    Walk,

    /// <summary>She crawls across: the room is too low to stand in but high enough to crawl.</summary>
    Crawl,

    /// <summary>She climbs up a ledge, by pulling up or by jumping up and grabbing it.</summary>
    Climb,

    /// <summary>She climbs a climbable wall, up or down.</summary>
    Ladder,

    /// <summary>She drops down a ledge that is low enough not to hurt her.</summary>
    Drop,

    /// <summary>She jumps across a gap.</summary>
    Jump,

    /// <summary>She swims across, or up or down through water.</summary>
    Swim,

    /// <summary>She goes into water from dry floor.</summary>
    EnterWater,

    /// <summary>She climbs out of water onto dry floor.</summary>
    LeaveWater,

    /// <summary>A wall is in the way.</summary>
    Wall,

    /// <summary>The next floor is higher than she climbs.</summary>
    TooHigh,

    /// <summary>The room between floor and ceiling is too low for her to get through.</summary>
    TooLow,

    /// <summary>The drop is longer than she falls without harm.</summary>
    Fall,

    /// <summary>The next sector kills her (lava, fire or electricity).</summary>
    Deadly,

    /// <summary>She is on a slope and slides down it, so she cannot go up from it.</summary>
    Slope,

    /// <summary>She is under water with no surface above to climb out at.</summary>
    NoSurface
}

/// <summary>Tells the moves that Lara can make from the ones that stop her.</summary>
public static class MoveKindExtensions
{
    /// <summary>Gets whether Lara can make the move.</summary>
    /// <param name="kind">The kind of move.</param>
    /// <returns><see langword="true"/> for a move she can make, <see langword="false"/> for one that stops her.</returns>
    public static bool IsPassable(this MoveKind kind)
        => kind <= MoveKind.LeaveWater;
}
