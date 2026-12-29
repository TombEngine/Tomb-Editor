using System;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Pathfinding;

/// <summary>
/// What a walking enemy gets over on dry land, as a level builder sees it: the smaller one of its own limit and that of its zone. An engine lets most enemies drop two clicks or more, but their zone
/// joins floors by steps of one click, so a larger drop leads nowhere that smaller steps do not lead too.
/// </summary>
/// <param name="Up">The highest step up, in world units.</param>
/// <param name="Down">The deepest step down, in world units.</param>
/// <param name="CrossesShore">Whether it goes from land into water and back.</param>
internal readonly record struct EnemySteps(int Up, int Down, bool CrossesShore)
{
    /// <summary>Gets the steps of an enemy that walks, at least on land.</summary>
    /// <param name="limits">The limits of the enemy on land.</param>
    /// <returns>The steps.</returns>
    public static EnemySteps Of(EnemyLimits limits)
    {
        // The steps by which the zones of the compilers join two dry floors.
        int zoneStep = limits.Zone switch
        {
            _ when limits.SearchesEveryBox => int.MaxValue,
            EnemyZone.Skeleton or EnemyZone.Basic or EnemyZone.Crocodile or EnemyZone.Amphibious => Level.FullClickHeight,
            EnemyZone.Human => (int)Level.SectorSizeUnit,
            _ => int.MaxValue
        };

        // All other zones end at the shore, also for an enemy that turns into a swimming one there.
        return new EnemySteps(Math.Min(limits.StepUp, zoneStep), Math.Min(limits.Drop, zoneStep), limits.Zone is EnemyZone.Crocodile or EnemyZone.Amphibious);
    }
}
