#nullable enable

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>How the engine of a level searches the boxes for the enemies of a kind: by their zone, over every box, or not at all.</summary>
public enum EnemySearch
{
    /// <summary>The enemies search the boxes of their zone: boxes in other zones are out of reach.</summary>
    Zone,

    /// <summary>
    /// The engine does not read the zone: the enemies search every box of the level over the overlaps that are not jumps, at any height (TR3 and later,
    /// and TombEngine, for flyers and in the classic engines the enemies that swim).
    /// </summary>
    EveryBox,

    /// <summary>No enemy of the engine searches this zone, so it says nothing about where an enemy goes.</summary>
    NoEnemy
}

/// <summary>Tells how each engine searches the zone of a kind of enemy, from the engine sources that docs/pathfinding.md cites.</summary>
public static class EnemySearches
{
    /// <summary>
    /// The highest step up or down that a search over every box takes, in world units: the engines give the enemies that search every box a step and a
    /// drop of 20 sectors (TRX <c>LOT_SETUP_FLYER</c>, TombEngine <c>InitializeSlot</c>).
    /// </summary>
    public const int EveryBoxStep = 20 * (int)Level.SectorSizeUnit;

    /// <summary>Gets how the engine of a game version searches the zone of a kind of enemy.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="zone">The kind of enemy.</param>
    /// <returns>The search; <see cref="EnemySearch.NoEnemy"/> for a kind the engine has no zone for.</returns>
    public static EnemySearch Of(TRVersion.Game version, EnemyZone zone)
    {
        if (version == TRVersion.Game.TombEngine)
        {
            // CreateZone gives flyers every box and CanExpandToBox skips their zone test (Game/control/lot.cpp, box.cpp).
            return zone switch
            {
                EnemyZone.Crocodile => EnemySearch.NoEnemy,
                EnemyZone.Flyer => EnemySearch.EveryBox,
                _ => EnemySearch.Zone
            };
        }

        TRVersion.Game native = version.Native();

        // TRX: Box_GetSetupZone picks the ground zone by the step of the enemy before TR4, and no enemy steps three clicks; TR1 gives climbers the
        // basic zone; LOT_CreateZone and Box_SearchLOT ignore the fly zone from TR3 on.
        return zone switch
        {
            EnemyZone.Water or EnemyZone.Amphibious => EnemySearch.NoEnemy,
            EnemyZone.Crocodile when native < TRVersion.Game.TR4 => EnemySearch.NoEnemy,
            EnemyZone.Human when native == TRVersion.Game.TR1 => EnemySearch.NoEnemy,
            EnemyZone.Flyer when native >= TRVersion.Game.TR3 => EnemySearch.EveryBox,
            _ => EnemySearch.Zone
        };
    }
}
