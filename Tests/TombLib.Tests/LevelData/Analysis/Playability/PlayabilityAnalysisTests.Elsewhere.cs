using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.VisualScripting;

namespace TombLib.Tests.LevelData.Analysis.Playability;

// What changes the level while Lara is somewhere else.
public partial class PlayabilityAnalysisTests
{
    [TestMethod]
    [DataRow("reached", TriggerType.Heavy, null)]
    [DataRow("pen", TriggerType.Heavy, "a heavy trigger in the room 'West' that she does not have to stand on")]
    [DataRow("pen", TriggerType.HeavySwitch, "a heavy switch trigger in the room 'West' that she does not have to stand on")]
    [DataRow("pen", TriggerType.HeavyAntitrigger, "a heavy anti trigger in the room 'West' that she does not have to stand on")]
    [DataRow("lava", TriggerType.Heavy, "a heavy trigger in the room 'West' that she does not have to stand on")]
    [DataRow("lava", TriggerType.Pad, "")]
    public void AnObjectMaySetOffAHeavyTriggerForAFlipMapWhereLaraDoesNotGet(string place, TriggerType type, string? way)
    {
        Doorway level = Doorway.Build();
        PutOutOfReach(level, place);
        FlipAwayTheWall(level);
        FlipTrigger(level, 2, 1, type, TriggerTargetType.FlipMap, 3, AllBits);

        AssertLeftOut(level, way);
    }

    [TestMethod]
    [DataRow("reached", TriggerType.Heavy, null)]
    [DataRow("pen", TriggerType.Heavy, "a heavy trigger in the room 'West'")]
    [DataRow("lava", TriggerType.HeavySwitch, "a heavy switch trigger in the room 'West'")]
    [DataRow("pen", TriggerType.Pad, "")]
    public void AnObjectMaySetOffAHeavyTriggerForADoorWhereLaraDoesNotGet(string place, TriggerType type, string? way)
    {
        Doorway level = Doorway.Build();
        PutOutOfReach(level, place);
        level.TriggerFor(level.Door(), level.West, 2, 1, type).CodeBits = AllBits;

        AssertLeftOut(level, way);
    }

    [TestMethod]
    [DataRow(TriggerTargetType.FinishLevel)]
    [DataRow(TriggerTargetType.Secret)]
    [DataRow(TriggerTargetType.Object)]
    public void AnObjectMaySetOffTheHeavyTriggerThatTheLevelNeeds(TriggerTargetType target)
    {
        Doorway level = Doorway.Build();
        PutOutOfReach(level, "pen");

        if (target == TriggerTargetType.Object)
        {
            MoveableInstance item = level.Item("PUZZLE_ITEM1", level.East, 5, 2);
            item.Invisible = true;
            level.TriggerFor(item, level.West, 2, 1, TriggerType.Heavy).CodeBits = AllBits;
        }
        else
        {
            FlipTrigger(level, 2, 1, TriggerType.Heavy, target, 1, AllBits);
        }

        AssertLeftOut(level, "a heavy trigger in the room 'West'");
    }

    [TestMethod]
    [DataRow(false, null)]
    [DataRow(true, "a heavy trigger in the room 'Hall")]
    public void AnObjectMayTurnAFlipMapBackWhereItKillsLaraNow(bool isDeadly, string? way)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 14, 5);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 12, 2);
        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 3);
        hall.Walls(new RectangleInt2(6, 1, 6, 3));
        flipped.Walls(new RectangleInt2(10, 1, 10, 3));

        if (isDeadly)
            flipped.Flags(new RectangleInt2(4, 3, 4, 3), SectorFlags.DeathFire);

        foreach (RoomBuilder room in new[] { hall, flipped })
        {
            FlipTrigger(level, 3, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, AllBits, room);
            FlipTrigger(level, 4, 3, TriggerType.Heavy, TriggerTargetType.FlipOff, 3, AllBits, room);
        }

        AssertLeftOut(level, way);
    }

    [TestMethod]
    [DataRow(TriggerType.Trigger, true)]
    [DataRow(TriggerType.Combat, true)]
    [DataRow(TriggerType.Pad, false)]
    public void LaraMaySetOffATriggerThatSheJumpsOver(TriggerType type, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        level.West.Flags(new RectangleInt2(4, 1, 4, 3), SectorFlags.DeathFire);
        level.TriggerFor(level.Door(), level.West, 4, 2, type).CodeBits = AllBits;

        AssertLeftOut(level, isLeftOut ? "in the room 'West' that she does not have to stand on" : string.Empty);
    }

    [TestMethod]
    [DataRow(3, 0.0f, true)]
    [DataRow(3, 1.5f, true, DisplayName = "The floor behind the pit is a little lower, too low to grab its edge")]
    [DataRow(4, 0.0f, false, DisplayName = "She hits the wall of the pit below the trigger")]
    [DataRow(4, 10.0f, true, DisplayName = "The floor behind the pit is much lower")]
    public void ATriggerBehindAPitCountsAsJumpedOverOnlyAsFarAsSheJumps(int width, float clicksLower, bool isLeftOut)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 14, 5);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);

        // Behind the pit is deadly ground too, so she gets over the trigger only in the air.
        hall.Floor(new RectangleInt2(4, 1, 12, 3), (int)(-clicksLower * Level.FullClickHeight));
        hall.Flags(new RectangleInt2(4, 1, 12, 3), SectorFlags.DeathFire);
        FlipTrigger(level, 4 + width, 2, TriggerType.Trigger, TriggerTargetType.Secret, 1, AllBits);

        AssertLeftOut(level, isLeftOut ? "in the room 'Hall' that she does not have to stand on" : string.Empty);
    }

    [TestMethod]
    public void ATriggerFarBelowAPillarCountsAsJumpedOver_AlsoWhereTheFallWouldKillHer()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);

        // Only the sector where she starts stays up. The trigger is four sectors away along both sides, which is the longest way that she gets only with a deep fall.
        foreach (RectangleInt2 low in new[] { new RectangleInt2(3, 1, 8, 8), new RectangleInt2(1, 1, 2, 1), new RectangleInt2(1, 2, 1, 8), new RectangleInt2(2, 3, 2, 8) })
        {
            hall.Floor(low, -12 * Level.FullClickHeight);
            hall.Flags(low, SectorFlags.DeathFire);
        }

        FlipTrigger(level, 6, 6, TriggerType.Trigger, TriggerTargetType.Secret, 1, AllBits);

        AssertLeftOut(level, "in the room 'Hall' that she does not have to stand on");
    }

    [TestMethod]
    [DataRow(SectorFlags.Beetle, true)]
    [DataRow(SectorFlags.None, false)]
    public void TheBeetleMaySetOffATriggerOnItsWay(SectorFlags flags, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        PutOutOfReach(level, "pen");
        level.West.Flags(new RectangleInt2(2, 1, 2, 1), flags);
        level.TriggerFor(level.Door(), level.West, 2, 1).CodeBits = AllBits;

        AssertLeftOut(level, isLeftOut ? "in the room 'West' that she does not have to stand on" : string.Empty);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "Wolf", 0, true)]
    [DataRow(TRVersion.Game.TombEngine, "SKELETON", 0, true)]
    [DataRow(TRVersion.Game.TombEngine, "SKELETON", 1, false, DisplayName = "On the next sector")]
    [DataRow(TRVersion.Game.TombEngine, "SMALLMEDI_ITEM", 0, false, DisplayName = "No enemy")]
    public void AnEnemyMayBringTheItemThatLiesWhereItStands(TRVersion.Game game, string name, int distance, bool isLeftOut)
    {
        Doorway level = Doorway.Build(game: game);
        ItemOutOfReach(level);
        level.Item(name, level.West, 2 + distance, 1);

        AssertLeftOut(level, isLeftOut ? "in the room 'West'" : string.Empty);
    }

    [TestMethod]
    [DataRow(40, "the action 40 in the room 'West'")]
    [DataRow(26, "")]
    public void ATrngActionMayMoveAnItemToLara(int action, string way)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        MoveableInstance item = ItemOutOfReach(level);

        // The trigger is in a room beside, so that Lara does not go to the item for it.
        TriggerInstance trigger = NgAction(level.East, 5, 1, item);
        trigger.Timer = new TriggerParameterUshort((ushort)action);
        level.East.Room.Name = "West";

        AssertLeftOut(level, way);
    }

    [TestMethod]
    [DataRow(48, true)]
    [DataRow(50, true)]
    [DataRow(47, false)]
    public void ATrngFlipEffectMayGiveLaraAnItem(int effect, bool isLeftOut)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        ItemOutOfReach(level);
        ushort number = TombLib.NG.NgCatalog.Instance.FlipEffectTrigger.MainList[48].Timer.FixedEnumeration.Single(static item => item.Value.Name!.Split(' ', '\t')[0] == "PUZZLE_ITEM1").Key;
        FlipTrigger(level, 4, 3, TriggerType.Trigger, TriggerTargetType.FlipEffect, effect, AllBits).Timer = new TriggerParameterUshort(number);

        AssertLeftOut(level, isLeftOut ? $"the flip effect {effect} in the room 'West'" : string.Empty);
    }

    [TestMethod]
    [DataRow(TriggerType.Heavy, true)]
    [DataRow(TriggerType.Pad, false)]
    public void AnObjectMayStartATrngFlipEffectThatMovesLaraWhereSheDoesNotGet(TriggerType type, bool isLeftOut)
    {
        // The trigger is in the room that she does not get to.
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        FlipTrigger(level, 3, 2, type, TriggerTargetType.FlipEffect, 79, AllBits, level.East);

        AssertLeftOut(level, isLeftOut ? "the flip effect 79 in the room 'East'" : string.Empty);
    }

    [TestMethod]
    [DataRow(4, "the flip effect 4 in the room 'West'")]
    [DataRow(5, "")]
    public void AFlipEffectMayEndTheLevel(int effect, string way)
    {
        Doorway level = Doorway.Build();
        PutOutOfReach(level, "pen");
        FlipTrigger(level, 2, 1, TriggerType.Pad, TriggerTargetType.FinishLevel, 1, AllBits);
        FlipTrigger(level, 3, 3, TriggerType.Trigger, TriggerTargetType.FlipEffect, effect, AllBits);

        AssertLeftOut(level, way);
    }

    [TestMethod]
    [DataRow("TEN.Flow.EndLevel(2)", true)]
    [DataRow("print(TEN.Flow.GetLevelCount())", false)]
    public void AScriptMayEndTheLevel(string script, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        PutOutOfReach(level, "pen");
        FlipTrigger(level, 2, 1, TriggerType.Pad, TriggerTargetType.FinishLevel, 1, AllBits);

        WithScript(level, script, () => AssertLeftOut(level, isLeftOut ? "the level script" : string.Empty));
    }

    [TestMethod]
    [DataRow("room:SetFlag(TEN.Objects.RoomFlagID.WATER, true)", true)]
    [DataRow("room:SetFlag(TEN.Objects.RoomFlagID.WIND, true)", false)]
    [DataRow("room:GetFlag(TEN.Objects.RoomFlagID.WATER)", false)]
    public void AScriptMayFloodARoom(string script, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);

        WithScript(level, script, () => AssertLeftOut(level, isLeftOut ? "the level script" : string.Empty));
    }

    [TestMethod]
    [DataRow("0", true)]
    [DataRow("3", false)]
    public void AnEventSetMayFloodARoom(string flag, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        var node = new TriggerNodeAction { Function = "LevelFuncs.Engine.Node.SetRoomFlag" };
        node.Arguments.AddRange(new[] { "\"West\"", flag, "true" }.Select(static value => new TriggerNodeArgument { Value = value }));
        var set = new VolumeEventSet { Name = "Flood" };
        set.Events[EventType.OnVolumeEnter].Nodes.Add(node);
        level.Level.Settings.VolumeEventSets.Add(set);

        AssertLeftOut(level, isLeftOut ? "the event set Flood" : string.Empty);
    }

    [TestMethod]
    [DataRow("MoveIt(ObjID.BRIDGE_FLAT)", true)]
    [DataRow("MoveIt(ObjID.SKELETON)", false)]
    public void AScriptMayMoveABridge(string script, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        level.Item("BRIDGE_FLAT", level.West, 3, 3);

        WithScript(level, script, () => AssertLeftOut(level, isLeftOut ? "the level script" : string.Empty));
    }

    [TestMethod]
    public void AScriptMayGiveLaraAnItemOfASlot()
    {
        Doorway level = Doorway.Build();
        ItemOutOfReach(level);

        WithScript(level, "TEN.Inventory.GiveItem(TEN.Objects.ObjID.PUZZLE_ITEM1, 1)", () => AssertLeftOut(level, "the level script"));
    }

    [TestMethod]
    public void AScriptThatNamesTheSlotOfADoorMayOpenIt()
    {
        Doorway level = Doorway.Build();
        level.Door();
        level.Builder.Build();

        WithScript(level, "for _, door in ipairs(TEN.Objects.GetMoveablesBySlot(ObjID.DOOR_TYPE1)) do door:Enable() end",
            () => Assert.IsTrue(new PlayabilityCheck().Run(level.Level).All(static finding => finding.Severity == LevelFindingSeverity.Information)));
    }

    [TestMethod]
    [DataRow(5, false)]
    [DataRow(0, true)]
    [DataRow(-5, true)]
    public void ATimedOrOneShotTriggerOpensADoorLongEnough(int timer, bool isOneShot)
    {
        Doorway level = Doorway.Build();
        TriggerInstance trigger = level.TriggerFor(level.Door(), level.West, 2, 1);
        trigger.CodeBits = AllBits;
        trigger.OneShot = isOneShot;
        trigger.Timer = new TriggerParameterUshort((ushort)(short)timer);

        AssertLeftOut(level, null);
    }

    [TestMethod]
    public void ASwitchTurnsAFlipMapOnAndOffAgain()
    {
        // The way to the item needs the flip map on in the first half and off in the second one.
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 14, 5);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 2, 2);
        level.Item("PUZZLE_ITEM1", hall, 12, 2);
        RoomBuilder flipped = builder.AddFlipRoom(hall.Room, 3);
        hall.Walls(new RectangleInt2(5, 1, 5, 3));
        flipped.Walls(new RectangleInt2(10, 1, 10, 3));

        foreach ((int x, RoomBuilder room) in new[] { (3, hall), (8, flipped) })
        {
            level.TriggerFor(level.Place("SWITCH_TYPE1", hall, x, 1), room, x, 1, TriggerType.Switch);
            FlipTrigger(level, x, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, AllBits, room);
        }

        AssertLeftOut(level, null);
    }

    [TestMethod]
    public void ALevelWithMoreFlipMapsThanTheCheckLooksAtIsNotJudged()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 20, 5);
        var level = Doorway.Around(builder, hall);
        level.Place("LARA", hall, 1, 2);
        RoomBuilder[] sides = [.. Enumerable.Range(0, 5).Select(index => builder.AddRoom("Side" + index, 5, 5, new VectorInt3(3 * index, 0, 3)))];

        for (int index = 0; index < sides.Length; index++)
            hall.Portal(new RectangleInt2(1 + 3 * index, 4, 2 + 3 * index, 4), PortalDirection.WallPositiveZ, sides[index].Room);

        // A block that no flip map takes away.
        level.Item("PUZZLE_ITEM1", hall, 18, 2);
        hall.Floor(new RectangleInt2(17, 1, 17, 3), 4096);
        builder.Build();

        for (int index = 0; index < sides.Length; index++)
        {
            builder.AddFlipRoom(sides[index].Room, (short)(index + 1)).Floor(new RectangleInt2(2, 2, 2, 2), 512);
            FlipTrigger(level, 2 + 2 * index, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, index + 1, AllBits);
        }

        AssertLeftOut(level, "more flip maps than it looks at together");
    }

    [TestMethod]
    public void AWarningThatHoldsWhereverLaraGetsStaysBesideTheJeep()
    {
        Doorway level = Doorway.Build();
        level.Item("JEEP", level.West, 3, 3);
        level.Item("KEY_HOLE1", level.West, 2, 1);
        level.Builder.Build();

        LevelFinding finding = new PlayabilityCheck().Run(level.Level).Single();

        Assert.AreEqual(LevelFindingSeverity.Warning, finding.Severity);
        StringAssert.StartsWith(finding.Id, "Playability.HoleNoTrigger");
    }

    // Puts the sector (2, 1) of the west room where Lara does not get to it, on a high block or in lava.
    private static void PutOutOfReach(Doorway level, string place)
    {
        var sector = new RectangleInt2(2, 1, 2, 1);

        if (place == "pen")
            level.West.Floor(sector, 4096);
        else if (place == "lava")
            level.West.Flags(sector, SectorFlags.DeathFire);
    }

    private static MoveableInstance ItemOutOfReach(Doorway level)
    {
        PutOutOfReach(level, "pen");
        var item = new QuestItem(QuestFamily.Puzzle, QuestRole.Item, 1, 0);
        return level.Place(Moveable(FirstSlot(id => QuestItem.Of(level.Level.Settings.GameVersion, id) == item)), level.West, 2, 1);
    }

    // A way of null means that nothing is found, an empty one that a warning stays, and any other one stands in the note, which is all that is told then.
    private static void AssertLeftOut(Doorway level, string? way)
    {
        level.Builder.Build();
        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];
        string told = string.Join('\n', findings.Select(static finding => $"{finding.Severity} {finding.Id}: {finding.Message}"));

        if (way is null)
            Assert.AreEqual(string.Empty, told);
        else if (way.Length == 0)
            Assert.IsTrue(findings.Any(static finding => finding.Severity == LevelFindingSeverity.Warning), told);
        else
            Assert.IsTrue(findings is [{ Id: "Playability.LeftOut" }] && told.Contains(way, StringComparison.Ordinal), told);
    }
}
