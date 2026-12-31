#nullable enable

using System.Collections.Frozen;
using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

/// <summary>
/// The moveables that sleep until something sets them off, by engine. The lists follow the sources of the engines: a moveable is here when its work is in its control routine, which the game
/// runs only once the object is active, and when nothing else in the game makes it active. TRX runs the first three games with the same rules.
/// </summary>
/// <remarks>
/// Not here: doors, switches, pickups, key holes, pushable blocks, vehicles, animating objects and whatever a player works with, which make sense without a trigger, and what wakes by itself when Lara touches it or comes near.
/// </remarks>
internal static class SleepingSlots
{
    /// <summary>Gets the sleeping moveables of Tomb Raider.</summary>
    public static SleepingMoveables OfTr1 { get; } = new()
    {
        Idle = Set(
        [
            // Lara's evil twin mutant, Wolf, Bear, Bat, Crocodile, Crocodile, Lion, Lion, Panther, Gorilla, Giant Rat, Giant Rat, Tyrannosaur, Raptor, Winged mutant.
            6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20,

            // Mutant with gun spawn point, Mutant spawn point, Centaur mutant, DinoWarrior, Larson, Pierre, Skateboard kid, Cowboy, Mr. T, Winged Natla.
            21, 22, 23, 25, 27, 28, 30, 31, 32, 33,

            // Giant mutant, Wall-mounted dartgun, Lightning ball, Waterfall mist, Lava particle emitter.
            34, 40, 46, 170, 177
        ]),

        Still = Set(
        [
            // Mummy, Swinging blade, Boulder, Slamming doors, Sword of Damocles, Thor's hammer's handle, Movable tall block, Falling ceiling, Falling ceiling 2.
            24, 36, 38, 42, 43, 44, 52, 53, 54,

            // Cogs, Cogs, Cogs, Centaur statue, Mutant egg and holder, Flowing Atlantean lava, Mutant egg and holder.
            74, 75, 76, 161, 163, 180, 181
        ]),

        WokenBy = new Dictionary<uint, IReadOnlyList<MoveableWaker>>()
    };

    /// <summary>Gets the sleeping moveables of Tomb Raider II.</summary>
    public static SleepingMoveables OfTr2 { get; } = new()
    {
        Idle = Set(
        [
            // Doberman, Masked goon, Masked goon, Masked goon, Knifethrower, Shotgun goon, Rat, Shark, Yellow moray eel, Black moray eel, Barracuda, Scuba diver.
            15, 16, 17, 18, 19, 20, 21, 25, 26, 27, 28, 29,

            // Gun-wielding rig worker, Gun-wielding rig worker, Stick-wielding goon, Stick-wielding goon, Flamethrower-wielding goon, Spider, Giant spider, Tiger.
            30, 31, 32, 33, 34, 36, 37, 39,

            // Marco Bartoli, Yeti, Bird monster, Mercenary, Mercenary, Mercenary, Black snowmobile, Mercenary snowmobile driver, Monk with long stick.
            40, 45, 46, 48, 49, 50, 51, 52, 53,

            // Monk with knife-end stick, Wall-mounted disk shooter, Alarm, Dripping water, Tyrannosaur, Singing birds, Bartoli's Hideout clock, Waterfall mist.
            54, 62, 212, 213, 214, 215, 216, 244,

            // Spark emitter, Door bell, Alarm bell, The butler.
            251, 257, 258, 260
        ]),

        Still = Set(
        [
            // Spear-wielding Xian Guard, Sword-wielding Xian Guard, Swinging sandbag, Boulder, Slamming door, Airplane propeller, Power saw, Overhead pulley hook.
            41, 43, 58, 60, 64, 76, 77, 78,

            // Sandbag, Rolling spindle, Wall-mounted knife blade, Statue with knife blade, Multiple boulders, Detachable icicles, Spiky moveable wall.
            79, 80, 81, 82, 83, 84, 85,

            // Spiky ceiling segment, Underwater propeller, Air fan, Swinging box, Rolling storage drums.
            87, 94, 95, 96, 101
        ]),

        WokenBy = new Dictionary<uint, IReadOnlyList<MoveableWaker>>
        {
            // Shotgun goon, by Final level counter.
            [20] = [new(262)]
        }
    };

    /// <summary>Gets the sleeping moveables of Tomb Raider III.</summary>
    public static SleepingMoveables OfTr3 { get; } = new()
    {
        Idle = Set(
        [
            // Tribesman with spiked ax, Tribesman with poison-dart gun, Dog, Rat, Killer whale, Scuba diver, Crow, Tiger, Vulture, Crocodile, Compsognathus.
            20, 21, 22, 23, 25, 26, 27, 28, 29, 32, 34,

            // Lizard thing, Puna guy, Mercenary, RX-Tech guy in red jacket, RX-Tech guy with gun, Dog, Crawler mutant, Tinnos wasp, Tinnos monster, Brute mutant.
            35, 36, 37, 39, 40, 41, 42, 44, 45, 46,

            // Tinnos wasp emitter, Raptor respawn point, Willardspider, RX-Tech flamethrower guy, London goon, 'Damned' stick-wielding goon, London guard.
            47, 48, 49, 50, 51, 53, 56,

            // Sophia-Leigh, MP with stick, MP with gun, Prisoner, MP with sighted gun and night sight, Gun turret, Civvy, Cobra, Monkey, Tony Firehands.
            57, 60, 61, 62, 63, 64, 65, 69, 71, 73,

            // Dart emitter, bird tweeter 1, Tyrannosaur, Raptor, bird tweeter 2, clock chimes, Laser sweeper, Electrified Field, Waterfall mist, Light, on/off light.
            91, 286, 287, 288, 289, 290, 291, 292, 305, 319, 320,

            // Light #2, Pulsating Light, Red Light, Green Light, Blue Light, Light #3, Light #4, Flame emitter, Flame emitter 2, Flame emitter 3, Flame emitter 4.
            321, 322, 324, 325, 326, 327, 328, 330, 331, 332, 333,

            // Smoke #2, Smoke #3, Smoke #4, Greenish Smoke, Pirahnas, Fish, Bat swarm, Door bell, Lara alarm, The butler, The butler in military outfit and target.
            334, 335, 336, 337, 338, 339, 347, 357, 358, 360, 361
        ]),

        Still = Set(
        [
            // Thames Wharf machine, Temple statue, Heavy swinging thing, Boulder, Giant boulder, Spiked frame, power saw, Overhead pulley hook, Falling fragments.
            58, 70, 86, 88, 89, 94, 105, 106, 107,

            // Rolling spindle, Subway train, Wall-mounted knife blade, rolling ball 2, Detachable stalacites, Spiky moveable wall, Spiky moveable vertical wall.
            108, 110, 111, 112, 113, 114, 116,

            // Underwater propeller, Fan, Heavy stamper, rolling ball 3, Fire-breathing dragon statue, Alarm light.
            119, 120, 121, 126, 282, 318
        ]),

        WokenBy = new Dictionary<uint, IReadOnlyList<MoveableWaker>>
        {
            // Lizard thing, by Puna guy.
            [35] = [new(36)],

            // Tinnos wasp, by Tinnos wasp emitter.
            [44] = [new(47)],

            // Raptor, by Raptor respawn point.
            [288] = [new(48)],

            // Flame emitter, by Earthquake.
            [330] = [new(365)]
        }
    };

    /// <summary>Gets the sleeping moveables of Tomb Raider: The Last Revelation.</summary>
    public static SleepingMoveables OfTr4 { get; } = new()
    {
        Idle = Set(
        [
            // ENEMY_JEEP, SKELETON, GUIDE, VON_CROY, BADDY_1, BADDY_2, SETHA, MUMMY, SPHINX, CROCODILE, HORSEMAN, SCORPION, TROOPS, KNIGHTS_TEMPLAR, MUTANT.
            34, 35, 37, 39, 41, 43, 45, 47, 49, 51, 53, 55, 59, 61, 63,

            // BABOON_NORMAL, BABOON_INV, BABOON_SILENT, WILD_BOAR, HARPY, DEMIGOD1, DEMIGOD2, DEMIGOD3, LITTLE_BEETLE, BIG_BEETLE, WRAITH1, WRAITH2, WRAITH3.
            67, 69, 71, 73, 75, 77, 79, 81, 83, 84, 86, 87, 88,

            // WRAITH4, BAT, DOG, HAMMERHEAD, SAS, AHMET, LARA_DOUBLE, SMALL_SCORPION, FISH, DART_EMITTER, HOMING_DART_EMITTER, TEETH_SPIKES, JOBY_SPIKES.
            89, 90, 91, 93, 95, 102, 104, 106, 107, 115, 116, 132, 133,

            // FLAME_EMITTER, FLAME_EMITTER2, FLAME_EMITTER3, ROPE, SENTRY_GUN, SMOKE_EMITTER_WHITE, SMOKE_EMITTER_BLACK, STEAM_EMITTER, WATERFALLMIST, RED_LIGHT.
            143, 144, 145, 146, 162, 380, 381, 382, 385, 391,

            // GREEN_LIGHT, BLUE_LIGHT, AMBER_LIGHT, WHITE_LIGHT, BLINKING_LIGHT, KILL_ALL_TRIGGERS, TRIGGER_TRIGGERER.
            392, 393, 394, 395, 396, 407, 408
        ]),

        Still = Set(
        [
            // FALLING_CEILING, ROLLINGBALL, SLICER_DICER, CHAIN, PLOUGH, STARGATE, HAMMER, COG, SPIKEBALL, TWOBLOCK_PLATFORM, SQUISHY_BLOCK1, SQUISHY_BLOCK2.
            117, 130, 134, 135, 136, 137, 138, 140, 141, 150, 154, 155,

            // FLOOR_4BLADE, ROOF_4BLADE, BIRD_BLADE, CATWALK_BLADE, MOVING_BLADE, PLINTH_BLADE, SETH_BLADE.
            166, 167, 168, 169, 170, 171, 172
        ]),

        WokenBy = new Dictionary<uint, IReadOnlyList<MoveableWaker>>
        {
            // BADDY_1, by BADDY_1 or BADDY_2.
            [41] = [new(41, 1000), new(43, 1000)],

            // BADDY_2, by BADDY_1 or BADDY_2.
            [43] = [new(41, 1000), new(43, 1000)],

            // FLAME_EMITTER, by BURNING_TORCH_ITEM or EARTHQUAKE.
            [143] = [new(247), new(383)],

            // FLAME_EMITTER2, by BURNING_TORCH_ITEM.
            [144] = [new(247)]
        }
    };

    /// <summary>Gets the sleeping moveables of Tomb Raider Chronicles.</summary>
    public static SleepingMoveables OfTr5 { get; } = new()
    {
        Idle = Set(
        [
            // Guard 1, Guard 2, Guard 3, Guard 4, Guard laser, Doberman, Crow, Pierre, Armed baddy 1, Armed baddy 2, Guard 5, Guard 6, Lion, Gladiator, Laser head.
            31, 33, 35, 37, 39, 41, 43, 47, 49, 51, 53, 55, 57, 59, 65,

            // Cyborg, VCI worker, Lighthing Guide, Invisible ghost, Reaper, Brown beast, Submarine, M16 guard, The chef, Imp, Little bat, Little rat, Spider.
            67, 69, 71, 73, 75, 77, 81, 83, 87, 89, 93, 94, 95,

            // Auto guns, Dart emitter, Fast dart emitter, Spikes, Big flame, Torch flame, Death flame, Gas fire, Rope, Electric fence, Explosion, Gas emitter.
            97, 100, 101, 117, 121, 122, 123, 124, 126, 147, 149, 160,

            // Smoke emitter white, Smoke emitter black, Steam emitter, Waterfall mist, Color light, Blinking light, Pulse light, Strobe light, Electrical light.
            363, 364, 365, 368, 372, 373, 374, 375, 376,

            // Laser, Steam laser, Floor laser, Kill all triggers, Trigger triggerer.
            390, 391, 392, 393, 394
        ]),

        Still = Set(
        [
            // Roman statue, Electricity wires, Falling ceiling, Rolling ball, Ram, Robot arm.
            61, 98, 102, 114, 118, 142
        ]),

        WokenBy = new Dictionary<uint, IReadOnlyList<MoveableWaker>>
        {
            // Big flame, by Torch item or Earthquake.
            [121] = [new(241), new(366)],

            // Torch flame, by Torch item.
            [122] = [new(241)],

            // Rolling ball, by VCI worker.
            [114] = [new(69)]
        }
    };

    /// <summary>Gets the sleeping moveables of Tomb Engine.</summary>
    public static SleepingMoveables OfTombEngine { get; } = new()
    {
        Idle = Set(
        [
            // WOLF, BEAR, APE, SMALL_SPIDER, BIG_SPIDER, CROW, TIGER, EAGLE, RAPTOR, TYRANNOSAUR, COBRA, MONKEY, WHALE, COMPSOGNATHUS, FISH_EMITTER, RAT, BIG_RAT.
            100, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116,

            // CROCODILE, BAT, SPHINX, WILD_BOAR, HARPY, BIG_SCORPION, SMALL_SCORPION, BABOON_NORMAL, BABOON_INV, BABOON_SILENT, LITTLE_BEETLE, LOCUSTS, SHARK.
            117, 118, 119, 120, 121, 122, 123, 124, 125, 126, 127, 128, 129,

            // HUSKIE, DOG, BATS_EMITTER, RATS_EMITTER, SPIDERS_EMITTER, LION, DOBERMAN, HAMMERHEAD, CROCODILE_GOD, LOCUSTS_EMITTER, BATS_EMITTER_TR3, SCUBA_DIVER.
            130, 131, 132, 133, 134, 135, 136, 137, 138, 139, 140, 151,

            // GOON_SILENCER1, GOON_SILENCER2, GOON_SILENCER3, BARRACUDA, WORKER_SHOTGUN, WORKER_MACHINEGUN, WORKER_DUAL_REVOLVER, WORKER_FLAMETHROWER, MONK1, MONK2.
            152, 153, 154, 155, 156, 157, 158, 159, 160, 161,

            // KNIFETHROWER, MERCENARY_UZI, MERCENARY_AUTOPISTOLS1, MERCENARY_AUTOPISTOLS2, SNOWMOBILE_GUN, SNOWMOBILE_DRIVER, FLAMETHROWER_BADDY, TRIBESMAN_WITH_AX.
            162, 164, 165, 166, 167, 168, 169, 170,

            // TRIBESMAN_WITH_DARTS, MP_WITH_STICK, MP_WITH_GUN, BADDY1, BADDY2, SAS_CAIRO, GUIDE, VON_CROY, TROOPS, SAS, SWAT, SWAT_PLUS, GUARD1, GUARD_LASER.
            171, 172, 173, 174, 175, 176, 180, 181, 182, 183, 184, 185, 186, 187,

            // LARSON, PIERRE, MAFIA, MAFIA2, GUARD2, GUARD3, CYBORG, SNIPER, CHEF, KOLD, WINGED_MUMMY, CENTAUR_MUTANT, NATLA, GIANT_MUTANT, YETI, BIRDMONSTER.
            188, 189, 190, 191, 192, 193, 195, 196, 197, 219, 220, 221, 223, 225, 229, 230,

            // MARCO_BARTOLI, DRAGON_FRONT, COWBOY, WILLARD, CIVVY, LIZARD, TONY_BOSS, PUNA_BOSS, SOPHIA_LEIGH_BOSS, SKELETON, MUMMY, ENEMY_JEEP, HORSEMAN, DEMIGOD1.
            231, 232, 239, 246, 247, 249, 250, 252, 253, 255, 256, 257, 259, 260,

            // DEMIGOD2, DEMIGOD3, SETHA, KNIGHT_TEMPLAR, AHMET, BIG_BEETLE, WRAITH1, WRAITH2, WRAITH3, WRAITH4, LARA_DOUBLE, HYDRA, LASERHEAD, SCIENTIST, MERCENARY.
            261, 262, 263, 264, 265, 266, 268, 269, 270, 271, 272, 274, 275, 276, 277,

            // WILLOWISP, INVISIBLE_GHOST, REAPER, BROWN_BEAST, ATTACK_SUB, IMP, GUNSHIP, AUTO_GUN_VCI, LAGOON_WITCH, CLAW_MUTANT, WASP_MUTANT, TWIN_AUTO_GUN.
            278, 279, 280, 281, 282, 283, 285, 286, 289, 293, 294, 295,

            // SKATEBOARD_KID, WINSTON, SEAL_MUTANT, BOO_MUTANT, HYBRID_MUTANT, OILRED, WHITE_SOLDIER, PUNK, LONDON_MERCENARY, SWAT_GUN, PRISONER, DISK_SHOOTER.
            297, 298, 299, 300, 301, 302, 303, 304, 305, 306, 307, 322,

            // TEETH_SPIKES, JOBY_SPIKES, SENTRY_GUN, FLAME_EMITTER, FLAME_EMITTER2, FLAME_EMITTER3, ROPE, DART_EMITTER, HOMING_DART_EMITTER, LASER_BEAM, EXPLOSION.
            341, 342, 343, 359, 360, 361, 363, 369, 370, 426, 446,

            // ELECTRIC_BALL, SMOKE_EMITTER_WHITE, SMOKE_EMITTER_BLACK, SMOKE_EMITTER, WATERFALLMIST, COLOR_LIGHT, BLINKING_LIGHT, PULSE_LIGHT, STROBE_LIGHT.
            451, 1020, 1021, 1022, 1026, 1031, 1032, 1033, 1034,

            // ELECTRICAL_LIGHT, LENS_FLARE, TELEPORTER, LASER_BARRIER, KILL_ALL_TRIGGERS, TRIGGER_TRIGGERER, EMBER_EMITTER, WATERFALL_EMITTER, FIREFLY_EMITTER.
            1035, 1036, 1049, 1051, 1054, 1055, 1057, 1088, 1089
        ]),

        Still = Set(
        [
            // GLADIATOR, SPEAR_GUARDIAN, SWORD_GUARDIAN, SHIVA, ROLLING_SPINDLE, WALL_MOUNTED_BLADE, STATUE_WITH_BLADE, COG, SPIKEBALL, FLOOR_4BLADES.
            194, 240, 242, 244, 321, 324, 325, 326, 327, 328,

            // CEILING_4BLADES, CATWALK_BLADE, SETH_BLADE, PLINTH_BLADE, SLICER_DICER, BIRD_BLADE, CHAIN, PLOUGH, STARGATE, SPIKY_WALL, SPIKY_CEILING, MOVING_BLADE.
            329, 330, 331, 332, 333, 334, 335, 336, 337, 339, 340, 345,

            // HAMMER, ROME_HAMMER, ELECTRICAL_CABLES, FALLING_CEILING, ROLLINGBALL, PROPELLER_H, PROPELLER_V, TWOBLOCK_PLATFORM, WRECKING_BALL.
            348, 357, 366, 371, 383, 385, 386, 388, 403,

            // SQUISHY_BLOCK_HORIZONTAL, SQUISHY_BLOCK_VERTICAL, CLASSIC_ROLLINGBALL, BIG_ROLLINGBALL, TRAIN, DAMOCLES_SWORD, ELECTRIC_CLEANER, SWINGING_BLADE.
            424, 425, 433, 434, 445, 447, 448, 450,

            // THOR_HAMMER_HANDLE, MOVING_LASER, TURNING_WALL_BLADE, TURNING_CEILING_BLADE, FIRE_PENDULUM, HEAVY_STAMPER, DRILL_BIT, SPIKED_FRAME, SWINGING_SANDBAG.
            453, 455, 456, 457, 458, 459, 460, 461, 462,

            // SWINGING_BOX, OVERHEAD_PULLEY_HOOK, SWINGING_IRON_ANCHOR, SWINGING_SPIKE_BAG, CIRCULAR_SAW, ROLLING_BARRELS, MULTIPLE_BOULDERS, FAN, LARGE_FAN.
            463, 464, 465, 466, 467, 468, 469, 470, 471,

            // FALLING_SPIKES, TUNNEL_BORER, AIRPLANE_PROPELLER, ROTATING_KNIFE_DISK, FALLING_SANDBAG.
            472, 473, 474, 475, 477
        ]),

        WokenBy = new Dictionary<uint, IReadOnlyList<MoveableWaker>>
        {
            // BADDY1, by BADDY1 or BADDY2.
            [174] = [new(174, 1000), new(175, 1000)],

            // BADDY2, by BADDY1 or BADDY2.
            [175] = [new(174, 1000), new(175, 1000)],

            // LIZARD, by PUNA_BOSS.
            [249] = [new(252)],

            // DRAGON_FRONT, by MARCO_BARTOLI.
            [232] = [new(231)],

            // FLAME_EMITTER, by BURNING_TORCH_ITEM or EARTHQUAKE.
            [359] = [new(752), new(1024)],

            // FLAME_EMITTER2, by BURNING_TORCH_ITEM.
            [360] = [new(752)]
        }
    };

    private static FrozenSet<uint> Set(IEnumerable<uint> slots)
        => slots.ToFrozenSet();
}
