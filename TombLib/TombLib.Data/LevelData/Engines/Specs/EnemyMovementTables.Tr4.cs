#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

// Tomb Raider: The Last Revelation, from its decompiled source: InitialiseSlot (game/lot.cpp), the setup of the objects (game/setup.cpp) and the control routines of the enemies. TRNG runs the same.
internal static partial class EnemyMovementTables
{
    private static EnemyLimits WalkerOfTr4 => new()
    {
        Habitat = EnemyHabitat.Land,
        Zone = EnemyZone.Basic,
        StepUp = Click,
        Drop = 2 * Click
    };

    private static EnemyLimits ClimberOfTr4 => WalkerOfTr4 with { Zone = EnemyZone.Human, StepUp = Sector, Drop = Sector, Jumps = true };

    private static EnemyLimits FlyerOfTr4 => FlyerOfTr3;

    private static EnemyLimits SwimmerOfTr4 => SwimmerOfTr3;

    /// <summary>
    /// Gets the enemies that only TRNG has. The catalog names them, but the published source lacks their control routines or does not name them at all.
    /// </summary>
    public static IReadOnlySet<uint> NotKnownInTr4 { get; } = new uint[]
    {
        481, // LASER_HEAD
        484, // HYDRA
        486, // ENEMY_SUB_MARINE
        489, // FROG_MAN
        491, // FISH_EMITTER
        498, // ROBOT_CLEANER
        499, // ROBOT_STAR_WARS
        500 // MECH_WARRIOR
    }.ToFrozenSet();

    /// <summary>Gets how the enemies of Tomb Raider: The Last Revelation move.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> OfTr4 { get; } = Table(
        (Always(WalkerOfTr4),
        [
            37, // GUIDE
            47, // MUMMY
            49, // SPHINX
            53, // HORSEMAN, on his HORSE and on foot
            55, // SCORPION
            59, // TROOPS
            61, // KNIGHTS_TEMPLAR
            67, // BABOON_NORMAL
            69, // BABOON_INV
            71, // BABOON_SILENT
            73, // WILD_BOAR
            77, // DEMIGOD1
            79, // DEMIGOD2
            81, // DEMIGOD3
            91, // DOG
            95, // SAS
            102, // AHMET
            106 // SMALL_SCORPION
        ]),

        // SETHA also rises into the air to shoot, but does not fly to another place.
        (Always(WalkerOfTr4 with { Zone = EnemyZone.Skeleton, Jumps = true }),
        [
            35, // SKELETON
            45 // SETHA
        ]),

        (Always(ClimberOfTr4 with { UsesMonkeySwings = true }),
        [
            39, // VON_CROY
            41, // BADDY_1
            43 // BADDY_2
        ]),

        // It starts with these limits and has them in water. On land it steps one click only once it walks up to its target or has left the water. The search looks beyond its zone while it swims, but the
        // engine stops it at the border.
        (Varies(new EnemyLimits { Habitat = EnemyHabitat.LandAndWater, Zone = EnemyZone.Crocodile, StepUp = AnyHeight, Drop = AnyHeight }),
        [
            51 // CROCODILE
        ]),

        (Always(FlyerOfTr4),
        [
            75, // HARPY
            84, // BIG_BEETLE
            90 // BAT
        ]),

        (Always(SwimmerOfTr4),
        [
            93 // HAMMERHEAD
        ]),

        // They stand where they are. A HORSE only moves with its HORSEMAN.
        (WithoutBoxes,
        [
            57, // JEAN_YVES
            63, // MUTANT
            65, // HORSE
            97, // SAS_DYING
            104, // LARA_DOUBLE
            162 // SENTRY_GUN
        ]),

        // It drives from one AI object to the next, in the order of their OCB.
        (WithoutBoxes,
        [
            34 // ENEMY_JEEP
        ]),

        // They fly straight at Lara or at another target.
        (WithoutBoxes,
        [
            86, // WRAITH1
            87, // WRAITH2
            88, // WRAITH3
            89 // WRAITH4
        ]),

        // They are swarms.
        (WithoutBoxes,
        [
            83, // LITTLE_BEETLE
            107 // LOCUST_EMITTER
        ]));
}
