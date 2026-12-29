#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

// Tomb Raider, from the source of TRX: LOT_Setup (pathing/lot.c) and the creatures (objects/creatures). The engine picks the zone by the height of the step.
internal static partial class EnemyMovementTables
{
    private static EnemyLimits WalkerOfTr1 => new()
    {
        Habitat = EnemyHabitat.Land,
        Zone = EnemyZone.Skeleton,
        StepUp = Click,
        Drop = Click
    };

    private static EnemyLimits FlyerOfTr1 => new()
    {
        Habitat = EnemyHabitat.Air,
        Zone = EnemyZone.Flyer,
        StepUp = AnyHeight,
        Drop = AnyHeight
    };

    /// <summary>Gets how the enemies of Tomb Raider move.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> OfTr1 { get; } = Table(
        (Always(WalkerOfTr1),
        [
            8, // Bear
            19, // Raptor
            21, // Mutant with gun spawn point
            22, // Mutant spawn point
            27, // Larson
            28, // Pierre
            30, // Skateboard kid
            31, // Cowboy
            32, // Mr. T
            34 // Giant mutant
        ]),

        (Always(WalkerOfTr1 with { AvoidsBoxFlag = true }),
        [
            18, // Tyrannosaur
            23, // Centaur mutant
            25 // DinoWarrior
        ]),

        (Always(WalkerOfTr1 with { Drop = Sector }),
        [
            7, // Wolf
            12, // Lion (male)
            13, // Lion (female)
            14 // Panther
        ]),

        (Always(WalkerOfTr1 with { Zone = EnemyZone.Basic, StepUp = 2 * Click, Drop = Sector }),
        [
            15 // Gorilla
        ]),

        (Always(FlyerOfTr1),
        [
            9 // Bat
        ]),

        // Each turns into the other where the water begins. On land its zone does not join water, so it does not go in by itself. In water the engine keeps it under the surface, so whether it gets
        // out over a bank is not certain, though its limits allow it.
        (Varies(WalkerOfTr1 with { Habitat = EnemyHabitat.LandAndWater, InWater = FlyerOfTr1 with { Habitat = EnemyHabitat.LandAndWater } }),
        [
            10, // Crocodile (on land)
            11 // Crocodile (in water)
        ]),

        // Each turns into the other where the water begins, and keeps its limits.
        (Always(WalkerOfTr1 with { Habitat = EnemyHabitat.LandAndWater }),
        [
            16, // Giant Rat (on land)
            17 // Giant Rat (in water)
        ]),

        // It flies when Lara is out of reach on foot, and walks one click up and down otherwise.
        (Varies(FlyerOfTr1 with { StepUp = 30 * Sector, Drop = 30 * Sector, AvoidsBoxFlag = true }),
        [
            20 // Winged mutant
        ]),

        // She flies and walks in turns, one click up and down on foot. With little health left she only walks.
        (Varies(FlyerOfTr1),
        [
            33 // Winged Natla
        ]),

        // The first mirrors the way of Lara, the second stands where it is.
        (WithoutBoxes,
        [
            6, // Lara's evil twin mutant
            24 // Mummy
        ]));
}
