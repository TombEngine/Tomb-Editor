using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// The tables of how the enemies of each engine move (<see cref="EnemyRules.Movements"/>): that they name slots of the engine, forget no enemy in silence and fit the search of the engine, and a
/// few enemies by hand. The paths and lines are those of the sources that docs/pathfinding.md names.
/// </summary>
[TestClass]
public class EnemyMovementsTests
{
    private const int Click = Level.FullClickHeight;
    private const int Sector = 4 * Click;
    private const int AnyHeight = 20 * Sector;

    // The slots of the catalogs where the enemies are, with the other creatures and parts of enemies between them.
    private static readonly Dictionary<TRVersion.Game, (uint First, uint Last)[]> s_creatures = new()
    {
        [TRVersion.Game.TR1] = [(6, 34)],
        [TRVersion.Game.TR2] = [(15, 54), (214, 214), (256, 256), (260, 260)],
        [TRVersion.Game.TR3] = [(20, 73), (287, 288), (338, 339), (347, 347), (360, 361)],
        [TRVersion.Game.TR4] = [(34, 107), (162, 162), (481, 491), (498, 500)],
        [TRVersion.Game.TR5] = [(31, 97)],
        [TRVersion.Game.TombEngine] = [(100, 308), (343, 343), (448, 448), (451, 451)]
    };

    // The enemies whose movement no source settles. One that is found out moves to the table.
    private static readonly Dictionary<TRVersion.Game, uint[]> s_notKnown = new()
    {
        [TRVersion.Game.TR1] = [],
        [TRVersion.Game.TR2] = [],
        [TRVersion.Game.TR3] = [],

        // Only TRNG has these. The catalog names them, but the published source lacks their control routines or does not name them at all:
        // LASER_HEAD, HYDRA, ENEMY_SUB_MARINE, FROG_MAN, FISH_EMITTER, ROBOT_CLEANER, ROBOT_STAR_WARS, MECH_WARRIOR.
        [TRVersion.Game.TR4] = [481, 484, 486, 489, 491, 498, 499, 500],
        [TRVersion.Game.TR5] = [],
        [TRVersion.Game.TombEngine] = []
    };

    // What stands between the enemies in the catalogs, and what sleeps like an enemy until a trigger sets it off, without being one.
    private static readonly Dictionary<TRVersion.Game, uint[]> s_noEnemies = new()
    {
        [TRVersion.Game.TR1] =
        [
            // Skateboard.
            29,

            // Traps, statues and eggs that set off others, mist and lava.
            36, 38, 40, 42, 43, 44, 46, 52, 53, 54, 74, 75, 76, 161, 163, 170, 177, 180, 181
        ],

        [TRVersion.Game.TR2] =
        [
            // Gondola, the statues of the two Xian Guards, a dying monk of a scene.
            24, 42, 44, 256,

            // Traps, alarms, bells, clocks, birds that are only heard, drips and mist.
            58, 60, 62, 64, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 87, 94, 95, 96, 101, 212, 213, 215, 216, 244, 251, 257, 258
        ],

        [TRVersion.Game.TR3] =
        [
            // Kill all triggers, assault-course target, raptor hung by rope, three wires.
            24, 30, 38, 66, 67, 68,

            // Traps, lights, flames, smoke, bells and mist.
            86, 88, 89, 91, 94, 105, 106, 107, 108, 110, 111, 112, 113, 114, 116, 119, 120, 121, 126, 282, 286, 289, 290, 291, 292, 305, 318, 319, 320, 321, 322, 324, 325, 326, 327, 328, 330, 331, 332,
            333, 334, 335, 336, 337, 357, 358
        ],

        [TRVersion.Game.TR4] =
        [
            // The second models of the enemies.
            36, 38, 40, 42, 44, 46, 48, 50, 52, 54, 56, 58, 60, 62, 64, 66, 68, 70, 72, 74, 76, 78, 80, 82, 85, 92, 94, 96, 98, 100, 103, 105, 487,

            // SAS_CAPTAIN and SAS_DRAG_BLOKE of a scene, and parts and shots of the enemies of TRNG.
            99, 101, 482, 483, 485, 488, 490,

            // Traps, lights, flames, smoke and mist.
            115, 116, 117, 130, 132, 133, 134, 135, 136, 137, 138, 140, 141, 143, 144, 145, 146, 150, 154, 155, 166, 167, 168, 169, 170, 171, 172, 380, 381, 382, 385, 391, 392, 393, 394, 395, 396, 407, 408
        ],

        [TRVersion.Game.TR5] =
        [
            // The second models of the enemies, and the chef's, which is a door.
            32, 34, 36, 38, 40, 42, 44, 46, 48, 50, 52, 54, 56, 58, 60, 62, 64, 66, 68, 70, 72, 74, 76, 78, 80, 82, 84, 86, 88, 90, 92,

            // Spider generator, to which the engine gives nothing to do: the slot of the spider is the generator.
            96,

            // Traps, lights, flames, smoke and mist.
            98, 100, 101, 102, 114, 117, 118, 121, 122, 123, 124, 126, 142, 147, 149, 160, 363, 364, 365, 368, 372, 373, 374, 375, 376, 390, 391, 392, 393, 394
        ],

        [TRVersion.Game.TombEngine] =
        [
            // Shots, bones, spheres, shields, statues and the back of the dragon, which its front moves.
            150, 163, 227, 228, 233, 234, 235, 236, 237, 238, 241, 243, 245, 251, 254, 284, 290, 291, 292, 296,

            // SAS_CAPTAIN and SAS_DRAG_BLOKE of a scene.
            178, 179,

            // MUTANT2 and WASP_MUTANT_EMITTER, to which the engine gives nothing to do.
            248, 308,

            // Traps, lights, flames, smoke and mist.
            321, 322, 324, 325, 326, 327, 328, 329, 330, 331, 332, 333, 334, 335, 336, 337, 339, 340, 341, 342, 345, 348, 357, 359, 360, 361, 363, 366, 369, 370, 371, 383, 385, 386, 388, 403, 424, 425,
            426, 433, 434, 445, 446, 447, 450, 451, 453, 455, 456, 457, 458, 459, 460, 461, 462, 463, 464, 465, 466, 467, 468, 469, 470, 471, 472, 473, 474, 475, 477, 1020, 1021, 1022, 1026, 1031, 1032,
            1033, 1034, 1035, 1036, 1049, 1051, 1054, 1055, 1057, 1088, 1089
        ]
    };

    private static IEnumerable<TRVersion.Game> Versions => TRVersion.AllVersions;

    [TestMethod]
    public void EverySlotOfATableIsAMoveableOfItsEngine()
    {
        CatalogSetup.EnsureLoaded();

        foreach (TRVersion.Game version in Versions)
        {
            uint[] strange = [.. MovementsOf(version).Keys.Except(TrCatalog.GetAllMoveables(version).Keys)];
            Assert.AreEqual(0, strange.Length, $"{version}: {string.Join(", ", strange)}");
        }
    }

    [TestMethod]
    public void EveryCreatureOfTheCatalogsAndEverySleepingMoveableIsInOneOfTheLists()
    {
        CatalogSetup.EnsureLoaded();

        foreach (TRVersion.Game version in s_creatures.Keys)
        {
            SleepingMoveables sleeping = EngineSpec.Of(version).Objects.SleepingMoveables;
            IEnumerable<uint> creatures = TrCatalog.GetAllMoveables(version).Keys.Where(slot => s_creatures[version].Any(range => slot >= range.First && slot <= range.Last));
            uint[][] lists = [[.. MovementsOf(version).Keys], s_notKnown[version], s_noEnemies[version]];
            uint[] listed = [.. lists.SelectMany(static list => list)];

            uint[] forgotten = [.. creatures.Concat(sleeping.Idle).Concat(sleeping.Still).Except(listed)];
            Assert.AreEqual(0, forgotten.Length, $"{version}, in none of the lists: {string.Join(", ", forgotten)}");
            Assert.AreEqual(listed.Length, listed.Distinct().Count(), $"{version}: a slot is in two lists or twice in one");
        }
    }

    [TestMethod]
    public void TheVersionsThatExtendAGameHaveItsEnemies_AndAnUnknownEngineHasNone()
    {
        Assert.AreSame(MovementsOf(TRVersion.Game.TR1), MovementsOf(TRVersion.Game.TR1X));
        Assert.AreSame(MovementsOf(TRVersion.Game.TR2), MovementsOf(TRVersion.Game.TR2X));
        Assert.AreSame(MovementsOf(TRVersion.Game.TR3), MovementsOf(TRVersion.Game.TR3X));
        Assert.AreSame(MovementsOf(TRVersion.Game.TR4), MovementsOf(TRVersion.Game.TRNG));
        Assert.AreSame(MovementsOf(TRVersion.Game.TR4), MovementsOf(TRVersion.Game.TRNGCE));
        Assert.AreEqual(0, EngineSpec.OfOrUnknown((TRVersion.Game)9999).Enemies.Movements.Count);
    }

    [TestMethod]
    public void EveryLimitFitsTheSearchOfItsEngine()
    {
        foreach (TRVersion.Game version in Versions)
        {
            foreach ((uint slot, EnemyMovement movement) in MovementsOf(version))
            {
                if (movement.Limits is not EnemyLimits limits)
                    continue;

                Check(limits);

                if (limits.InWater is not EnemyLimits inWater)
                    continue;

                Assert.AreEqual(EnemyHabitat.LandAndWater, limits.Habitat, $"{version}, slot {slot}");
                Assert.AreEqual(limits.Habitat, inWater.Habitat, $"{version}, slot {slot}");
                Assert.IsNull(inWater.InWater, $"{version}, slot {slot}");
                Check(inWater);

                void Check(EnemyLimits checkedLimits)
                {
                    EnemyRules rules = EngineSpec.Of(version).Enemies;
                    EnemySearch search = EnemySearches.Of(version, checkedLimits.Zone);
                    string where = $"{version}, slot {slot}";

                    Assert.AreNotEqual(EnemySearch.NoEnemy, search, where);
                    Assert.IsTrue(checkedLimits.StepUp >= Click && checkedLimits.Drop >= Click, where);
                    Assert.IsFalse(checkedLimits.UsesMonkeySwings && version.Native() < TRVersion.Game.TR4, where + ": no enemy uses a monkey swing before TR4");
                    Assert.IsFalse(checkedLimits.Jumps && !rules.UsesJumps, where);

                    Assert.AreEqual(search == EnemySearch.EveryBox, checkedLimits.SearchesEveryBox, where);
                }
            }
        }
    }

    [TestMethod]

    // Wolf: LOT_SETUP_QUADRUPED (objects/creatures/wolf.c:227, pathing/lot.c:35-42).
    [DataRow(TRVersion.Game.TR1, 7u, EnemyZone.Skeleton, Click, Sector)]

    // Bear: LOT_SETUP_DEFAULT (objects/setup.c:81, pathing/lot.c:17-24), which drops one click in this game only.
    [DataRow(TRVersion.Game.TR1, 8u, EnemyZone.Skeleton, Click, Click)]

    // Gorilla: LOT_SETUP_JUMPER (objects/creatures/ape.c:256, pathing/lot.c:44-51).
    [DataRow(TRVersion.Game.TR1, 15u, EnemyZone.Basic, 2 * Click, Sector)]
    [DataRow(TRVersion.Game.TR2, 15u, EnemyZone.Skeleton, Click, 2 * Click)]

    // Yeti: LOT_SETUP_CLIMBER (objects/creatures/yeti.c:320, pathing/lot.c:53-60).
    [DataRow(TRVersion.Game.TR2, 45u, EnemyZone.Human, Sector, Sector)]

    // Sophia-Leigh drops three clicks (objects/creatures/sophia.c:929-930).
    [DataRow(TRVersion.Game.TR3, 57u, EnemyZone.Human, Sector, 3 * Click)]
    [DataRow(TRVersion.Game.TR3, 71u, EnemyZone.Human, Sector, Sector)]

    // MUMMY: game/lot.cpp:167-182.
    [DataRow(TRVersion.Game.TR4, 47u, EnemyZone.Basic, Click, 2 * Click)]

    // Guard 2 is not in the list of InitialiseSlot, so it keeps the limits at its start (game/lot.cpp:145-149).
    [DataRow(TRVersion.Game.TR5, 33u, EnemyZone.Basic, Click, 2 * Click)]

    // APE: LotType::Ape (Objects/TR1/tr1_objects.cpp:80, Game/control/lot.cpp:322-327).
    [DataRow(TRVersion.Game.TombEngine, 102u, EnemyZone.Human, 2 * Click, Sector)]

    // MONKEY: LotType::Human (Objects/TR3/tr3_objects.cpp:279).
    [DataRow(TRVersion.Game.TombEngine, 111u, EnemyZone.Human, Sector, Sector)]
    public void AWalkerHasTheZoneAndTheStepsOfTheSource(TRVersion.Game version, uint slot, EnemyZone zone, int stepUp, int drop)
    {
        var expected = new EnemyLimits { Habitat = EnemyHabitat.Land, Zone = zone, StepUp = stepUp, Drop = drop };
        Assert.AreEqual(new EnemyMovement(expected), MovementsOf(version)[slot]);
    }

    [TestMethod]

    // VON_CROY: game/lot.cpp:155-164.
    [DataRow(TRVersion.Game.TR4, 39u, EnemyZone.Human, true, true)]

    // SKELETON: game/lot.cpp:184-190.
    [DataRow(TRVersion.Game.TR4, 35u, EnemyZone.Skeleton, true, false)]

    // Guard 1: game/lot.cpp:153-161. Cyborg: game/lot.cpp:174-180.
    [DataRow(TRVersion.Game.TR5, 31u, EnemyZone.Human, true, false)]
    [DataRow(TRVersion.Game.TR5, 67u, EnemyZone.Human, true, true)]

    // BADDY1: LotType::HumanPlusJumpAndMonkey (Objects/TR4/tr4_objects.cpp:213). CYBORG: LotType::Human (Objects/TR5/tr5_objects.cpp:414), so it does less than in Tomb Raider Chronicles.
    [DataRow(TRVersion.Game.TombEngine, 174u, EnemyZone.Human, true, true)]
    [DataRow(TRVersion.Game.TombEngine, 195u, EnemyZone.Human, false, false)]
    [DataRow(TRVersion.Game.TombEngine, 255u, EnemyZone.Skeleton, true, false)]

    // HYBRID_MUTANT: LotType::HumanPlusJump (Objects/TR3/tr3_objects.cpp:501), but Objects/TR3/Entity/HybridMutant.cpp never starts a jump.
    [DataRow(TRVersion.Game.TombEngine, 301u, EnemyZone.Human, false, false)]
    public void OnlySomeEnemiesJumpAndUseMonkeySwings(TRVersion.Game version, uint slot, EnemyZone zone, bool jumps, bool usesMonkeySwings)
    {
        EnemyLimits limits = LimitsOf(version, slot);
        Assert.AreEqual((zone, jumps, usesMonkeySwings), (limits.Zone, limits.Jumps, limits.UsesMonkeySwings));
    }

    [TestMethod]

    // Bat (objects/creatures/bat.c:153), Crow (bird.c:206), BAT (game/lot.cpp:199-204), Reaper (game/lot.cpp:163-172 and water_creature in game/setup.cpp), SHARK (tr2_objects.cpp:66).
    [DataRow(TRVersion.Game.TR1, 9u, EnemyHabitat.Air, EnemyZone.Flyer, false)]
    [DataRow(TRVersion.Game.TR3, 27u, EnemyHabitat.Air, EnemyZone.Flyer, true)]
    [DataRow(TRVersion.Game.TR4, 90u, EnemyHabitat.Air, EnemyZone.Flyer, true)]
    [DataRow(TRVersion.Game.TR5, 75u, EnemyHabitat.Water, EnemyZone.Flyer, true)]
    [DataRow(TRVersion.Game.TombEngine, 129u, EnemyHabitat.Water, EnemyZone.Water, false)]
    public void WhatFliesOrSwimsTakesAnyHeight(TRVersion.Game version, uint slot, EnemyHabitat habitat, EnemyZone zone, bool searchesEveryBox)
    {
        var expected = new EnemyLimits { Habitat = habitat, Zone = zone, SearchesEveryBox = searchesEveryBox, StepUp = AnyHeight, Drop = AnyHeight };
        Assert.AreEqual(new EnemyMovement(expected), MovementsOf(version)[slot]);
    }

    [TestMethod]
    public void TheCrocodileOfTombEngineStepsOneClickOnLandAndAnyHeightInWater()
    {
        // Objects/TR4/Entity/tr4_crocodile.cpp:104-120.
        EnemyLimits onLand = LimitsOf(TRVersion.Game.TombEngine, 117);
        EnemyLimits inWater = onLand.InWater!;

        Assert.AreEqual((EnemyZone.Amphibious, Click, 2 * Click), (onLand.Zone, onLand.StepUp, onLand.Drop));
        Assert.AreEqual((EnemyZone.Amphibious, AnyHeight, AnyHeight), (inWater.Zone, inWater.StepUp, inWater.Drop));
    }

    [TestMethod]
    public void TheCrocodileOfTr4StepsAnyHeightInItsZone_UntilItWalks()
    {
        // game/lot.cpp:192-197 at the start and in water, one click from game/croc.cpp:185-186 and 306-308 on. CreatureAnimation (game/box.cpp:947) stops it at the border of its zone, in water too.
        var expected = new EnemyLimits { Habitat = EnemyHabitat.LandAndWater, Zone = EnemyZone.Crocodile, StepUp = AnyHeight, Drop = AnyHeight };
        Assert.AreEqual(new EnemyMovement(expected) { Varies = true }, MovementsOf(TRVersion.Game.TR4)[51]);
    }

    [TestMethod]

    // Tyrannosaur: LOT_SETUP_BEAST (objects/creatures/trex.c:191). Shark: objects/creatures/shark.c:165. TYRANNOSAUR: LotType::Blockable (Objects/TR3/tr3_objects.cpp:197).
    [DataRow(TRVersion.Game.TR1, 18u, true)]
    [DataRow(TRVersion.Game.TR2, 25u, true)]
    [DataRow(TRVersion.Game.TR2, 28u, false)]
    [DataRow(TRVersion.Game.TombEngine, 109u, true)]
    public void SomeEnemiesNeverEnterASectorWithTheBoxFlag(TRVersion.Game version, uint slot, bool avoids)
        => Assert.AreEqual(avoids, LimitsOf(version, slot).AvoidsBoxFlag);

    [TestMethod]

    // Moray eel (objects/creatures/eel.c), SENTRY_GUN (game/sentrygun.cpp), M16 guard (game/sniper.cpp), COBRA (Objects/TR3/Entity/tr3_cobra.cpp).
    [DataRow(TRVersion.Game.TR2, 26u)]
    [DataRow(TRVersion.Game.TR4, 162u)]
    [DataRow(TRVersion.Game.TR5, 83u)]
    [DataRow(TRVersion.Game.TombEngine, 110u)]
    public void AnEnemyThatStaysInItsPlaceDoesNotUseTheBoxes(TRVersion.Game version, uint slot)
        => Assert.IsNull(MovementsOf(version)[slot].Limits);

    [TestMethod]

    // RAPTOR: without OCB 1 its control routine takes its jumps and its zone away (Objects/TR3/Entity/Raptor.cpp:104-112). NATLA: Objects/TR1/Entity/tr1_natla.cpp:199-221.
    [DataRow(108u, EnemyZone.Basic, false)]
    [DataRow(223u, EnemyZone.Flyer, true)]
    public void AnEnemyThatMovesInSeveralWaysSaysSo(uint slot, EnemyZone zone, bool searchesEveryBox)
    {
        EnemyMovement movement = MovementsOf(TRVersion.Game.TombEngine)[slot];

        Assert.IsTrue(movement.Varies);
        Assert.AreEqual((zone, searchesEveryBox), (movement.Limits!.Zone, movement.Limits.SearchesEveryBox));
    }

    private static IReadOnlyDictionary<uint, EnemyMovement> MovementsOf(TRVersion.Game version)
        => EngineSpec.Of(version).Enemies.Movements;

    private static EnemyLimits LimitsOf(TRVersion.Game version, uint slot)
        => MovementsOf(version)[slot].Limits!;
}
