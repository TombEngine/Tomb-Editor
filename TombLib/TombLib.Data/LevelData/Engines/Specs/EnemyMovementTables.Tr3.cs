#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

// Tomb Raider III, from the source of TRX: LOT_Setup (pathing/lot.c) and the creatures (objects/creatures). The engine picks the zone by the height of the step.
internal static partial class EnemyMovementTables
{
    private static EnemyLimits WalkerOfTr3 => WalkerOfTr2;

    private static EnemyLimits ClimberOfTr3 => ClimberOfTr2;

    private static EnemyLimits FlyerOfTr3 => FlyerOfTr1 with { SearchesEveryBox = true };

    private static EnemyLimits SwimmerOfTr3 => FlyerOfTr3 with { Habitat = EnemyHabitat.Water };

    /// <summary>Gets how the enemies of Tomb Raider III move.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> OfTr3 { get; } = Table(
        (Always(WalkerOfTr3),
        [
            20, // Tribesman with spiked ax
            21, // Tribesman with poison-dart gun
            22, // Dog
            23, // Rat
            28, // Tiger
            37, // Mercenary
            39, // RX-Tech guy in red jacket
            40, // RX-Tech guy with gun
            41, // Dog (Antarctica)
            42, // Crawler mutant
            45, // Tinnos monster
            46, // Brute mutant (with claw)
            50, // RX-Tech flamethrower guy
            51, // London goon
            56, // London guard
            61, // MP with gun
            63, // MP with sighted gun and night sight
            70, // Temple statue
            288, // Raptor
            360, // The butler
            361 // The butler in military outfit
        ]),

        (Always(WalkerOfTr3 with { AvoidsBoxFlag = true }),
        [
            287 // Tyrannosaur
        ]),

        (Always(ClimberOfTr3),
        [
            35, // Lizard thing
            53, // Damned stick-wielding goon
            60, // MP with stick
            62, // Prisoner
            65, // Civvy
            71 // Monkey
        ]),

        (Always(ClimberOfTr3 with { Drop = 3 * Click }),
        [
            57 // Sophia-Leigh
        ]),

        (Always(FlyerOfTr3),
        [
            27, // Crow
            29, // Vulture
            44 // Tinnos wasp
        ]),

        (Always(SwimmerOfTr3),
        [
            26, // Scuba diver
            32 // Crocodile (in water)
        ]),

        (Always(SwimmerOfTr3 with { AvoidsBoxFlag = true }),
        [
            25 // Killer whale
        ]),

        // They stand where they are, or stay close to it.
        (WithoutBoxes,
        [
            31, // Crawler mutant in closet
            36, // Puna guy
            64, // Gun turret
            69, // Cobra / Rattlesnake
            73 // Tony Firehands
        ]),

        // It drives on until something stops it, and turns.
        (WithoutBoxes,
        [
            58 // Thames Wharf machine
        ]),

        // It runs straight at Lara.
        (WithoutBoxes,
        [
            34 // Compsognathus
        ]),

        // It follows the AI_X1 and AI_X2 objects around its pit.
        (WithoutBoxes,
        [
            49 // Willardspider
        ]),

        // They let out other enemies, or are swarms.
        (WithoutBoxes,
        [
            47, // Tinnos wasp emitter
            48, // Raptor respawn point
            338, // Pirahnas
            339, // Fish
            347 // Bat swarm
        ]));
}
