#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

// Tomb Raider II, from the source of TRX: LOT_Setup (pathing/lot.c) and the creatures (objects/creatures). The engine picks the zone by the height of the step.
internal static partial class EnemyMovementTables
{
    private static EnemyLimits WalkerOfTr2 => WalkerOfTr1 with { Drop = 2 * Click };

    private static EnemyLimits JumperOfTr2 => WalkerOfTr2 with { Zone = EnemyZone.Basic, StepUp = 2 * Click, Drop = Sector };

    private static EnemyLimits ClimberOfTr2 => WalkerOfTr2 with { Zone = EnemyZone.Human, StepUp = Sector, Drop = Sector };

    private static EnemyLimits FlyerOfTr2 => FlyerOfTr1;

    private static EnemyLimits SwimmerOfTr2 => FlyerOfTr1 with { Habitat = EnemyHabitat.Water };

    /// <summary>Gets how the enemies of Tomb Raider II move.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> OfTr2 { get; } = Table(
        (Always(WalkerOfTr2),
        [
            15, // Doberman
            16, // Masked goon (white mask, jacket)
            17, // Masked goon (white mask, vest)
            18, // Masked goon (black mask)
            19, // Knifethrower
            20, // Shotgun goon
            21, // Rat
            30, // Gun-wielding rig worker (khaki pants)
            31, // Gun-wielding rig worker (blue jeans)
            34, // Flamethrower-wielding goon
            37, // Giant spider
            39, // Tiger
            41, // Spear-wielding Xian Guard
            46, // Bird monster
            48, // Mercenary
            49, // Mercenary (black ski mask, gray jacket)
            50, // Mercenary (black ski mask, brown jacket)
            53, // Monk with long stick
            54, // Monk with knife-end stick
            260 // The butler
        ]),

        (Always(WalkerOfTr2 with { AvoidsBoxFlag = true }),
        [
            214 // Tyrannosaur
        ]),

        // It moves the front half along, which it makes itself.
        (Always(WalkerOfTr2),
        [
            23 // Dragon (back)
        ]),

        (Always(JumperOfTr2),
        [
            36 // Spider
        ]),

        // He rides an armed snowmobile, which he makes himself; these are its limits.
        (Varies(JumperOfTr2),
        [
            52 // Mercenary snowmobile driver
        ]),

        (Always(ClimberOfTr2),
        [
            32, // Stick-wielding goon
            33, // Stick-wielding goon
            45 // Yeti
        ]),

        (Always(FlyerOfTr2),
        [
            38, // Crow
            47 // Eagle
        ]),

        (Always(SwimmerOfTr2),
        [
            28, // Barracuda
            29 // Scuba diver
        ]),

        (Always(SwimmerOfTr2 with { AvoidsBoxFlag = true }),
        [
            25 // Shark
        ]),

        // It flies when Lara is out of reach on foot, and walks one click up and down otherwise.
        (Varies(FlyerOfTr2),
        [
            43 // Sword-wielding Xian Guard
        ]),

        // They stay in their hole. The snowmobile and the front half of the dragon do nothing without the object that makes them move.
        (WithoutBoxes,
        [
            22, // Dragon (front)
            26, // Yellow moray eel
            27, // Black moray eel
            51 // Black snowmobile (with guns)
        ]),

        // He stands until he turns into the dragon, which walks like slot 23.
        (Varies(limits: null),
        [
            40 // Marco Bartoli
        ]));
}
