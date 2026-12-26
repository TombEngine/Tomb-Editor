using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding.Preview;

/// <summary>Whether an enemy reaches a place by the pathfinding data, on the lanes and pits of the pathfinding levels.</summary>
[TestClass]
public class EnemyReachTests
{
    [TestMethod]
    public void AnEnemyReachesTheEndOfALaneOnlyWhenItsZoneClimbsTheSteps()
    {
        Level level = PathfindingLevels.Build("Steps", TRVersion.Game.TombEngine);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room room = level.ExistingRooms.Single(static room => room.Name == "PositiveX");

        EnemyReachResult basic = EnemyReach.Find(preview, EnemyZone.Basic, false, new EnemyPlace(room, 1, 1), new EnemyPlace(room, 4, 1));
        Assert.AreEqual(EnemyReachOutcome.Reachable, basic.Outcome);
        Assert.AreEqual(4, basic.Path.Count);
        Assert.AreEqual(256, basic.MaxRise);
        Assert.AreEqual(0, basic.MaxDrop);
        Assert.IsTrue(basic.PathKeepsToZoneRule);

        EnemyReachResult back = EnemyReach.Find(preview, EnemyZone.Basic, false, new EnemyPlace(room, 4, 1), new EnemyPlace(room, 1, 1));
        Assert.AreEqual(256, back.MaxDrop, "the way back steps down");

        EnemyReachResult tooHigh = EnemyReach.Find(preview, EnemyZone.Basic, false, new EnemyPlace(room, 1, 3), new EnemyPlace(room, 4, 3));
        Assert.AreEqual(EnemyReachOutcome.OtherZone, tooHigh.Outcome);
        Assert.AreNotEqual(tooHigh.From.Zone, tooHigh.To.Zone);
        Assert.AreEqual(0, tooHigh.Path.Count);

        EnemyReachResult human = EnemyReach.Find(preview, EnemyZone.Human, false, new EnemyPlace(room, 1, 7), new EnemyPlace(room, 4, 7));
        Assert.AreEqual(EnemyReachOutcome.Reachable, human.Outcome);
        Assert.AreEqual(1024, human.MaxRise);
        CollectionAssert.AreEqual(new[] { 0, 1024, 1024, 1024 }, human.Path.Select(static step => step.Rise).ToArray());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "FloorBridge", 256)]
    [DataRow(TRVersion.Game.TR4, "CeilingBridge", 0)]
    [DataRow(TRVersion.Game.TombEngine, "FloorBridge", 256)]
    [DataRow(TRVersion.Game.TombEngine, "CeilingBridge", 0)]
    public void AnEnemyCrossesAPitOnGhostBlocksThatCloseItsPortal(TRVersion.Game version, string roomName, int rise)
    {
        Level level = PathfindingLevels.Build("GhostBridges", version);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room room = level.ExistingRooms.Single(room => room.Name == roomName);

        EnemyReachResult across = EnemyReach.Find(preview, EnemyZone.Basic, false, new EnemyPlace(room, 1, 2), new EnemyPlace(room, 8, 2));

        Assert.AreEqual(EnemyReachOutcome.Reachable, across.Outcome);
        Assert.AreEqual(rise, across.MaxRise);
        Assert.AreEqual(rise, across.MaxDrop);
        Assert.AreEqual(0, across.Jumps);

        // The lane beside the bridge is the pit, too deep to step out of.
        EnemyReachResult fromThePit = EnemyReach.Find(preview, EnemyZone.Basic, false, new EnemyPlace(room, 3, 4), new EnemyPlace(room, 8, 2));
        Assert.AreEqual(EnemyReachOutcome.OtherZone, fromThePit.Outcome);
    }

    [TestMethod]
    public void APathOverAPitCountsItsJump()
    {
        Level level = PathfindingLevels.Build("Jumps", TRVersion.Game.TombEngine);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room room = level.ExistingRooms.Single(static room => room.Name == "AlongX");

        // The first lane has a pit one sector wide and four clicks deep at x 5.
        EnemyReachResult skeleton = EnemyReach.Find(preview, EnemyZone.Skeleton, false, new EnemyPlace(room, 2, 1), new EnemyPlace(room, 9, 1));

        Assert.AreEqual(EnemyReachOutcome.Reachable, skeleton.Outcome);
        Assert.AreEqual(1, skeleton.Jumps);
        Assert.AreEqual(0, skeleton.MaxRise);
    }

    [TestMethod]
    public void AFlyerOfTombEngineReachesWaterFromADryRoom_ThoughItsZoneDoesNotJoinThem()
    {
        Level level = PathfindingLevels.Build("Water", TRVersion.Game.TombEngine);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room beach = level.ExistingRooms.Single(static room => room.Name == "Beach");
        Room pool = level.ExistingRooms.Single(static room => room.Name == "Pool");

        // The pool is a sector deeper than the beach, too deep to wade.
        EnemyReachResult flyer = EnemyReach.Find(preview, EnemyZone.Flyer, false, new EnemyPlace(beach, 2, 2), new EnemyPlace(pool, 4, 2));

        Assert.AreEqual(EnemySearch.EveryBox, flyer.Search);
        Assert.AreNotEqual(flyer.From.Zone, flyer.To.Zone, "the flyer zone keeps water and dry boxes apart");
        Assert.AreEqual(EnemyReachOutcome.Reachable, flyer.Outcome, "the engine gives flyers every box and skips the zone test");
        Assert.IsTrue(flyer.Path.Count >= 2);
        Assert.IsNull(flyer.PathKeepsToZoneRule);

        EnemyReachResult basic = EnemyReach.Find(preview, EnemyZone.Basic, false, new EnemyPlace(beach, 2, 2), new EnemyPlace(pool, 4, 2));
        Assert.AreEqual(EnemySearch.Zone, basic.Search);
        Assert.AreEqual(EnemyReachOutcome.OtherZone, basic.Outcome);
    }

    [TestMethod]
    public void AFlyerThatSearchesEveryBoxNeedsAChainOfOverlapsAndTakesNoJumps()
    {
        Level water = PathfindingLevels.Build("Water", TRVersion.Game.TR4);
        PathfindingPreview waterPreview = PathfindingPreview.Build(water);
        Room shore = water.ExistingRooms.Single(static room => room.Name == "Shore");
        Room beach = water.ExistingRooms.Single(static room => room.Name == "Beach");

        EnemyReachResult apart = EnemyReach.Find(waterPreview, EnemyZone.Flyer, false, new EnemyPlace(shore, 2, 2), new EnemyPlace(beach, 2, 2));
        Assert.AreEqual(EnemyReachOutcome.NotConnected, apart.Outcome, "no portal joins the shore and the beach");
        Assert.AreEqual(0, apart.Path.Count);

        Level jumps = PathfindingLevels.Build("Jumps", TRVersion.Game.TombEngine);
        PathfindingPreview jumpsPreview = PathfindingPreview.Build(jumps);
        Room lanes = jumps.ExistingRooms.Single(static room => room.Name == "AlongX");

        // The first lane has a pit one sector wide and four clicks deep at x 5: a flyer goes down into it and up again.
        EnemyReachResult flyer = EnemyReach.Find(jumpsPreview, EnemyZone.Flyer, false, new EnemyPlace(lanes, 2, 1), new EnemyPlace(lanes, 9, 1));
        Assert.AreEqual(EnemyReachOutcome.Reachable, flyer.Outcome);
        Assert.AreEqual(0, flyer.Jumps);
        Assert.AreEqual(1024, flyer.MaxDrop);
        Assert.AreEqual(1024, flyer.MaxRise);
    }

    [TestMethod]
    public void AZoneThatNoEnemySearchesGivesNoAnswer()
    {
        Level tr2 = PathfindingLevels.Build("Steps", TRVersion.Game.TR2);
        PathfindingPreview tr2Preview = PathfindingPreview.Build(tr2);
        Room room = tr2.ExistingRooms.Single(static room => room.Name == "PositiveX");
        var from = new EnemyPlace(room, 1, 1);
        var to = new EnemyPlace(room, 4, 1);

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => EnemyReach.Find(tr2Preview, EnemyZone.Crocodile, false, from, to));
        Assert.AreEqual(EnemySearch.Zone, EnemyReach.Find(tr2Preview, EnemyZone.Flyer, false, from, to).Search, "TR2 flyers search their zone");

        Level tr1 = PathfindingLevels.Build("Steps", TRVersion.Game.TR1);
        Room tr1Room = tr1.ExistingRooms.Single(static room => room.Name == "PositiveX");
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => EnemyReach.Find(PathfindingPreview.Build(tr1), EnemyZone.Human, false, new EnemyPlace(tr1Room, 1, 1), new EnemyPlace(tr1Room, 4, 1)));
    }

    [TestMethod]
    public void APlaceInNoBoxIsNamedAsTheReason()
    {
        Level level = PathfindingLevels.Build("Steps", TRVersion.Game.TR4);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room room = level.ExistingRooms.Single(static room => room.Name == "PositiveX");

        EnemyReachResult fromWall = EnemyReach.Find(preview, EnemyZone.Human, false, new EnemyPlace(room, 1, 2), new EnemyPlace(room, 1, 1));
        Assert.AreEqual(EnemyReachOutcome.StartInNoBox, fromWall.Outcome);
        Assert.AreEqual(PathfindingData.NoBox, fromWall.From.Box);
        Assert.IsNull(fromWall.From.Zone);

        EnemyReachResult toWall = EnemyReach.Find(preview, EnemyZone.Human, false, new EnemyPlace(room, 1, 1), new EnemyPlace(room, 0, 1));
        Assert.AreEqual(EnemyReachOutcome.GoalInNoBox, toWall.Outcome);
    }

    [TestMethod]
    public void LaraIsFoundInTheSectorSheStandsIn()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        builder.AddRoom("Empty", 4, 4);
        RoomBuilder hall = builder.AddRoom("Hall", 6, 5, new VectorInt3(10, 0, 0));
        hall.Add(new MoveableInstance { WadObjectId = WadMoveableId.Lara, Position = new Vector3(3.5f * Level.SectorSizeUnit, 0.0f, 2.5f * Level.SectorSizeUnit) });
        Level level = builder.Build();

        Assert.AreEqual(new EnemyPlace(hall.Room, 3, 2), EnemyReach.LaraOf(level));
        Assert.IsNull(EnemyReach.LaraOf(PathfindingLevels.Build("Flat", TRVersion.Game.TR4)));
    }

    [TestMethod]
    public void WithTheFlipMapsOnABaseRoomIsReadAsItsFlipRoom()
    {
        Level level = PathfindingLevels.Build("FlipRooms", TRVersion.Game.TombEngine);
        PathfindingPreview preview = PathfindingPreview.Build(level);
        Room hall = level.ExistingRooms.Single(static room => room.Name == "Hall");

        EnemyReachEnd normal = EnemyReach.Locate(preview, EnemyZone.Basic, false, new EnemyPlace(hall, 2, 2));
        EnemyReachEnd flipped = EnemyReach.Locate(preview, EnemyZone.Basic, true, new EnemyPlace(hall, 2, 2));

        Assert.AreSame(hall, normal.Room);
        Assert.AreSame(hall.AlternateRoom, flipped.Room);
        Assert.AreNotEqual(normal.Box, flipped.Box);
        Assert.IsTrue(preview.Exists(flipped.Box, flipped: true));
        Assert.IsFalse(preview.Exists(flipped.Box, flipped: false));
    }
}
