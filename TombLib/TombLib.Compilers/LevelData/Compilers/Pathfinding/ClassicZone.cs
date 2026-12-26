#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// The kinds of enemy that get zones in the classic engines (TR1 to TR5, TRNG and TRX), in the order the level stores them. Boxes with the same zone
/// of a kind are reachable from each other by that kind of enemy.
/// </summary>
public enum ClassicZone
{
    /// <summary>Skeletons, stored as <c>GroundZone1</c>.</summary>
    Skeleton,

    /// <summary>Small enemies such as dogs and mummies, stored as <c>GroundZone2</c>.</summary>
    Basic,

    /// <summary>Crocodiles, which also go into water, stored as <c>GroundZone3</c>.</summary>
    Crocodile,

    /// <summary>Humans, who climb a sector and use monkey swings, stored as <c>GroundZone4</c>.</summary>
    Human,

    /// <summary>Flyers, stored as <c>FlyZone</c>.</summary>
    Flyer
}
