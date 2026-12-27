#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>
/// How the enemies of an engine find their way: what joins the pathfinding boxes that the level compilers build. The sources in the engines are named in docs/pathfinding.md.
/// </summary>
public sealed record EnemyRules
{
    /// <summary>Gets a value indicating whether the monkey swings of the sectors count when boxes are joined.</summary>
    public required bool UsesMonkeySwings { get; init; }

    /// <summary>Gets a value indicating whether two boxes are joined by a jump over a gap.</summary>
    public required bool UsesJumps { get; init; }

    /// <summary>Gets a value indicating whether a floor too steep to walk on can make a box of its own, which only flyers enter. Without it such a floor is never marked as steep.</summary>
    public required bool HasSlopeBoxes { get; init; }
}
