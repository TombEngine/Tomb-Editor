#nullable enable

using System.Collections.Generic;

namespace TombLib.LevelData.Engines.Specs;

// Tomb Raider Chronicles, from its decompiled source: InitialiseSlot (game/lot.cpp), the setup of the objects (game/setup.cpp) and the control routines of the enemies.
internal static partial class EnemyMovementTables
{
    private static EnemyLimits WalkerOfTr5 => WalkerOfTr4;

    private static EnemyLimits ClimberOfTr5 => ClimberOfTr4;

    private static EnemyLimits FlyerOfTr5 => FlyerOfTr4;

    private static EnemyLimits SwimmerOfTr5 => SwimmerOfTr4;

    /// <summary>Gets how the enemies of Tomb Raider Chronicles move.</summary>
    public static IReadOnlyDictionary<uint, EnemyMovement> OfTr5 { get; } = Table(
        (Always(WalkerOfTr5),
        [
            33, // Guard 2
            35, // Guard 3
            39, // Guard laser
            41, // Doberman
            45, // Larson
            47, // Pierre
            49, // Armed baddy 1
            55, // Guard 6
            57, // Lion
            59, // Gladiator
            61, // Roman statue
            69, // VCI worker
            77, // Brown beast
            85, // Dog
            87, // The chef
            89 // Imp
        ]),

        (Always(ClimberOfTr5),
        [
            31, // Guard 1
            37, // Guard 4
            51, // Armed baddy 2
            53 // Guard 5
        ]),

        (Always(ClimberOfTr5 with { UsesMonkeySwings = true }),
        [
            67 // Cyborg
        ]),

        (Always(FlyerOfTr5),
        [
            43, // Crow
            71 // Lighting guide
        ]),

        (Always(SwimmerOfTr5),
        [
            75, // Reaper
            79, // Lagoon Witch
            81 // Submarine
        ]),

        // They stand where they are.
        (WithoutBoxes,
        [
            63, // Small dragon
            65, // Laser head
            73, // Invisible ghost
            83, // M16 guard
            97 // Auto guns
        ]),

        // It flies past on a straight way.
        (WithoutBoxes,
        [
            91 // Gunship
        ]),

        // They are swarms.
        (WithoutBoxes,
        [
            93, // Little bat
            94, // Little rat
            95 // Spider
        ]));
}
