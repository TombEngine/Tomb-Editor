using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// The longest gaps that Lara jumps over to a far side of one height, in sectors, or <see langword="null"/> where a jump cannot end like that.
/// </summary>
/// <param name="Rise">How much higher the far side is than where she jumps from, in units; negative when it is lower.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record LaraJumpLimit(int Rise)
{
    /// <summary>Gets the longest gap to a floor that she reaches in any way.</summary>
    public float? Gap { get; init; }

    /// <summary>Gets the longest gap when she lands on her feet.</summary>
    public float? LandingGap { get; init; }

    /// <summary>Gets the longest gap when she grabs the edge.</summary>
    public float? GrabGap { get; init; }

    /// <summary>Gets the longest gap to a monkey swing, whose ceiling is the far side.</summary>
    public float? SwingGap { get; init; }
}

/// <summary>
/// A jump of Lara with a run-up.
/// </summary>
/// <param name="End">How it ends.</param>
[Experimental(ExperimentalTypes.Ways)]
public sealed record LaraJump(LaraJumpEnd End)
{
    /// <summary>Gets what keeps her from the goal.</summary>
    public LaraJumpObstacle Obstacle { get; init; }

    /// <summary>
    /// Gets the place that she gets to or falls short of, or <see langword="null"/> when something stops her before. It is another one than the goal when she does not get to the goal but to a floor over or under it.
    /// </summary>
    public LevelPlace? Target { get; init; }

    /// <summary>Gets the gap in sectors.</summary>
    public float Gap { get; init; }

    /// <summary>Gets how much longer the gap could be, in sectors. A negative number is what is missing.</summary>
    public float GapMargin { get; init; }

    /// <summary>Gets how much higher the far side is, in units; negative when it is lower.</summary>
    public int Rise { get; init; }

    /// <summary>Gets how much higher the far side could be, in units. A negative number is what is missing.</summary>
    public int RiseMargin { get; init; }

    /// <summary>Gets whether she falls so deep that it hurts her.</summary>
    public bool Hurts { get; init; }

    /// <summary>Gets where something stops her or cuts the jump short, or <see langword="null"/>.</summary>
    public LevelPlace? BlockedAt { get; init; }
}

/// <summary>
/// How a jump ends.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum LaraJumpEnd
{
    /// <summary>She lands on her feet, or in water.</summary>
    Lands,

    /// <summary>She gets there only when she grabs the edge.</summary>
    Grabs,

    /// <summary>She does not get there.</summary>
    Misses
}

/// <summary>
/// What keeps a jump from its goal. A later version can add some.
/// </summary>
[Experimental(ExperimentalTypes.Ways)]
public enum LaraJumpObstacle
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>A wall on the way.</summary>
    Wall,

    /// <summary>A floor on the way that is higher than where she jumps from.</summary>
    Floor,

    /// <summary>A ceiling that leaves too little room.</summary>
    LowCeiling,

    /// <summary>The gap is too long.</summary>
    TooFar,

    /// <summary>The goal is too high.</summary>
    TooHigh,

    /// <summary>The goal has no edge that she could grab, as at the top of a slope.</summary>
    NoEdge,

    /// <summary>She is in water, where she cannot jump.</summary>
    InWater,

    /// <summary>She slides on a slope, and the jump goes up it.</summary>
    Slope
}
