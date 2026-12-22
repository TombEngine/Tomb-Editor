#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding;

/// <summary>
/// Defines the movement capabilities of different enemy types.
/// Each zone type creates separate connectivity groups for AI pathfinding.
///
/// The zone system allows quick lookup: if two boxes have the same zone number
/// for a given zone kind, an enemy of that type can pathfind between them.
/// </summary>
public enum TombEngineZone
{
    /// <summary>
    /// Zone 0: Skeleton-type enemies.
    /// - Can climb 1 click (256 units) height difference
    /// - Can jump across 1-2 sector gaps
    /// - Cannot enter water
    /// - Cannot use monkey swing
    /// Examples: Skeletons in TR4/TR5
    /// </summary>
    Skeleton,

    /// <summary>
    /// Zone 1: Basic ground enemies.
    /// - Can climb 1 click (256 units) height difference
    /// - Cannot jump gaps
    /// - Cannot enter water
    /// - Cannot use monkey swing
    /// Examples: Scorpions, mummies, dogs, wild boars
    /// </summary>
    Basic,

    /// <summary>
    /// Zone 2: Underwater enemies.
    /// - Stay in water only (cannot go on land)
    /// - No step height limit (act like flyers in water)
    /// - Can traverse slopes
    /// Examples: Fish, piranhas
    /// </summary>
    Water,

    /// <summary>
    /// Zone 3: Amphibious enemies.
    /// - Can cross water/land boundary freely
    /// - On land: can climb 1 click height difference
    /// - In water: no step limit (act like flyers)
    /// - Can traverse slopes in water
    /// Examples: Crocodiles
    /// </summary>
    Amphibious,

    /// <summary>
    /// Zone 4: Human-type enemies (most capable).
    /// - Can climb 4 clicks (1024 units = 1 sector) height difference
    /// - Can jump across 1-2 sector gaps
    /// - Can use monkey swing to cross water boundaries
    /// - Cannot enter water otherwise
    /// Examples: Baddy 1 &amp; 2, guards, soldiers
    /// </summary>
    Human,

    /// <summary>
    /// Zone 5: Flying enemies.
    /// - No height restrictions
    /// - Cannot enter water rooms
    /// - Can traverse any land terrain regardless of slopes
    /// Examples: Bats, harpies, demigods (flying mode)
    /// </summary>
    Flyer
}
