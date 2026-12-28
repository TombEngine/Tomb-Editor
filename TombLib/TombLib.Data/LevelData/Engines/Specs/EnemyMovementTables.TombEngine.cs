#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

// TombEngine, from its source: InitializeSlot (Game/control/lot.cpp), the kind of each object (LotType in Objects/TR1 to TR5) and the control routines of the enemies.
internal static partial class EnemyMovementTables
{
    private static EnemyLimits WalkerOfTombEngine => new()
    {
        Habitat = EnemyHabitat.Land,
        Zone = EnemyZone.Basic,
        StepUp = Click,
        Drop = 2 * Click
    };

    private static EnemyLimits ClimberOfTombEngine => WalkerOfTombEngine with { Zone = EnemyZone.Human, StepUp = Sector, Drop = Sector };

    private static EnemyLimits FlyerOfTombEngine => new()
    {
        Habitat = EnemyHabitat.Air,
        Zone = EnemyZone.Flyer,
        SearchesEveryBox = true,
        StepUp = AnyHeight,
        Drop = AnyHeight
    };

    private static EnemyLimits SwimmerOfTombEngine => new()
    {
        Habitat = EnemyHabitat.Water,
        Zone = EnemyZone.Water,
        StepUp = AnyHeight,
        Drop = AnyHeight
    };

    private static EnemyLimits AmphibianOfTombEngine => SwimmerOfTombEngine with { Habitat = EnemyHabitat.LandAndWater, Zone = EnemyZone.Amphibious };

    /// <summary>Gets how the enemies of TombEngine move.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> OfTombEngine { get; } = Table(
        (Always(WalkerOfTombEngine),
        [
            100, // WOLF
            101, // BEAR
            104, // BIG_SPIDER
            106, // TIGER
            113, // COMPSOGNATHUS
            115, // RAT
            119, // SPHINX
            120, // WILD_BOAR
            122, // BIG_SCORPION
            123, // SMALL_SCORPION
            124, // BABOON_NORMAL
            125, // BABOON_INV
            126, // BABOON_SILENT
            130, // HUSKIE
            131, // DOG
            135, // LION
            136, // DOBERMAN
            152, // GOON_SILENCER1
            153, // GOON_SILENCER2
            154, // GOON_SILENCER3
            156, // WORKER_SHOTGUN
            157, // WORKER_MACHINEGUN
            158, // WORKER_DUAL_REVOLVER
            159, // WORKER_FLAMETHROWER
            160, // MONK1
            161, // MONK2
            162, // KNIFETHROWER
            164, // MERCENARY_UZI
            165, // MERCENARY_AUTOPISTOLS1
            166, // MERCENARY_AUTOPISTOLS2
            169, // FLAMETHROWER_BADDY
            170, // TRIBESMAN_WITH_AX
            171, // TRIBESMAN_WITH_DARTS
            173, // MP_WITH_GUN
            176, // SAS_CAIRO
            180, // GUIDE
            182, // TROOPS
            183, // SAS
            187, // GUARD_LASER
            188, // LARSON
            189, // PIERRE
            194, // GLADIATOR
            219, // KOLD
            230, // BIRDMONSTER
            239, // COWBOY
            240, // SPEAR_GUARDIAN
            256, // MUMMY
            259, // HORSEMAN, on his HORSE and on foot
            260, // DEMIGOD1
            261, // DEMIGOD2
            262, // DEMIGOD3
            264, // KNIGHT_TEMPLAR
            265, // AHMET
            281, // BROWN_BEAST
            283, // IMP
            287, // ROMAN_GOD1
            288, // ROMAN_GOD2
            293, // CLAW_MUTANT
            297, // SKATEBOARD_KID
            298 // WINSTON
        ]),

        // With OCB 1 the RAPTOR steps a sector up and down and jumps, and the SEAL_MUTANT stands still as a trap.
        (Varies(WalkerOfTombEngine),
        [
            108, // RAPTOR
            299 // SEAL_MUTANT
        ]),

        (Always(WalkerOfTombEngine with { AvoidsBoxFlag = true }),
        [
            109, // TYRANNOSAUR
            221, // CENTAUR_MUTANT
            225, // GIANT_MUTANT
            232, // DRAGON_FRONT
            244 // SHIVA
        ]),

        // SETHA also rises into the air to shoot, but does not fly to another place.
        (Always(WalkerOfTombEngine with { Zone = EnemyZone.Skeleton, Jumps = true }),
        [
            255, // SKELETON
            263 // SETHA
        ]),

        (Always(ClimberOfTombEngine with { StepUp = 2 * Click }),
        [
            102, // APE
            103 // SMALL_SPIDER
        ]),

        // He rides a SNOWMOBILE_GUN, which he makes himself; these are its limits.
        (Varies(ClimberOfTombEngine with { StepUp = Click }),
        [
            168 // SNOWMOBILE_DRIVER
        ]),

        (Always(ClimberOfTombEngine),
        [
            111, // MONKEY
            172, // MP_WITH_STICK
            191, // MAFIA2
            192, // GUARD2
            193, // GUARD3
            195, // CYBORG
            197, // CHEF
            229, // YETI
            247, // CIVVY
            249, // LIZARD
            277, // MERCENARY
            302, // OILRED
            303, // WHITE_SOLDIER
            304, // PUNK
            305, // LONDON_MERCENARY
            306, // SWAT_GUN
            307 // PRISONER
        ]),

        // Its kind (HumanPlusJump) lets it look for a way over a jump, but it never jumps: it stops at the gap.
        (Always(ClimberOfTombEngine),
        [
            301 // HYBRID_MUTANT
        ]),

        // Some of her OCBs make her climb a tower and shoot from there.
        (Varies(ClimberOfTombEngine),
        [
            253 // SOPHIA_LEIGH_BOSS
        ]),

        (Always(ClimberOfTombEngine with { Jumps = true }),
        [
            184, // SWAT
            185, // SWAT_PLUS
            186, // GUARD1
            190, // MAFIA
            276 // SCIENTIST
        ]),

        (Always(ClimberOfTombEngine with { Jumps = true, UsesMonkeySwings = true }),
        [
            174, // BADDY1
            175, // BADDY2
            181 // VON_CROY
        ]),

        (Always(AmphibianOfTombEngine with { StepUp = Click, Drop = 2 * Click, InWater = AmphibianOfTombEngine }),
        [
            117 // CROCODILE
        ]),

        (Always(AmphibianOfTombEngine with { StepUp = Click, Drop = 3 * Click / 2, InWater = AmphibianOfTombEngine }),
        [
            116 // BIG_RAT
        ]),

        (Always(SwimmerOfTombEngine),
        [
            112, // WHALE
            129, // SHARK
            137, // HAMMERHEAD
            151, // SCUBA_DIVER
            155, // BARRACUDA
            280, // REAPER
            282, // ATTACK_SUB
            289 // LAGOON_WITCH
        ]),

        (Always(FlyerOfTombEngine),
        [
            105, // CROW
            107, // EAGLE
            118, // BAT
            121, // HARPY
            266, // BIG_BEETLE
            294 // WASP_MUTANT
        ]),

        // They fly and walk in turns, one click up and down on foot. NATLA only walks once she is badly hurt, and the WINGED_MUMMY always with OCB 8.
        (Varies(FlyerOfTombEngine),
        [
            220, // WINGED_MUMMY
            223, // NATLA
            242 // SWORD_GUARDIAN
        ]),

        // They stand where they are. A HORSE only moves with its HORSEMAN, and a SNOWMOBILE_GUN with its driver.
        (WithoutBoxes,
        [
            110, // COBRA
            138, // CROCODILE_GOD
            167, // SNOWMOBILE_GUN
            177, // SAS_DYING
            196, // SNIPER
            250, // TONY_BOSS
            252, // PUNA_BOSS
            258, // HORSE
            267, // JEAN_YVES
            272, // LARA_DOUBLE
            274, // HYDRA
            275, // LASERHEAD
            278, // WILLOWISP
            279, // INVISIBLE_GHOST
            286, // AUTO_GUN_VCI
            295, // TWIN_AUTO_GUN
            300, // BOO_MUTANT
            343 // SENTRY_GUN
        ]),

        // He stands until he turns into the dragon, which walks like DRAGON_FRONT.
        (Varies(limits: null),
        [
            231 // MARCO_BARTOLI
        ]),

        // It drives on until something stops it, and turns.
        (WithoutBoxes,
        [
            448 // ELECTRIC_CLEANER
        ]),

        // It mirrors the way of Lara.
        (WithoutBoxes,
        [
            222 // DOPPELGANGER
        ]),

        // They follow the AI_X1 and AI_X2 objects.
        (WithoutBoxes,
        [
            246, // WILLARD
            257 // ENEMY_JEEP
        ]),

        // They fly straight at a target or past it.
        (WithoutBoxes,
        [
            268, // WRAITH1
            269, // WRAITH2
            270, // WRAITH3
            271, // WRAITH4
            285 // GUNSHIP
        ]),

        // They are swarms.
        (WithoutBoxes,
        [
            114, // FISH_EMITTER
            127, // LITTLE_BEETLE
            128, // LOCUSTS
            132, // BATS_EMITTER
            133, // RATS_EMITTER
            134, // SPIDERS_EMITTER
            139, // LOCUSTS_EMITTER
            140 // BATS_EMITTER_TR3
        ]));
}
