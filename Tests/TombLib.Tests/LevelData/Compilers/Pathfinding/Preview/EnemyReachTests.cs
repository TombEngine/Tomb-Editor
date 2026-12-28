using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>
/// Where an enemy gets to by the pathfinding data: against a copy of the search of the engines on every pathfinding level, for every kind of limits that the tables of the engines hold, and by hand
/// on the lanes and pits of the levels.
/// </summary>
[TestClass]
public class EnemyReachTests
{
    private const int Click = Level.FullClickHeight;

    public static IEnumerable<object[]> LevelsAndEngines
        => PathfindingLevels.Names.SelectMany(static _ => NativeVersions, static (name, version) => new object[] { name, version });

    private static IEnumerable<TRVersion.Game> NativeVersions
        => [TRVersion.Game.TR1, TRVersion.Game.TR2, TRVersion.Game.TR3, TRVersion.Game.TR4, TRVersion.Game.TR5, TRVersion.Game.TombEngine];

    [TestMethod]
    [DynamicData(nameof(LevelsAndEngines), DynamicDataSourceType.Property)]
    public void AnEnemyGetsToTheBoxesFromWhichTheSearchOfTheEngineFindsIt(string levelName, TRVersion.Game version)
    {
        Level level = PathfindingLevels.Build(levelName, version);
        PathfindingPreview preview = PathfindingPreview.Build(level);

        foreach (EnemyLimits limits in EngineSpec.Of(version).Enemies.Movements.Values.Select(static movement => movement.Limits).OfType<EnemyLimits>().Distinct())
        {
            foreach (bool flipped in new[] { false, true })
            {
                Dictionary<int, EnemyPlace> places = PlacesOf(level, preview, flipped);
                EnemyBoxAccess[,] expected = limits.InWater is null ? BySearch(preview, limits, flipped) : ByStepAndSearch(preview, limits, flipped);

                foreach ((int start, EnemyPlace place) in places)
                {
                    EnemyReachArea area = EnemyReach.FindAll(preview, limits, flipped, place);

                    foreach ((int goal, EnemyPlace goalPlace) in places)
                    {
                        string where = $"{limits}, flipped {flipped}, from box {start} to {goal}";
                        EnemyReachResult one = EnemyReach.Find(preview, limits, flipped, place, goalPlace);

                        Assert.AreEqual(expected[start, goal], area.Boxes[goal], where);
                        Assert.AreEqual(expected[start, goal], AccessOf(one.Outcome), where);
                        CheckPath(one, start, goal, where);
                    }
                }
            }
        }
    }

    [TestMethod]
    public void AnEnemyReachesTheEndOfALaneOnlyWhenItClimbsTheSteps()
    {
        (PathfindingPreview preview, Room room) = Preview("Steps", TRVersion.Game.TombEngine, "PositiveX");
        EnemyLimits wolf = LimitsOf(TRVersion.Game.TombEngine, 100);

        EnemyReachResult climb = EnemyReach.Find(preview, wolf, false, new EnemyPlace(room, 1, 1), new EnemyPlace(room, 4, 1));
        Assert.AreEqual(EnemyReachOutcome.Reachable, climb.Outcome);
        CollectionAssert.AreEqual(new[] { 0, Click, Click, Click }, Rises(climb));

        EnemyReachResult back = EnemyReach.Find(preview, wolf, false, new EnemyPlace(room, 4, 1), new EnemyPlace(room, 1, 1));
        CollectionAssert.AreEqual(new[] { 0, -Click, -Click, -Click }, Rises(back), "the way back steps down");

        EnemyReachResult tooHigh = EnemyReach.Find(preview, wolf, false, new EnemyPlace(room, 1, 3), new EnemyPlace(room, 4, 3));
        Assert.AreEqual(EnemyReachOutcome.OtherZone, tooHigh.Outcome);
        Assert.AreNotEqual(tooHigh.From.Zone, tooHigh.To.Zone);
        Assert.AreEqual(0, tooHigh.Path.Count);
    }

    [TestMethod]

    // MAFIA2 steps a sector, the APE two clicks and the driver of the snowmobile one, and all of them search the human zone.
    [DataRow(191u, 4)]
    [DataRow(102u, 2)]
    [DataRow(168u, 1)]
    public void EnemiesOfOneZoneClimbAsHighAsTheirOwnStep(uint slot, int clicks)
    {
        (PathfindingPreview preview, Room room) = Preview("Steps", TRVersion.Game.TombEngine, "PositiveX");

        for (int lane = 1; lane <= 4; lane++)
        {
            int z = 2 * lane - 1;
            EnemyReachResult result = EnemyReach.Find(preview, LimitsOf(TRVersion.Game.TombEngine, slot), false, new EnemyPlace(room, 1, z), new EnemyPlace(room, 4, z));

            Assert.AreEqual(result.From.Zone, result.To.Zone);
            Assert.AreEqual(lane <= clicks ? EnemyReachOutcome.Reachable : EnemyReachOutcome.NotConnected, result.Outcome, $"steps of {lane} clicks");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 47u, "FloorBridge", Click)]
    [DataRow(TRVersion.Game.TR4, 47u, "CeilingBridge", 0)]
    [DataRow(TRVersion.Game.TombEngine, 100u, "FloorBridge", Click)]
    [DataRow(TRVersion.Game.TombEngine, 100u, "CeilingBridge", 0)]
    public void AnEnemyCrossesAPitOnGhostBlocksThatCloseItsPortal(TRVersion.Game version, uint slot, string roomName, int rise)
    {
        (PathfindingPreview preview, Room room) = Preview("GhostBridges", version, roomName);
        EnemyLimits limits = LimitsOf(version, slot);

        EnemyReachResult across = EnemyReach.Find(preview, limits, false, new EnemyPlace(room, 1, 2), new EnemyPlace(room, 8, 2));

        Assert.AreEqual(EnemyReachOutcome.Reachable, across.Outcome);
        Assert.AreEqual((-rise, rise), (Rises(across).Min(), Rises(across).Max()));
        Assert.IsFalse(across.Path.Any(static step => step.Jump));

        // The lane beside the bridge is the pit, too deep to step out of.
        EnemyReachResult fromThePit = EnemyReach.Find(preview, limits, false, new EnemyPlace(room, 3, 4), new EnemyPlace(room, 8, 2));
        Assert.AreEqual(EnemyReachOutcome.OtherZone, fromThePit.Outcome);
    }

    [TestMethod]

    // MUMMY and SKELETON, a dog and a guard, WOLF and SKELETON, MAFIA2 and MAFIA.
    [DataRow(TRVersion.Game.TR4, 47u, 35u)]
    [DataRow(TRVersion.Game.TR5, 41u, 31u)]
    [DataRow(TRVersion.Game.TombEngine, 100u, 255u)]
    [DataRow(TRVersion.Game.TombEngine, 191u, 190u)]
    public void OnlyAnEnemyThatJumpsCrossesAPit(TRVersion.Game version, uint walker, uint jumper)
    {
        (PathfindingPreview preview, Room room) = Preview("Jumps", version, "AlongX");

        // The first lane has a pit one sector wide and four clicks deep at x 5, which only an enemy that steps a sector walks through.
        var from = new EnemyPlace(room, 2, 1);
        var to = new EnemyPlace(room, 9, 1);
        EnemyReachResult jump = EnemyReach.Find(preview, LimitsOf(version, jumper), false, from, to);
        EnemyReachResult walk = EnemyReach.Find(preview, LimitsOf(version, walker), false, from, to);

        Assert.AreEqual(EnemyReachOutcome.Reachable, jump.Outcome);
        Assert.AreEqual(1, jump.Path.Count(static step => step.Jump));
        Assert.IsFalse(walk.Path.Any(static step => step.Jump));
        Assert.AreEqual(walk.From.Zone, walk.To.Zone, "the zones join boxes over a jump whoever searches them");
        Assert.AreEqual(LimitsOf(version, walker).StepUp >= 4 * Click ? EnemyReachOutcome.Reachable : EnemyReachOutcome.NotConnected, walk.Outcome);
    }

    [TestMethod]
    public void AFlyerOfTombEngineReachesWaterFromADryRoom_ThoughItsZoneDoesNotJoinThem()
    {
        (PathfindingPreview preview, Room beach) = Preview("Water", TRVersion.Game.TombEngine, "Beach");
        Room pool = preview.Rooms.Single(static room => room?.Name == "Pool")!;
        var from = new EnemyPlace(beach, 2, 2);
        var to = new EnemyPlace(pool, 4, 2);

        // The pool is a sector deeper than the beach, too deep to wade.
        EnemyReachResult crow = EnemyReach.Find(preview, LimitsOf(TRVersion.Game.TombEngine, 105), false, from, to);

        Assert.AreNotEqual(crow.From.Zone, crow.To.Zone, "the flyer zone keeps water and dry boxes apart");
        Assert.AreEqual(EnemyReachOutcome.Reachable, crow.Outcome, "the engine skips the test of the zone for flyers");
        Assert.AreEqual(EnemyReachOutcome.OtherZone, EnemyReach.Find(preview, LimitsOf(TRVersion.Game.TombEngine, 100), false, from, to).Outcome);
    }

    [TestMethod]
    public void AFlyerNeedsAChainOfOverlapsAndTakesNoJumps()
    {
        (PathfindingPreview water, Room shore) = Preview("Water", TRVersion.Game.TR4, "Shore");
        Room beach = water.Rooms.Single(static room => room?.Name == "Beach")!;

        EnemyReachResult apart = EnemyReach.Find(water, LimitsOf(TRVersion.Game.TR4, 90), false, new EnemyPlace(shore, 2, 2), new EnemyPlace(beach, 2, 2));
        Assert.AreEqual(EnemyReachOutcome.NotConnected, apart.Outcome, "no portal joins the shore and the beach");

        // The first lane has a pit one sector wide and four clicks deep at x 5: a flyer goes down into it and up again.
        (PathfindingPreview jumps, Room lanes) = Preview("Jumps", TRVersion.Game.TombEngine, "AlongX");
        EnemyReachResult crow = EnemyReach.Find(jumps, LimitsOf(TRVersion.Game.TombEngine, 105), false, new EnemyPlace(lanes, 2, 1), new EnemyPlace(lanes, 9, 1));
        CollectionAssert.AreEqual(new[] { 0, -4 * Click, 4 * Click }, Rises(crow));
        Assert.IsFalse(crow.Path.Any(static step => step.Jump));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, 27u)]
    [DataRow(TRVersion.Game.TR4, 90u)]
    [DataRow(TRVersion.Game.TombEngine, 105u)]
    public void AnEnemyPassesAPortalThatIsSolidFromItsOwnSideOnly_AsTheEngineSearchesFromTheTarget(TRVersion.Game version, uint slot)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder one = builder.AddRoom("One", 6, 5);
        RoomBuilder two = builder.AddRoom("Two", 6, 5, new VectorInt3(4, 0, 0));
        one.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, two.Room).Opacity = PortalOpacity.SolidFaces;
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        var inOne = new EnemyPlace(one.Room, 1, 1);
        var inTwo = new EnemyPlace(two.Room, 4, 1);

        Assert.AreEqual(EnemyReachOutcome.Reachable, EnemyReach.Find(preview, LimitsOf(version, slot), false, inOne, inTwo).Outcome);
        Assert.AreEqual(EnemyReachOutcome.NotConnected, EnemyReach.Find(preview, LimitsOf(version, slot), false, inTwo, inOne).Outcome);
    }

    [TestMethod]

    // The level file has no mark for monkey swings before TR4, so the monkey of TR3 keeps to its step though its zone joins the boxes. BADDY_1 swings.
    [DataRow(TRVersion.Game.TR3, 71u, EnemyReachOutcome.NotConnected)]
    [DataRow(TRVersion.Game.TR4, 41u, EnemyReachOutcome.Reachable)]
    public void AMonkeySwingCarriesAnEnemyOverAnyStepFromTr4On(TRVersion.Game version, uint slot, EnemyReachOutcome expected)
    {
        (PathfindingPreview preview, Room gym) = Preview("MonkeySwings", version, "Gym");
        EnemyLimits limits = LimitsOf(version, slot) with { UsesMonkeySwings = true };

        // Bars hang over a pit of eight clicks.
        EnemyReachResult result = EnemyReach.Find(preview, limits, false, new EnemyPlace(gym, 5, 1), new EnemyPlace(gym, 1, 1));

        Assert.AreEqual(result.From.Zone, result.To.Zone);
        Assert.AreEqual(expected, result.Outcome);
        Assert.AreEqual(expected == EnemyReachOutcome.Reachable, result.Path.Any(static step => step.Monkey && step.Rise == 8 * Click));
    }

    [TestMethod]
    public void AnAmphibiousEnemyTakesOnlyItsOverlaps()
    {
        // A channel, a dry hall one click lower and a pool three clicks under the hall. The zone joins all of them.
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder channel = builder.AddRoom("Channel", 6, 5);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 5, new VectorInt3(4, 0, 0));
        RoomBuilder pool = builder.AddRoom("Pool", 5, 5, new VectorInt3(9, -4 * Click, 0), ceiling: 4 * Click);
        channel.Room.Properties.Type = pool.Room.Properties.Type = RoomType.Water;
        hall.Floor(new RectangleInt2(1, 1, 5, 3), -Click);
        channel.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, hall.Room);
        hall.Portal(new RectangleInt2(6, 1, 8, 3), PortalDirection.Floor, pool.Room);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyLimits crocodile = LimitsOf(TRVersion.Game.TombEngine, 117);
        var inChannel = new EnemyPlace(channel.Room, 2, 2);
        var inPool = new EnemyPlace(pool.Room, 2, 2);

        Assert.AreEqual(EnemyReachOutcome.Reachable, EnemyReach.Find(preview, crocodile, false, inChannel, new EnemyPlace(hall.Room, 2, 2)).Outcome);
        Assert.AreEqual(EnemyReachOutcome.NotConnected, EnemyReach.Find(preview, crocodile, false, inChannel, inPool).Outcome);
        Assert.AreEqual(EnemyReachOutcome.NotConnected, EnemyReach.Find(preview, crocodile, false, inPool, inChannel).Outcome);
    }

    [TestMethod]
    public void ACrocodileOfTr4GoesInAndOutOfADeepPoolOfItsZoneOnly()
    {
        // A pool four clicks deep between two banks. The zone that starts on the first bank goes into the pool and ends there, and the other bank has a zone of its own.
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder west = builder.AddRoom("West", 6, 5);
        RoomBuilder pool = builder.AddRoom("Pool", 6, 5, new VectorInt3(4, 0, 0));
        RoomBuilder east = builder.AddRoom("East", 6, 5, new VectorInt3(8, 0, 0));
        pool.Room.Properties.Type = RoomType.Water;
        pool.Floor(new RectangleInt2(1, 1, 4, 3), -4 * Click);
        west.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, pool.Room);
        pool.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, east.Room);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        var onWest = new EnemyPlace(west.Room, 2, 2);
        var inPool = new EnemyPlace(pool.Room, 2, 2);
        var onEast = new EnemyPlace(east.Room, 2, 2);

        Assert.AreEqual(EnemyReachOutcome.Reachable, OutcomeOf(onWest, inPool));
        Assert.AreEqual(EnemyReachOutcome.Reachable, OutcomeOf(inPool, onWest));
        Assert.AreEqual(EnemyReachOutcome.OtherZone, OutcomeOf(inPool, onEast));
        Assert.AreEqual(EnemyReachOutcome.OtherZone, OutcomeOf(onEast, inPool));

        EnemyReachOutcome OutcomeOf(EnemyPlace from, EnemyPlace to)
            => EnemyReach.Find(preview, LimitsOf(TRVersion.Game.TR4, 51), false, from, to).Outcome;
    }

    [TestMethod]

    // Shark, Killer whale, HAMMERHEAD, Submarine, SHARK.
    [DataRow(TRVersion.Game.TR2, 25u)]
    [DataRow(TRVersion.Game.TR3, 25u)]
    [DataRow(TRVersion.Game.TR4, 93u)]
    [DataRow(TRVersion.Game.TR5, 81u)]
    [DataRow(TRVersion.Game.TombEngine, 129u)]
    public void AFishStaysInItsPool(TRVersion.Game version, uint slot)
    {
        // A dry hall over two pools, which the search of the classic engines crosses at any height.
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 14, 5, new VectorInt3(0, 4 * Click, 0));
        RoomBuilder one = builder.AddRoom("One", 5, 5, ceiling: 4 * Click);
        RoomBuilder two = builder.AddRoom("Two", 5, 5, new VectorInt3(9, 0, 0), ceiling: 4 * Click);
        one.Room.Properties.Type = two.Room.Properties.Type = RoomType.Water;
        one.Floor(new RectangleInt2(1, 1, 1, 3), -Click);
        hall.Portal(new RectangleInt2(1, 1, 3, 3), PortalDirection.Floor, one.Room);
        hall.Portal(new RectangleInt2(10, 1, 12, 3), PortalDirection.Floor, two.Room);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyReachArea area = EnemyReach.FindAll(preview, LimitsOf(version, slot), false, new EnemyPlace(one.Room, 2, 2));

        Assert.AreEqual(EnemyBoxAccess.Free, AccessAt(one, 1), "the deeper part of its own pool");
        Assert.AreEqual(EnemyBoxAccess.None, AccessAt(hall, 6));
        Assert.AreEqual(EnemyBoxAccess.None, AccessAt(two, 2));

        EnemyBoxAccess AccessAt(RoomBuilder room, int x)
            => area.Boxes[preview.BoxAt(room.Room, x, 2)];
    }

    [TestMethod]
    public void AnEnemyWithTwoSetsOfLimitsGetsInStagesWhereOneSearchFindsNoWay()
    {
        // A hall, then a wet shelf one click lower, then deep water: from the shelf on the crocodile has the limits for water, but the search that starts in the hall has those for land all the way.
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5);
        RoomBuilder pool = builder.AddRoom("Pool", 8, 5, new VectorInt3(4, 0, 0));
        pool.Room.Properties.Type = RoomType.Water;
        pool.Floor(new RectangleInt2(1, 1, 2, 3), -Click).Floor(new RectangleInt2(3, 1, 6, 3), -6 * Click);
        hall.Portal(new RectangleInt2(5, 1, 5, 3), PortalDirection.WallPositiveX, pool.Room);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyLimits crocodile = LimitsOf(TRVersion.Game.TombEngine, 117);
        EnemyReachResult result = EnemyReach.Find(preview, crocodile, false, new EnemyPlace(hall.Room, 2, 2), new EnemyPlace(pool.Room, 5, 2));

        Assert.AreEqual(EnemyReachOutcome.Reachable, result.Outcome);
        Assert.AreEqual(-1, new EngineBoxSearch(preview, flipped: false).ExitBoxes(crocodile, result.To.Box, closed: false)[result.From.Box]);
    }

    [TestMethod]

    // Wolf and Tyrannosaur, MUMMY, WOLF and TYRANNOSAUR.
    [DataRow(TRVersion.Game.TR1, 7u, true)]
    [DataRow(TRVersion.Game.TR1, 18u, false)]
    [DataRow(TRVersion.Game.TR4, 47u, true)]
    [DataRow(TRVersion.Game.TombEngine, 100u, true)]
    [DataRow(TRVersion.Game.TombEngine, 109u, false)]
    public void AWayThroughASectorWithTheBoxFlagSaysSo(TRVersion.Game version, uint slot, bool passes)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder hall = builder.AddRoom("Hall", 9, 5);
        hall.Walls(new RectangleInt2(4, 1, 4, 1)).Walls(new RectangleInt2(4, 3, 4, 3)).Flags(new RectangleInt2(4, 2, 4, 2), SectorFlags.Box);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyLimits limits = LimitsOf(version, slot);
        var from = new EnemyPlace(hall.Room, 1, 2);
        var behind = new EnemyPlace(hall.Room, 7, 2);

        EnemyReachResult result = EnemyReach.Find(preview, limits, false, from, behind);
        EnemyReachArea area = EnemyReach.FindAll(preview, limits, false, from);

        Assert.AreEqual(passes ? EnemyReachOutcome.ReachableThroughBlockable : EnemyReachOutcome.NotConnected, result.Outcome);
        CollectionAssert.AreEqual(passes ? [false, true, false] : Array.Empty<bool>(), result.Path.Select(static step => step.Blockable).ToArray());
        Assert.AreEqual(EnemyBoxAccess.Free, area.Boxes[result.From.Box]);
        Assert.AreEqual(passes ? EnemyBoxAccess.ThroughBlockable : EnemyBoxAccess.None, area.Boxes[result.To.Box]);

        // With another gap the enemy goes around it.
        hall.Room.Sectors[4, 1].Type = SectorType.Floor;
        preview = PathfindingPreview.Build(builder.Level);
        result = EnemyReach.Find(preview, limits, false, from, behind);

        Assert.AreEqual(EnemyReachOutcome.Reachable, result.Outcome);
        Assert.IsFalse(result.Path.Any(static step => step.Blockable));
    }

    [TestMethod]
    public void AWayThroughOneBoxSectorComesBeforeAWayThroughTwo()
    {
        // Behind the first Box sector another one lies straight ahead, and a way with more boxes goes around it.
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 12, 6);
        hall.Walls(new RectangleInt2(4, 1, 4, 1)).Walls(new RectangleInt2(4, 3, 4, 4)).Flags(new RectangleInt2(4, 2, 4, 2), SectorFlags.Box);
        hall.Walls(new RectangleInt2(6, 1, 6, 1)).Walls(new RectangleInt2(6, 3, 7, 3)).Flags(new RectangleInt2(6, 2, 6, 2), SectorFlags.Box);
        hall.Floor(new RectangleInt2(5, 4, 6, 4), Click).Floor(new RectangleInt2(7, 4, 7, 4), 2 * Click).Floor(new RectangleInt2(8, 4, 8, 4), Click);
        PathfindingPreview preview = PathfindingPreview.Build(builder.Build());
        EnemyReachResult result = EnemyReach.Find(preview, LimitsOf(TRVersion.Game.TR4, 47), false, new EnemyPlace(hall.Room, 1, 2), new EnemyPlace(hall.Room, 9, 2));

        Assert.AreEqual(EnemyReachOutcome.ReachableThroughBlockable, result.Outcome);
        Assert.AreEqual(1, result.Path.Count(static step => step.Blockable));
    }

    [TestMethod]
    public void AtTheBoxLimitNobodyCanTell()
    {
        // Rooms whose sectors have two heights in turns, so each sector is a box: 2304 in all.
        var builder = new LevelBuilder(TRVersion.Game.TR4);

        for (int i = 0; i < 9; i++)
        {
            RoomBuilder room = builder.AddRoom("Room " + i, 18, 18, new VectorInt3(i % 3 * 20, 0, i / 3 * 20));

            for (int x = 1; x <= 16; x++)
            {
                for (int z = 1; z <= 16; z++)
                    room.Floor(new RectangleInt2(x, z, x, z), (x + z) % 2 * Click);
            }
        }

        Level level = builder.Build();
        PathfindingPreview preview = PathfindingPreview.Build(level);
        EnemyLimits mummy = LimitsOf(TRVersion.Game.TR4, 47);
        var from = new EnemyPlace(level.Rooms[0]!, 1, 1);

        Assert.IsTrue(preview.BoxLimitReached);
        Assert.AreEqual(EnemyReachOutcome.BoxLimitReached, EnemyReach.Find(preview, mummy, false, from, new EnemyPlace(level.Rooms[0]!, 1, 2)).Outcome);
        Assert.AreEqual(EnemyReachOutcome.BoxLimitReached, EnemyReach.Find(preview, mummy, true, from, new EnemyPlace(level.Rooms[0]!, 1, 2)).Outcome);
        Assert.IsTrue(EnemyReach.FindAll(preview, mummy, false, from).Boxes.All(static access => access == EnemyBoxAccess.None));
    }

    [TestMethod]
    public void AZoneThatNoEnemySearchesIsRefused()
    {
        (PathfindingPreview tr2, Room room) = Preview("Steps", TRVersion.Game.TR2, "PositiveX");
        (PathfindingPreview tr1, Room tr1Room) = Preview("Steps", TRVersion.Game.TR1, "PositiveX");
        EnemyLimits wolf = LimitsOf(TRVersion.Game.TR1, 7);

        Assert.ThrowsException<ArgumentException>(() => EnemyReach.Locate(tr2, wolf with { Zone = EnemyZone.Crocodile }, false, new EnemyPlace(room, 1, 1)));
        Assert.ThrowsException<ArgumentException>(() => EnemyReach.Locate(tr2, wolf with { InWater = wolf with { Zone = EnemyZone.Water } }, false, new EnemyPlace(room, 1, 1)));
        Assert.ThrowsException<ArgumentException>(() => EnemyReach.FindAll(tr1, wolf with { Zone = EnemyZone.Human }, false, new EnemyPlace(tr1Room, 1, 1)));
    }

    [TestMethod]
    public void APlaceInNoBoxIsNamedAsTheReason()
    {
        (PathfindingPreview preview, Room room) = Preview("Steps", TRVersion.Game.TR4, "PositiveX");
        EnemyLimits mummy = LimitsOf(TRVersion.Game.TR4, 47);
        var inWall = new EnemyPlace(room, 1, 2);

        EnemyReachResult fromWall = EnemyReach.Find(preview, mummy, false, inWall, new EnemyPlace(room, 1, 1));
        Assert.AreEqual(EnemyReachOutcome.StartInNoBox, fromWall.Outcome);
        Assert.AreEqual(PathfindingData.NoBox, fromWall.From.Box);
        Assert.IsNull(fromWall.From.Zone);
        Assert.IsTrue(EnemyReach.FindAll(preview, mummy, false, inWall).Boxes.All(static access => access == EnemyBoxAccess.None));

        EnemyReachResult toWall = EnemyReach.Find(preview, mummy, false, new EnemyPlace(room, 1, 1), new EnemyPlace(room, 0, 1));
        Assert.AreEqual(EnemyReachOutcome.GoalInNoBox, toWall.Outcome);
    }

    [TestMethod]
    public void WithTheFlipMapsOnABaseRoomIsReadAsItsFlipRoom()
    {
        (PathfindingPreview preview, Room hall) = Preview("FlipRooms", TRVersion.Game.TombEngine, "Hall");
        EnemyLimits wolf = LimitsOf(TRVersion.Game.TombEngine, 100);

        EnemyReachEnd normal = EnemyReach.Locate(preview, wolf, false, new EnemyPlace(hall, 2, 2));
        EnemyReachEnd flipped = EnemyReach.Locate(preview, wolf, true, new EnemyPlace(hall, 2, 2));

        Assert.AreSame(hall, normal.Room);
        Assert.AreSame(hall.AlternateRoom, flipped.Room);
        Assert.AreNotEqual(normal.Box, flipped.Box);
        Assert.IsTrue(preview.Exists(flipped.Box, flipped: true));
        Assert.IsFalse(preview.Exists(flipped.Box, flipped: false));
    }

    // Whether an enemy with the same limits everywhere gets from each box to each other one, from one search of the engine for each target.
    private static EnemyBoxAccess[,] BySearch(PathfindingPreview preview, EnemyLimits limits, bool flipped)
    {
        var search = new EngineBoxSearch(preview, flipped);
        int count = preview.Data.Boxes.Count;
        var result = new EnemyBoxAccess[count, count];

        for (int goal = 0; goal < count; goal++)
        {
            int[] open = search.ExitBoxes(limits, goal, closed: false);
            int[] closed = search.ExitBoxes(limits, goal, closed: true);

            for (int start = 0; start < count; start++)
                result[start, goal] = Access(preview, limits, start, goal, open[start] >= 0, closed[start] >= 0);
        }

        return result;
    }

    // The same for an enemy with limits of its own in water, which goes in stages: it searches anew in every box with the limits of that box, so each step is a search of its own. This judges whether
    // it can be there at some time, as EnemyReach says it, and not whether one search of the engine finds the whole way.
    private static EnemyBoxAccess[,] ByStepAndSearch(PathfindingPreview preview, EnemyLimits limits, bool flipped)
    {
        var search = new EngineBoxSearch(preview, flipped);
        int count = preview.Data.Boxes.Count;
        bool[,] open = Closure(closed: false);
        bool[,] closed = Closure(closed: true);
        var result = new EnemyBoxAccess[count, count];

        for (int start = 0; start < count; start++)
        {
            for (int goal = 0; goal < count; goal++)
                result[start, goal] = Access(preview, limits, start, goal, open[start, goal], closed[start, goal]);
        }

        return result;

        bool[,] Closure(bool closed)
        {
            var reaches = new bool[count, count];

            for (int goal = 0; goal < count; goal++)
            {
                // A blocked box in the middle of the way is a target of the search too, and there the search does not test it.
                if (closed && preview.Data.Boxes[goal].Blockable)
                    continue;

                int[] onLand = search.ExitBoxes(limits, goal, closed);
                int[] inWater = search.ExitBoxes(limits.InWater!, goal, closed);

                for (int start = 0; start < count; start++)
                    reaches[start, goal] = (preview.IsInWater(start, flipped) ? inWater : onLand)[start] == goal;
            }

            for (int middle = 0; middle < count; middle++)
            {
                for (int start = 0; start < count; start++)
                {
                    for (int goal = 0; reaches[start, middle] && goal < count; goal++)
                        reaches[start, goal] |= reaches[middle, goal];
                }
            }

            return reaches;
        }
    }

    // The search of the engine does not test whether the target itself is blocked, but no enemy steps into a blocked box (BadFloor in tomb4, game/box.cpp:872).
    private static EnemyBoxAccess Access(PathfindingPreview preview, EnemyLimits limits, int start, int goal, bool isOpenWay, bool isClosedWay)
    {
        bool isGoalBlockable = preview.Data.Boxes[goal].Blockable;

        if (start == goal)
            return EnemyBoxAccess.Free;

        if (!isOpenWay || isGoalBlockable && limits.AvoidsBoxFlag)
            return EnemyBoxAccess.None;

        return isClosedWay && !isGoalBlockable ? EnemyBoxAccess.Free : EnemyBoxAccess.ThroughBlockable;
    }

    private static EnemyBoxAccess AccessOf(EnemyReachOutcome outcome) => outcome switch
    {
        EnemyReachOutcome.Reachable => EnemyBoxAccess.Free,
        EnemyReachOutcome.ReachableThroughBlockable => EnemyBoxAccess.ThroughBlockable,
        _ => EnemyBoxAccess.None
    };

    private static void CheckPath(EnemyReachResult result, int start, int goal, string where)
    {
        if (AccessOf(result.Outcome) == EnemyBoxAccess.None)
        {
            Assert.AreEqual(0, result.Path.Count, where);
            return;
        }

        Assert.AreEqual((start, goal), (result.Path[0].Box, result.Path[^1].Box), where);
        Assert.AreEqual(result.Path.Count, result.Path.Select(static step => step.Box).Distinct().Count(), where);
        Assert.AreEqual(result.Path[^1].Floor - result.Path[0].Floor, result.Path.Sum(static step => step.Rise), where);

        // Its own box does not count when the enemy starts and ends there.
        bool passesBlockable = start != goal && result.Path.Any(static step => step.Blockable);
        Assert.AreEqual(result.Outcome == EnemyReachOutcome.ReachableThroughBlockable, passesBlockable, where);
    }

    // A sector of each box that exists in the flip state.
    private static Dictionary<int, EnemyPlace> PlacesOf(Level level, PathfindingPreview preview, bool flipped)
    {
        var places = new Dictionary<int, EnemyPlace>();

        foreach (Room room in level.ExistingRooms.Where(room => PathfindingPreview.RoomIn(room, flipped) == room))
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    int box = preview.BoxAt(room, x, z);

                    if (box != PathfindingData.NoBox && preview.Exists(box, flipped))
                        places.TryAdd(box, new EnemyPlace(room, x, z));
                }
            }
        }

        return places;
    }

    private static (PathfindingPreview Preview, Room Room) Preview(string levelName, TRVersion.Game version, string roomName)
    {
        Level level = PathfindingLevels.Build(levelName, version);
        return (PathfindingPreview.Build(level), level.ExistingRooms.Single(room => room.Name == roomName));
    }

    private static EnemyLimits LimitsOf(TRVersion.Game version, uint slot)
        => EngineSpec.Of(version).Enemies.Movements[slot].Limits!;

    private static int[] Rises(EnemyReachResult result)
        => [.. result.Path.Select(static step => step.Rise)];
}
