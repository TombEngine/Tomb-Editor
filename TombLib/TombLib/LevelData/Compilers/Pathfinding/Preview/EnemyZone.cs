#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// The kinds of enemy that get zones in the pathfinding data, under the names the engines give them. The classic engines have five (<see cref="ClassicZone"/>), TombEngine
/// six (<see cref="TombEngineZone"/>); <see cref="PathfindingPreview.Zones"/> names those of a level.
/// </summary>
public enum EnemyZone
{
    /// <summary>The first ground zone: skeletons from TR4 on; in TR1 to TR3, every enemy that steps one click.</summary>
    Skeleton,

    /// <summary>The second ground zone: small enemies such as dogs and mummies from TR4 on; in TR1 to TR3, the enemies that step two clicks.</summary>
    Basic,

    /// <summary>The third ground zone of the classic engines: crocodiles, which walk on land and go into water.</summary>
    Crocodile,

    /// <summary>The water zone of TombEngine: enemies that swim and never leave the water.</summary>
    Water,

    /// <summary>The amphibious zone of TombEngine: enemies that walk and swim, such as crocodiles.</summary>
    Amphibious,

    /// <summary>The human zone: enemies that climb up to a sector, and use monkey swings and jumps where the engine lets them.</summary>
    Human,

    /// <summary>The fly zone: flying enemies, and in the classic engines the enemies that swim.</summary>
    Flyer
}
