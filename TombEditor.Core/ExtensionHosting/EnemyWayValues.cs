using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using EnemyHabitat = TombLib.LevelData.Engines.EnemyHabitat;
using EnemyMovement = TombEditor.Extensions.EnemyMovement;
using EnemyReach = TombEditor.Extensions.EnemyReach;
using EnemyReachOutcome = TombLib.LevelData.Compilers.Pathfinding.Preview.EnemyReachOutcome;
using EnemySearch = TombLib.LevelData.Compilers.Pathfinding.Preview.EnemySearch;
using EnemyZone = TombLib.LevelData.Engines.EnemyZone;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns the movement of enemies and what a search found into the records of the extensions, and a movement back.
/// </summary>
internal static class EnemyWayValues
{
    /// <summary>Copies the movement of an enemy.</summary>
    /// <param name="limits">The movement.</param>
    /// <returns>The copy.</returns>
    public static EnemyMovement Read(EnemyLimits limits)
        => new((Extensions.EnemyZone)limits.Zone, limits.StepUp, limits.Drop)
        {
            Habitat = (Extensions.EnemyHabitat)limits.Habitat,
            Jumps = limits.Jumps,
            UsesMonkeySwings = limits.UsesMonkeySwings,
            AvoidsBoxFlag = limits.AvoidsBoxFlag,
            IgnoresZones = limits.SearchesEveryBox,
            InWater = limits.InWater is null ? null : Read(limits.InWater)
        };

    /// <summary>Makes the movement for a search.</summary>
    /// <param name="movement">The movement.</param>
    /// <returns>The limits. In water there is no other movement in water.</returns>
    public static EnemyLimits ToLimits(EnemyMovement movement)
        => new()
        {
            Habitat = (EnemyHabitat)movement.Habitat,
            Zone = (EnemyZone)movement.Zone,
            StepUp = movement.StepUp,
            Drop = movement.Drop,
            Jumps = movement.Jumps,
            UsesMonkeySwings = movement.UsesMonkeySwings,
            AvoidsBoxFlag = movement.AvoidsBoxFlag,
            SearchesEveryBox = movement.IgnoresZones,
            InWater = movement.InWater is null ? null : ToLimits(movement.InWater with { InWater = null })
        };

    /// <summary>Tells whether an engine has enemies that move like this.</summary>
    /// <param name="limits">The movement.</param>
    /// <param name="version">The game version.</param>
    /// <returns><see langword="false"/> when no enemy of the engine searches the zone, or a step is negative.</returns>
    public static bool IsPossible(EnemyLimits limits, TRVersion.Game version)
        => limits is { StepUp: >= 0, Drop: >= 0 } && EnemySearches.Of(version, limits.Zone) != EnemySearch.NoEnemy && (limits.InWater is null || IsPossible(limits.InWater, version));

    /// <summary>Copies a way.</summary>
    /// <param name="result">What the search found.</param>
    /// <returns>The way.</returns>
    public static EnemyWay Read(EnemyReachResult result)
        => new(GetEnd(result.Outcome))
        {
            Steps = [.. result.Path.Select(static step => new EnemyWayStep(step.Box, step.Rise) { IsJump = step.Jump, IsMonkeySwing = step.Monkey, IsBlockable = step.Blockable })]
        };

    /// <summary>Copies the boxes that an enemy gets to.</summary>
    /// <param name="area">What the search found.</param>
    /// <param name="boxes">The boxes.</param>
    /// <returns>The copy.</returns>
    public static EnemyReach Read(EnemyReachArea area, EnemyBoxes boxes)
        => new(boxes, area.From.Box, FindNumbers(area.Boxes, EnemyBoxAccess.Free), FindNumbers(area.Boxes, EnemyBoxAccess.ThroughBlockable));

    private static int[] FindNumbers(IReadOnlyList<EnemyBoxAccess> boxes, EnemyBoxAccess access)
        => [.. Enumerable.Range(0, boxes.Count).Where(number => boxes[number] == access)];

    private static EnemyWayEnd GetEnd(EnemyReachOutcome outcome) => outcome switch
    {
        EnemyReachOutcome.Reachable => EnemyWayEnd.Free,
        EnemyReachOutcome.ReachableThroughBlockable => EnemyWayEnd.ThroughBlockable,
        EnemyReachOutcome.StartInNoBox => EnemyWayEnd.StartOutside,
        EnemyReachOutcome.GoalInNoBox => EnemyWayEnd.GoalOutside,
        EnemyReachOutcome.OtherZone => EnemyWayEnd.OtherZone,
        _ => EnemyWayEnd.NotConnected
    };
}
