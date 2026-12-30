using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Analysis.Playability;

public partial class PlayabilityAnalysisTests
{
    [TestMethod]
    [DataRow("swing", TriggerType.Monkey)]
    [DataRow("swing", TriggerType.Trigger)]
    [DataRow("ROPE", TriggerType.Trigger)]
    [DataRow("POLEROPE", TriggerType.Trigger)]
    [DataRow("TIGHT_ROPE", TriggerType.TightRope)]
    public void AFlipMapThatTurnsWhileLaraHangsLetsHerGoOnTheSameWay(string way, TriggerType type)
    {
        (Level level, RoomBuilder hall, RoomBuilder flipped) = HangingHall(way, type);

        PlayabilityReport report = PlayabilityAnalysis.Run(level);

        Assert.AreEqual(1, report.Items.Single().ReachedAt, "The item behind the wall that the flip map takes away.");
        Assert.IsFalse(report.Reached.ContainsKey(new RoomCell(hall.Room, 6, 2)), "The floor of the pit.");
        Assert.IsFalse(report.Reached.ContainsKey(new RoomCell(flipped.Room, 6, 2)), "The floor of the pit in the flip room.");
    }

    [TestMethod]
    [DataRow(-512, true)]
    [DataRow(-8192, false)]
    public void AFlipMapThatTakesTheSwingAwayLetsLaraFall(int floor, bool lands)
    {
        (Level level, _, RoomBuilder flipped) = HangingHall("swing", TriggerType.Monkey);
        flipped.Floor(new RectangleInt2(4, 1, 9, 3), floor);

        foreach (Sector sector in flipped.Room.Sectors)
            sector.Flags = SectorFlags.None;

        Assert.AreEqual(lands, PlayabilityAnalysis.Run(level).Reached.ContainsKey(new RoomCell(flipped.Room, 6, 2)));
    }

    [TestMethod]
    [DataRow("swing", TriggerType.Monkey, false)]
    [DataRow("ROPE", TriggerType.Trigger, false)]
    [DataRow("POLEROPE", TriggerType.Trigger, false)]
    [DataRow("TIGHT_ROPE", TriggerType.TightRope, false)]
    [DataRow("swing", TriggerType.Monkey, true)]
    [DataRow("ROPE", TriggerType.Trigger, true)]
    [DataRow("POLEROPE", TriggerType.Trigger, true)]
    [DataRow("TIGHT_ROPE", TriggerType.TightRope, true)]
    public void ARoomBelowThatTheFlipMapFillsWithWallsDoesNotTakeTheWayOverItAway(string way, TriggerType type, bool thereAndBack)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 18, 5, ceiling: way == "swing" ? 1536 : 2560);
        RoomBuilder pit = builder.AddRoom("Pit", 11, 5, new VectorInt3(3, -8192, 0), ceiling: 8192);
        hall.Portal(new RectangleInt2(4, 1, 12, 3), PortalDirection.Floor, pit.Room);

        // Lara climbs down a pole, so the floor is deadly to keep her on it.
        pit.Flags(new RectangleInt2(1, 1, 9, 3), SectorFlags.DeathFire);
        var level = Doorway.Around(builder, hall);
        level.Level.Settings.MovementProfile = MovementProfile.Default with { PoleGap = 4.0f };
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 15, 2);

        switch (way)
        {
            case "swing":
                hall.Flags(new RectangleInt2(3, 2, 13, 2), SectorFlags.Monkey);
                pit.Flags(new RectangleInt2(1, 2, 9, 2), SectorFlags.Monkey | SectorFlags.DeathFire);
                break;

            case "TIGHT_ROPE":
                level.Place(way, hall, 3, 2, 270.0f);
                level.Place(way, hall, 13, 2, 90.0f);
                break;

            default:
                level.Item(way, hall, 6, 2);
                level.Item(way, hall, 9, 2);
                break;
        }

        builder.Build();
        RoomBuilder hallFlipped = builder.AddFlipRoom(hall.Room, 3);
        builder.AddFlipRoom(pit.Room, 3).Walls(new RectangleInt2(1, 1, 9, 3));
        hall.Walls(new RectangleInt2(8, 1, 8, 3));
        pit.Walls(new RectangleInt2(5, 1, 5, 3));
        FlipTrigger(level, 3, 2, type, TriggerTargetType.FlipMap, 3, AllBits, pit);

        // The way back: another wall stands in the flip room, and a trigger before it turns the flip map off, where she hangs over the pit again.
        if (thereAndBack)
        {
            hallFlipped.Walls(new RectangleInt2(11, 1, 11, 3));
            FlipTrigger(level, 9, 2, type, TriggerTargetType.FlipOff, 3, AllBits, hallFlipped);
        }

        PlayabilityReport report = PlayabilityAnalysis.Run(builder.Build());

        Assert.IsNotNull(report.Items.Single().ReachedAt);
        Assert.IsFalse(report.Reached.Keys.Any(place => place.Room == pit.Room), "The floor of the pit.");
    }

    [TestMethod]
    [DataRow(-1536, null)]
    [DataRow(-2560, "Playability.LeftOut")]
    [DataRow(-3072, "Playability.LeftOut")]
    [DataRow(-8192, "Playability.ItemNotReached")]
    public void AFallThatHurtsWhenTheFlipMapTakesTheSwingAwayMayBeTheWay(int floor, string? id)
    {
        (Level level, RoomBuilder hall, RoomBuilder flipped) = HangingHall("swing", TriggerType.Monkey);
        hall.Floor(new RectangleInt2(11, 1, 14, 3), -8192);
        flipped.Floor(new RectangleInt2(4, 1, 14, 3), floor);

        foreach (Sector sector in flipped.Room.Sectors)
            sector.Flags = SectorFlags.None;

        Assert.AreEqual(id, new PlayabilityCheck().Run(level).SingleOrDefault()?.Id);
    }

    [TestMethod]
    [DataRow(-1536, null)]
    [DataRow(-3072, "Playability.LeftOut")]
    [DataRow(-8192, "Playability.ItemNotReached")]
    public void AFlipMapThatTakesTheFloorAwayLetsLaraFall(int floor, string? id)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 12, 5);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 9, 2);
        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 3);
        hall.Walls(new RectangleInt2(6, 1, 6, 3));
        flipped.Floor(new RectangleInt2(1, 1, 10, 3), floor);
        FlipTrigger(level, 4, 2, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, AllBits);

        Assert.AreEqual(id, new PlayabilityCheck().Run(builder.Build()).SingleOrDefault()?.Id);
    }

    [TestMethod]
    [DataRow(TriggerType.Heavy, 0, true, null)]
    [DataRow(TriggerType.Heavy, -512, true, null)]
    [DataRow(TriggerType.HeavySwitch, 0, true, null)]
    [DataRow(TriggerType.HeavyAntitrigger, 0, true, null)]
    [DataRow(TriggerType.Heavy, -3072, false, null)]
    [DataRow(TriggerType.Heavy, -8192, false, null)]
    [DataRow(TriggerType.Trigger, 0, true, "Playability.LeftOut", DisplayName = "She sets off the trigger in a jump")]
    [DataRow(TriggerType.Pad, 0, true, "Playability.ItemNotReached")]
    public void AHeavyTriggerBreaksTheFloorUnderAnObjectWhileLaraStandsElsewhere(TriggerType type, int floor, bool burns, string? id)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 12, 5);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 9, 2);
        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 3);
        hall.Walls(new RectangleInt2(7, 1, 7, 3));
        flipped.Floor(new RectangleInt2(5, 3, 5, 3), floor);

        if (burns)
            flipped.Flags(new RectangleInt2(5, 3, 5, 3), SectorFlags.DeathFire);

        FlipTrigger(level, 5, 3, type, TriggerTargetType.FlipMap, 3, AllBits);

        Assert.AreEqual(id, new PlayabilityCheck().Run(builder.Build()).SingleOrDefault()?.Id);
    }

    [TestMethod]
    [DataRow(TriggerType.Heavy, true)]
    [DataRow(TriggerType.Trigger, false)]
    public void AHeavyTriggerTakesTheStartOfASwingAwayWhileLaraHangsFartherAlongIt(TriggerType type, bool goesOn)
    {
        (Level level, _, RoomBuilder flipped) = HangingHall("swing", type);

        // From the ledge she does not get to what is left of it, and under the trigger it is gone.
        for (int x = 3; x <= 7; x++)
            flipped.Room.Sectors[x, 2].Flags = SectorFlags.None;

        Assert.AreEqual(goesOn, PlayabilityAnalysis.Run(level).Items.Single().ReachedAt is not null);
    }

    [TestMethod]
    public void ATriggerOnATightRopeOpensADoorFarAlongIt()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 20, 5);
        RoomBuilder end = builder.AddRoom("End", 8, 5, new VectorInt3(18, 0, 0));
        hall.Portal(new RectangleInt2(19, 2, 19, 2), PortalDirection.WallPositiveX, end.Room);
        hall.Floor(new RectangleInt2(4, 1, 18, 3), -8192);
        end.Floor(new RectangleInt2(1, 1, 2, 3), -8192);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", end, 5, 2);
        level.Place("TIGHT_ROPE", hall, 3, 2, 270.0f);
        level.Place("TIGHT_ROPE", end, 3, 2, 90.0f);
        MoveableInstance door = level.Place("DOOR_TYPE1", hall, 18, 2, 270.0f);
        Assert.IsNull(PlayabilityAnalysis.Run(builder.Build()).Items.Single().ReachedAt, "The door is shut.");

        level.TriggerFor(door, hall, 8, 2, TriggerType.TightRope).CodeBits = AllBits;

        Assert.IsNotNull(PlayabilityAnalysis.Run(builder.Build()).Items.Single().ReachedAt);
    }

    // A hall with a pit too long for a jump, a way over it that Lara hangs on or walks along, a trigger for a flip map in the middle of it, and a wall in front of an item that is gone in the flip room.
    private static (Level Level, RoomBuilder Hall, RoomBuilder Flipped) HangingHall(string way, TriggerType type)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 16, 5, ceiling: way == "swing" ? 1536 : 2560);
        hall.Floor(new RectangleInt2(4, 1, 9, 3), -8192);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 13, 2);

        // The wall is in the way on the swing, and behind the end of the ropes.
        int wall = way == "swing" ? 10 : 12;

        switch (way)
        {
            case "swing":
                hall.Flags(new RectangleInt2(3, 2, 10, 2), SectorFlags.Monkey);
                break;

            case "ROPE" or "POLEROPE":
                level.Item(way, hall, 6, 2);
                hall.Flags(new RectangleInt2(4, 1, 9, 3), SectorFlags.DeathFire);
                level.Level.Settings.MovementProfile = MovementProfile.Default with { PoleGap = 4.0f };
                break;

            case "TIGHT_ROPE":
                level.Place(way, hall, 3, 2, 270.0f);
                level.Place(way, hall, 10, 2, 90.0f);
                break;
        }

        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 3);
        hall.Walls(new RectangleInt2(wall, 1, wall, 3));
        FlipTrigger(level, 6, 2, type, TriggerTargetType.FlipMap, 3, AllBits);

        return (builder.Build(), hall, flipped);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AKeyThatIsNotInTheLevelIsAWarningThatNamesTheOtherWaysToGetIt(TRVersion.Game game)
    {
        uint hole = Enumerable.Range(0, 1000).Select(static id => (uint)id).First(id => QuestItem.Of(game, id)?.Role == QuestRole.Hole);
        QuestItem key = QuestItem.Of(game, hole)!.Taken;
        uint item = Enumerable.Range(0, 1000).Select(static id => (uint)id).First(id => QuestItem.Of(game, id) == key);

        Doorway level = Doorway.Build(game: game);
        MoveableInstance switched = level.Place(Moveable(0), level.West, 5, 1);
        level.TriggerFor(level.Place(Moveable(hole), level.West, 2, 3), level.West, 2, 3, TriggerType.Key);
        level.TriggerFor(switched, level.West, 2, 3);
        level.TriggerFor(level.Place(Moveable(hole), level.West, 2, 1), level.West, 2, 1, TriggerType.Key);
        level.TriggerFor(switched, level.West, 2, 1);

        LevelFinding[] missing = [.. new PlayabilityCheck().Run(level.Level).Where(static finding => finding.Id == "Playability.HoleItemMissing")];
        Assert.AreEqual(2, missing.Length);
        Assert.IsTrue(missing.All(static finding => finding.Severity == LevelFindingSeverity.Warning));
        StringAssert.Contains(missing[0].Suggestion!.ToString(), "from another level");

        level.Place(Moveable(item), level.West, 4, 1);

        LevelFinding shortage = new PlayabilityCheck().Run(level.Level).Single(static finding => finding.Id == "Playability.TooFewItems");
        Assert.AreEqual(LevelFindingSeverity.Warning, shortage.Severity);
        StringAssert.Contains(shortage.Message.ToString(), "unless Lara gets more in another way");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WhatLiesBehindADoorWhoseKeyComesInAnotherWayIsNotTold(TRVersion.Game game)
    {
        Doorway level = Doorway.Build(game: game);
        LockDoor(level, level.West, holeNumber: 0);

        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];

        CollectionAssert.AreEqual(new[] { "Playability.HoleItemMissing", "Playability.DoorItemMissing", "Playability.LeftOut" }, findings.Select(static finding => finding.Id).ToArray());
        StringAssert.Matches(findings[^1].Message.ToString(), new("^1 problem is not told.*: the hole .* in the room 'West' with an item from elsewhere\\.$"));
    }

    [TestMethod]
    public void ADoorBehindADoorWhoseKeyComesInAnotherWayIsNotTold()
    {
        Doorway level = Doorway.Build();
        RoomBuilder last = level.Builder.AddRoom("Last", 8, 5, new VectorInt3(12, 0, 0));
        level.East.Portal(new RectangleInt2(7, 2, 7, 2), PortalDirection.WallPositiveX, last.Room);
        LockDoor(level, level.West, holeNumber: 0);
        LockDoor(level, level.East, holeNumber: 1);
        level.Item("PUZZLE_ITEM3", last, 3, 2);

        // Behind both doors, but in a wall of its own.
        level.Item("PUZZLE_ITEM4", last, 5, 2);
        last.Floor(new RectangleInt2(4, 1, 6, 3), 4096);
        level.Builder.Build();

        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];

        CollectionAssert.AreEqual(
            new[] { "Playability.HoleItemMissing", "Playability.HoleItemMissing", "Playability.DoorItemMissing", "Playability.ItemNotReached", "Playability.LeftOut" },
            findings.Select(static finding => finding.Id).ToArray());
        StringAssert.Contains(findings[3].Message.ToString(), "PUZZLE_ITEM4");
        StringAssert.Contains(findings[^1].Message.ToString(), "the room 'East' with an item from elsewhere");
    }

    [TestMethod]
    public void WhatLiesBehindADoorWhoseKeyIsInTheLevelIsTold()
    {
        Doorway level = Doorway.Build();
        MoveableInstance hole = LockDoor(level, level.West, holeNumber: 0);
        QuestItem key = QuestItem.Of(TRVersion.Game.TombEngine, hole.WadObjectId.TypeId)!.Taken;
        level.Place(Moveable(FirstSlot(id => QuestItem.Of(TRVersion.Game.TombEngine, id) == key)), level.East, 5, 2);

        string[] ids = [.. new PlayabilityCheck().Run(level.Level).Select(static finding => finding.Id)];

        CollectionAssert.Contains(ids, "Playability.RoomNotReached");
        CollectionAssert.DoesNotContain(ids, "Playability.LeftOut");
    }

    [TestMethod]
    public void ADoorThatOpensInAnUnknownWayWithoutItsKeyIsNotTold()
    {
        Doorway level = Doorway.Build();
        MoveableInstance hole = LockDoor(level, level.West, holeNumber: 0);
        MoveableInstance door = level.West.Room.Objects.OfType<MoveableInstance>().Last(item => item != hole);

        // The jeep may take her onto the block, where another trigger opens the door.
        level.West.Floor(new RectangleInt2(2, 3, 2, 3), 4096);
        level.TriggerFor(door, level.West, 2, 3).CodeBits = AllBits;
        level.Item("JEEP", level.West, 4, 1);
        level.Builder.Build();

        CollectionAssert.AreEqual(new[] { "Playability.HoleItemMissing", "Playability.LeftOut" }, new PlayabilityCheck().Run(level.Level).Select(static finding => finding.Id).ToArray());
    }

    // Shuts the way to the east of a room with a door that opens with a hole in the same room.
    private static MoveableInstance LockDoor(Doorway level, RoomBuilder room, int holeNumber)
    {
        TRVersion.Game game = level.Level.Settings.GameVersion;
        QuestItem[] taken = [.. Enumerable.Range(0, 2000).Select(id => QuestItem.Of(game, (uint)id)).OfType<QuestItem>().Where(static quest => quest.Role == QuestRole.Hole).Distinct()];
        MoveableInstance door = level.Place(Moveable(FirstSlot(id => PlayRoles.Of(game, id) == PlayRole.Door)), room, 6, 2, 270.0f);
        MoveableInstance hole = level.Place(Moveable(FirstSlot(id => QuestItem.Of(game, id) == taken[holeNumber])), room, 2, 1);
        level.TriggerFor(hole, room, 2, 1, TriggerType.Key);
        level.TriggerFor(door, room, 2, 1).CodeBits = AllBits;

        return hole;
    }

    private static uint FirstSlot(Func<uint, bool> fits)
        => Enumerable.Range(0, 2000).Select(static id => (uint)id).First(fits);

    [TestMethod]
    public void WhenTheSecondRunStopsAtItsLimit_TheNoteSaysSo()
    {
        // The jeep may carry her to all sectors of the two rooms, which are more than the limit.
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        level.Item("JEEP", level.West, 2, 3);
        int first = PlayabilityAnalysis.Run(level.Level).Reached.Count;

        LevelFinding stopped = new PlayabilityCheck { MaxPlaces = first + 1 }.Run(level.Level).Single();
        LevelFinding whole = new PlayabilityCheck().Run(level.Level).Single();

        Assert.AreEqual(("Playability.LeftOut", "Playability.LeftOut"), (stopped.Id, whole.Id));
        StringAssert.Contains(stopped.Message.ToString(), "JEEP");
        StringAssert.Contains(stopped.Message.ToString(), "more places than it looks at");
        Assert.IsFalse(whole.Message.ToString().Contains("more places", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR5, TriggerTargetType.FlipOn, true)]
    [DataRow(TRVersion.Game.TR4, TriggerTargetType.FlipOn, false)]
    [DataRow(TRVersion.Game.TR3, TriggerTargetType.FlipOn, false)]
    [DataRow(TRVersion.Game.TR5, TriggerTargetType.FlipOff, false)]
    public void InTr5AloneATriggerForFlipOnWorksWithoutTheCodeBits(TRVersion.Game game, TriggerTargetType target, bool crosses)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level);
        FlipTrigger(level, 2, 1, TriggerType.Trigger, target, 3, 0x01);

        Assert.AreEqual(crosses, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0);
    }

    [TestMethod]
    [DataRow(1280, 4, true, DisplayName = "Five clicks above the ledge")]
    [DataRow(1536, 4, false, DisplayName = "Six clicks, a few units under her head")]
    [DataRow(1280, 6, true, DisplayName = "Over two sectors")]
    [DataRow(1280, 7, false, DisplayName = "Over three sectors")]
    public void AMonkeySwingBehindTheLedgeIsCaughtInAJump(int ceiling, int firstSector, bool isCaught)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 16, 5, ceiling: ceiling);
        hall.Floor(new RectangleInt2(4, 1, 11, 3), -8192).Flags(new RectangleInt2(firstSector, 2, 11, 2), SectorFlags.Monkey);
        Doorway.Around(builder, hall).Place("LARA", hall, 2, 2);

        Assert.AreEqual(isCaught, PlayabilityAnalysis.Run(builder.Build()).Reached.ContainsKey(new RoomCell(hall.Room, 13, 2)));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, 320u, "SPRINGBOARD")]
    [DataRow(TRVersion.Game.TR2, 86u, "Bounce pad")]
    [DataRow(TRVersion.Game.TR3, 115u, "Springboard, not in the catalog")]
    [DataRow(TRVersion.Game.TR1, 52u, "Movable tall block")]
    [DataRow(TRVersion.Game.TR1X, 52u, "Movable tall block")]
    [DataRow(TRVersion.Game.TR2, 51u, "Black snowmobile")]
    [DataRow(TRVersion.Game.TR2, 52u, "The driver of a snowmobile, who leaves it behind")]
    [DataRow(TRVersion.Game.TombEngine, 167u, "SNOWMOBILE_GUN")]
    [DataRow(TRVersion.Game.TRNG, 500u, "MECH_WARRIOR")]
    [DataRow(TRVersion.Game.TRNG, 502u, "UW_PROPULSOR")]
    [DataRow(TRVersion.Game.TRNG, 504u, "MINE_CART")]
    public void AnObjectThatCarriesOrThrowsLaraMayBeTheWay(TRVersion.Game game, uint slot, string name)
    {
        Doorway level = Doorway.Build(game: game);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        Assert.AreEqual(LevelFindingSeverity.Warning, new PlayabilityCheck().Run(level.Level).Single().Severity);

        level.Place(Moveable(slot), level.West, 2, 3);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id, name);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 46u, "The lightning emitter")]
    [DataRow(TRVersion.Game.TR1X, 46u, "The lightning emitter")]
    [DataRow(TRVersion.Game.TR1, 162u, "The shack on a wire rope")]
    [DataRow(TRVersion.Game.TR2, 71u, "The big bowl")]
    [DataRow(TRVersion.Game.TR2X, 71u, "The big bowl")]
    [DataRow(TRVersion.Game.TR3, 73u, "Tony Firehands")]
    [DataRow(TRVersion.Game.TR5, 274u, "The airlock switch")]
    public void AnObjectThatTurnsAFlipMapByItselfMayBeTheWay(TRVersion.Game game, uint slot, string name)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level, group: 0);
        Assert.AreEqual(LevelFindingSeverity.Warning, new PlayabilityCheck().Run(level.Level).Single().Severity);

        level.Place(Moveable(slot), level.West, 2, 3);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id, name);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 13, true)]
    [DataRow(TRVersion.Game.TR1, 16, true)]
    [DataRow(TRVersion.Game.TR2, 13, true)]
    [DataRow(TRVersion.Game.TR3, 13, true)]
    [DataRow(TRVersion.Game.TR3, 12, false)]
    [DataRow(TRVersion.Game.TR4, 13, false)]
    [DataRow(TRVersion.Game.TRNG, 125, true)]
    public void AFlipEffectThatTurnsAFlipMapMayBeTheWay(TRVersion.Game game, int effect, bool isLeftOut)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level, group: 0);
        FlipEffect(level, effect);

        Assert.AreEqual(isLeftOut, new PlayabilityCheck().Run(level.Level).Single().Severity == LevelFindingSeverity.Information);
    }

    [TestMethod]
    [DataRow(109)]
    [DataRow(118)]
    [DataRow(127)]
    [DataRow(145)]
    [DataRow(289)]
    [DataRow(345)]
    [DataRow(374)]
    [DataRow(310)]
    [DataRow(329)]
    [DataRow(290)]
    [DataRow(371)]
    [DataRow(378)]
    [DataRow(136)]
    [DataRow(158)]
    [DataRow(350)]
    [DataRow(138)]
    [DataRow(167)]
    [DataRow(115)]
    public void ATrngFlipEffectThatRunsTheScriptOrMovesThingsMayBeTheWay(int effect)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        FlipEffect(level, effect);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id);
    }

    [TestMethod]
    [DataRow(27, true)]
    [DataRow(30, true)]
    [DataRow(36, true)]
    [DataRow(40, true)]
    [DataRow(56, true)]
    [DataRow(57, true)]
    [DataRow(63, true)]
    [DataRow(76, true)]
    [DataRow(80, true)]
    [DataRow(85, true)]
    [DataRow(26, false, DisplayName = "Opens a door")]
    [DataRow(37, false, DisplayName = "Swaps a mesh")]
    [DataRow(62, false, DisplayName = "Turns the collision on")]
    [DataRow(77, false, DisplayName = "Turns a tight rope off")]
    public void ATrngActionThatMovesAnObjectMayBeTheWay(int action, bool isLeftOut)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        MoveableInstance platform = level.Item("ANIMATING1", level.West, 3, 3);

        // The trigger is in another room, from which the object does not take her behind the wall.
        RoomBuilder side = level.Builder.AddRoom("Side", 5, 5, new VectorInt3(0, 0, 3));
        level.West.Portal(new RectangleInt2(1, 4, 3, 4), PortalDirection.WallPositiveZ, side.Room);
        side.Add(new TriggerInstance(new RectangleInt2(2, 2, 2, 2))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = platform,
            Timer = new TriggerParameterUshort((ushort)action),
            Extra = new TriggerParameterUshort(1)
        });

        level.Builder.Build();
        LevelFinding finding = new PlayabilityCheck().Run(level.Level).Single();

        Assert.AreEqual(isLeftOut ? "Playability.LeftOut" : "Playability.RoomNotReached", finding.Id);
        Assert.IsTrue(!isLeftOut || finding.Message.ToString().Contains("the action " + action + " in the room 'Side'", StringComparison.Ordinal));
    }

    [TestMethod]
    [DataRow(40, true)]
    [DataRow(56, true)]
    [DataRow(57, true)]
    [DataRow(69, true, DisplayName = "Moves her toward a side")]
    [DataRow(40, false)]
    [DataRow(56, false)]
    [DataRow(57, false)]
    public void ATrngActionThatPutsLaraAtAPlaceMayBeTheWayToEveryRoom(int action, bool isLara)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        RoomBuilder far = level.Builder.AddRoom("Far", 8, 5, new VectorInt3(12, 0, 0));
        level.East.Portal(new RectangleInt2(7, 2, 7, 2), PortalDirection.WallPositiveX, far.Room);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        far.Floor(new RectangleInt2(1, 1, 1, 3), 4096);
        level.Item("PUZZLE_ITEM1", far, 5, 2);
        MoveableInstance lara = level.West.Room.Objects.OfType<MoveableInstance>().Single(static moveable => moveable.WadObjectId == WadMoveableId.Lara);

        level.West.Add(new TriggerInstance(new RectangleInt2(2, 1, 2, 1))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = isLara ? lara : level.Item("ANIMATING1", level.West, 3, 3),
            Timer = new TriggerParameterUshort((ushort)action),
            Extra = new TriggerParameterUshort(1)
        });

        level.Builder.Build();
        string[] ids = [.. new PlayabilityCheck().Run(level.Level).Select(static finding => finding.Id)];

        // Another object that comes to her room, and a push, take her to the next room only.
        Assert.AreEqual(!isLara || action == 69, ids.Contains("Playability.ItemNotReached"));
        CollectionAssert.Contains(ids, "Playability.LeftOut");
    }

    [TestMethod]
    public void TheNoteNamesTheSameThingOnce()
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);

        for (int z = 1; z <= 3; z++)
        {
            level.West.Add(new TriggerInstance(new RectangleInt2(2, z, 2, z))
            {
                TargetType = TriggerTargetType.FlipEffect,
                Target = new TriggerParameterUshort(118),
                Timer = new TriggerParameterUshort((ushort)z)
            });
        }

        string note = new PlayabilityCheck().Run(level.Level).Single().Message.ToString();

        StringAssert.EndsWith(note, "judge: the flip effect 118 in the room 'West'.");
    }

    [TestMethod]
    [DataRow(-2560, null)]
    [DataRow(-3072, "Playability.LeftOut")]
    [DataRow(-4352, "Playability.LeftOut")]
    [DataRow(-4608, "Playability.RoomNotReached")]
    public void AFallThatHurtsLaraButDoesNotKillHerMayBeTheWay(int floor, string? id)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 6, 3), floor);
        level.East.Floor(new RectangleInt2(1, 1, 6, 3), floor);

        LevelFinding? finding = new PlayabilityCheck().Run(level.Level).SingleOrDefault();

        Assert.AreEqual(id, finding?.Id);
        Assert.IsTrue(id != "Playability.LeftOut" || finding!.Message.ToString().Contains("a fall that hurts her in the room 'West'", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AFallThatHurtsOffARopeMayBeTheWay()
    {
        // From the end of the rope to the floor beyond the pit it is more than she falls without harm.
        Doorway level = Doorway.Build();
        level.West.Ceiling(new RectangleInt2(1, 1, 6, 3), 4096).Floor(new RectangleInt2(3, 1, 5, 3), -8192).Floor(new RectangleInt2(6, 1, 6, 3), -1024);
        level.East.Floor(new RectangleInt2(1, 1, 6, 3), -1024);
        level.Level.Settings.MovementProfile = MovementProfile.Default with { GrabGap = 2.0f, SafeDropHeight = 768 };
        level.Item("ROPE", level.West, 3, 2);
        level.Builder.Build();

        PlayabilityReport strict = PlayabilityAnalysis.Run(level.Level);
        Assert.AreEqual(0, RoomOf(strict, level.East).Reached);

        Assert.AreEqual("Playability.LeftOut", new PlayabilityCheck().Run(level.Level).Single().Id);
    }

    private static void FlipEffect(Doorway level, int effect)
        => level.West.Add(new TriggerInstance(new RectangleInt2(2, 1, 2, 1)) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort((ushort)effect), Timer = new TriggerParameterUshort(0) });

    private static WadMoveableId Moveable(uint slot)
        => new(slot);
}
