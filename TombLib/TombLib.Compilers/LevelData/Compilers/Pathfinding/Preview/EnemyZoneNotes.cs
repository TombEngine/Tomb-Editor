#nullable enable

using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Describes in words, for each engine and kind of enemy, the rule the generator builds a zone with and how the engine uses that zone, so an answer can say
/// what a zone means. docs/pathfinding.md compares the two in full.
/// </summary>
public static class EnemyZoneNotes
{
    /// <summary>Describes the rule the generator joins two boxes into one zone of a kind of enemy with.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="zone">The kind of enemy.</param>
    /// <returns>The rule, with heights in world units (256 per click, 1024 per sector).</returns>
    public static string Rule(TRVersion.Game version, EnemyZone zone)
        => EngineSpec.OfOrUnknown(version).Enemies.HasWaterZones ? TombEngineRule(zone) : ClassicRule(zone);

    /// <summary>Describes which enemies the engine gives a zone to and what its search checks on top of the zone.</summary>
    /// <param name="version">The game version of the level.</param>
    /// <param name="zone">The kind of enemy.</param>
    /// <returns>The note.</returns>
    public static string Engine(TRVersion.Game version, EnemyZone zone)
    {
        EnemyRules enemies = EngineSpec.OfOrUnknown(version).Enemies;

        if (enemies.HasWaterZones)
            return TombEngineNote(zone);

        return enemies.PicksZoneByKind ? LateClassicNote(zone) : EarlyClassicNote(version, enemies, zone);
    }

    // ClassicPathfindingRules.CanCross: the step is measured between the stored floors, water is the type of the room of a box.
    private static string ClassicRule(EnemyZone zone)
    {
        return zone switch
        {
            EnemyZone.Skeleton or EnemyZone.Basic => "Boxes join when their floors are at most 256 units (one click) apart, up or down, and both are in water rooms or both are not; never into a slope box. A jump joins boxes of the same floor.",
            EnemyZone.Crocodile => "As the basic zone, and any box in a water room joins as well.",
            EnemyZone.Human => "Boxes join when their floors are at most 1024 units (one sector) apart, up or down, or the box entered has a monkey swing, and both are in water rooms or both are not; never into a slope box. A jump joins boxes of the same floor.",
            _ => "Every overlap joins: any height, slopes and water included."
        };
    }

    // TombEnginePathfindingRules.CanCross.
    private static string TombEngineRule(EnemyZone zone)
    {
        return zone switch
        {
            EnemyZone.Skeleton => "Boxes join when their floors are at most 256 units (one click) apart, up or down, or over a jump; never into a slope box, and not between water and dry boxes except to wade through shallow water.",
            EnemyZone.Basic => "Boxes join when their floors are at most 256 units (one click) apart, up or down (a jump joins too, its boxes have the same floor); never into a slope box, and not between water and dry boxes except to wade through shallow water.",
            EnemyZone.Water => "Boxes join at any height, slopes included, when they are in water as the box the zone starts from is, or dry as it is.",
            EnemyZone.Amphibious => "Boxes join between water and dry; in water at any height, on dry floors, slopes included, at most 256 units (one click) apart.",
            EnemyZone.Human => "Boxes join when their floors are at most 1024 units (one sector) apart, up or down, over a jump or along a monkey swing; never into a slope box; only a monkey swing crosses between water and dry boxes, apart from wading through shallow water.",
            _ => "Boxes join at any height, slopes included, but not between water and dry boxes."
        };
    }

    // TRX: Box_GetSetupZone (pathing/box.c) picks the ground zone by step before TR4, LOT_Setup (pathing/lot.c) has the steps and drops, and
    // Box_SearchLOT ignores the fly zone from TR3 on; sharks and barracudas take LOT_SETUP_FLYER (objects/creatures/shark.c, barracuda.c).
    private static string EarlyClassicNote(TRVersion.Game version, EnemyRules enemies, EnemyZone zone)
    {
        // Only this text needs the drop of these enemies, so it is not in the spec.
        string drop = version.Native() == TRVersion.Game.TR1 ? "256" : "512";

        return zone switch
        {
            EnemyZone.Skeleton => "Before TR4 the engine picks a ground zone by the step of the enemy, not by its kind: this zone serves every enemy that steps one click, which is most of them. They step up 256 units and drop " + drop + " units (a quadruped drops 1024).",
            EnemyZone.Basic => "Before TR4 this zone serves the enemies that step two clicks (apes, spiders, the armed snowmobile), which drop 1024 units; the generator builds it with a one-click step, so they never path up or down a two-click step." + (enemies.ReadsHumanZone ? string.Empty : " TR1 also uses this zone for climbers."),
            EnemyZone.Crocodile => "Before TR4 this zone would serve enemies that step three clicks, and none does: no enemy reads it.",
            EnemyZone.Human => enemies.ReadsHumanZone
                ? "Before TR4 this zone serves the climbers, which step up and drop 1024 units."
                : "TR1 does not read this zone: it gives climbers the basic zone.",
            _ => enemies.FlyersSearchEveryBox
                ? "From TR3 on the engine does not read this zone: flyers and the enemies that swim search every box, over the overlaps that are not jumps."
                : "Flyers and the enemies that swim (sharks, barracudas) search this zone."
        };
    }

    // TR4 and later name the zone in the setup of the enemy, as TombEngine, derived from the TR5 engine, still does (TRX Box_GetSetupZone for TR4 on).
    private static string LateClassicNote(EnemyZone zone)
    {
        return zone switch
        {
            EnemyZone.Skeleton => "Skeletons search this zone, and also check each step against their own step and drop and take jumps.",
            EnemyZone.Basic => "Small enemies (dogs, mummies, scorpions and the like) search this zone, and also check each step against their own step and drop; they take no jumps.",
            EnemyZone.Crocodile => "Crocodiles search this zone.",
            EnemyZone.Human => "Humans search this zone, and also check each step against their own step and drop; only the enemies that can jump or swing take jumps and monkey swings.",
            _ => "The engine does not read this zone: flyers and the enemies that swim search every box, over the overlaps that are not jumps."
        };
    }

    // TombEngine: InitializeSlot (Game/control/lot.cpp) has the steps and drops of each kind, CanExpandToBox (Game/control/box.cpp) the search test, and
    // CreateZone (Game/control/lot.cpp) gives flyers every box.
    private static string TombEngineNote(EnemyZone zone)
    {
        return zone switch
        {
            EnemyZone.Skeleton => "Skeletons search this zone: they step up 256 units, drop 512 and take jumps.",
            EnemyZone.Basic => "Basic and blockable enemies search this zone: they step up 256 units and drop 512, and take no jumps.",
            EnemyZone.Water => "Enemies that swim search this zone, at any height; the engine keeps them below the surface.",
            EnemyZone.Amphibious => "Amphibious enemies search this zone, at any height, but only over the overlaps the compiler marks as amphibious.",
            EnemyZone.Human => "Humans search this zone: they step up and drop 1024 units, and some jump and swing on monkey bars; spiders and apes step up 512 units and drop 1024, the armed snowmobile steps up 256 and drops 1024.",
            _ => "The engine does not read this zone: it gives flyers every box of the level, skips the zone test and takes no jumps; a flyer keeps above the surface of water."
        };
    }
}
