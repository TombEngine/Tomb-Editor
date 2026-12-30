using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Analysis.Playability;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.VisualScripting;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Analysis.Playability;

/// <summary>
/// A level played through from Lara's start: a door shuts its doorway until a trigger opens it, a switch or a key trigger opens it only once Lara reaches it (and holds the key), and
/// the check says what stays shut and why, in steps, with the reachability limits of the level.
/// </summary>
/// <remarks>
/// The levels are two Tomb Engine rooms side by side on X: West (8 by 5 sectors) and East (8 by 5, overlapping West by two columns), joined by a doorway one sector wide at row 2. A
/// door on West (6, 2) turned 270 degrees shuts the doorway (the portal sector West (7, 2) and, beyond it, East (0, 2)). Lara starts on West (2, 2).
/// </remarks>
[TestClass]
public partial class PlayabilityAnalysisTests
{
    private const byte AllBits = 0x1F;

    [TestMethod]
    public void ADoorShutsItsDoorwayUntilTheSwitchThatLaraReachesOpensIt_InTheNextStep()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.SwitchFor(door, level.West, 2, 3);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        DoorReach reach = report.Doors.Single();
        Assert.AreEqual(1, reach.OpenedAt, "The switch is reached in step 0, so the door is open for step 1.");
        Assert.AreEqual(PlayProblem.None, reach.Problem);
        Assert.AreEqual(TriggerType.Switch, reach.Openers.Single().Type);
        Assert.AreEqual(1, RoomOf(report, level.East).FirstReachedAt, "The room behind the door is reached once it is open.");
        Assert.AreEqual(RoomOf(report, level.East).Places, RoomOf(report, level.East).Reached);
        Assert.AreEqual(0, new PlayabilityCheck().Run(level.Level).Count());
    }

    [TestMethod]
    public void WhatLiesRightBehindADoorCountsFromTheStepItOpens_SoADoorWhoseSwitchIsThereOpensAStepLater()
    {
        Doorway level = Doorway.Build();
        MoveableInstance first = level.Door();
        level.SwitchFor(first, level.West, 2, 3);
        level.East.Walls(new RectangleInt2(4, 1, 4, 1)).Walls(new RectangleInt2(4, 3, 4, 3));
        MoveableInstance second = level.Place("DOOR_TYPE1", level.East, 5, 2, 90.0f);
        level.SwitchFor(second, level.East, 1, 2);
        MoveableInstance behindFirst = level.Item("SMALLMEDI_ITEM", level.East, 1, 2);
        MoveableInstance behindSecond = level.Item("SMALLMEDI_ITEM", level.East, 6, 2);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(1, report.Reached[new RoomCell(level.East.Room, 1, 2)], "The place behind the first door waits for it.");
        Assert.AreEqual(1, report.Doors.Single(door => door.Door == first).OpenedAt);
        Assert.AreEqual(1, report.Items.Single(item => item.Item == behindFirst).ReachedAt, "An item on the place behind the door is picked up once the door is open.");
        Assert.AreEqual(2, report.Doors.Single(door => door.Door == second).OpenedAt, "Its switch is reached in step 1, so it is open for step 2.");
        Assert.AreEqual(2, report.Items.Single(item => item.Item == behindSecond).ReachedAt);
        Assert.AreEqual(2, report.Steps);
    }

    [TestMethod]
    public void WhenThePlayStopsAtItsLimit_WhatItDependsOnIsNotJudged_AndTheCheckSaysSoOnce()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.SwitchFor(door, level.West, 5, 3);
        level.Item("KEY_ITEM1", level.East, 4, 2);
        level.East.Add(new TriggerInstance(new RectangleInt2(4, 2, 4, 2)) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) });

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level, maxPlaces: 2);

        Assert.IsTrue(report.Exhausted);
        Assert.AreEqual(PlayProblem.NotJudged, report.Doors.Single().Problem, "The play stopped before Lara got to the switch.");

        LevelFinding finding = PlayabilityCheck.Findings(report, level.Level).Single();
        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        Assert.IsNull(finding.Room, "The note is about the level, not about the door, the key or the finish.");
    }

    [TestMethod]
    public void AFinishThatLaraGetsTo_IsDoubtedWhenAScriptOpensTheDoorOrAKeyIsLeftBehind()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        door.LuaName = "last_door";
        level.East.Add(new TriggerInstance(new RectangleInt2(4, 2, 4, 2)) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) });

        Assert.IsNull(Doubt(), "She does not get there.");

        level.SwitchFor(door, level.West, 2, 3);
        Assert.IsNull(Doubt(), "She pulls the switch and gets there.");

        level.West.Walls(new RectangleInt2(1, 3, 1, 3));
        MoveableInstance key = level.Item("KEY_ITEM1", level.West, 1, 3);
        StringAssert.Contains(Doubt(), "she does not get 1 key or puzzle item (" + PlayabilityText.NameOf(key, TRVersion.Game.TombEngine));

        Doorway scripted = Doorway.Build();
        scripted.Door().LuaName = "last_door";
        scripted.East.Add(new TriggerInstance(new RectangleInt2(4, 2, 4, 2)) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) });

        string path = Path.GetTempFileName();

        try
        {
            File.WriteAllText(path, "GetMoveableByName(\"last_door\"):Enable()");
            scripted.Level.Settings.TenLuaScriptFile = path;
            level = scripted;

            StringAssert.Contains(Doubt(), "as open, because a script or a TRNG trigger may open it");
        }
        finally
        {
            File.Delete(path);
        }

        string? Doubt()
            => PlayabilityText.FinishDoubt(PlayabilityAnalysis.Run(level.Level), TRVersion.Game.TombEngine)?.Message.ToString();
    }

    [TestMethod]
    public void AShutDoorThatNoTriggerOpensKeepsLaraOut_AndTheRoomBehindItIsAWarning()
    {
        Doorway level = Doorway.Build();
        level.Door();
        level.Item("SMALLMEDI_ITEM", level.East, 4, 2);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(PlayProblem.NoTrigger, report.Doors.Single().Problem);
        Assert.AreEqual(0, RoomOf(report, level.East).Reached);
        Assert.IsNull(report.Items.Single().ReachedAt);

        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];
        CollectionAssert.AreEqual(new[] { LevelFindingSeverity.Warning, LevelFindingSeverity.Warning, LevelFindingSeverity.Information }, findings.Select(static finding => finding.Severity).ToArray());
        Assert.AreEqual(new VectorInt2(6, 2), findings[0].Sector, "The finding of the door is at the door.");
        Assert.AreSame(level.East.Room, findings[1].Room, "Portals join the room behind the door to Lara's room, so not getting in is this check's finding.");
        Assert.AreEqual(PickupNote, findings[2].Id);
    }

    [TestMethod]
    [DataRow("DoorsOfTheHall = { 'hall_door', 'other' }", true)]
    [DataRow("GetMoveableByName(\"hall_door\"):Enable()", true)]
    [DataRow("-- GetMoveableByName(\"hall_door\")", false, DisplayName = "In a comment")]
    [DataRow("--[[ Old:\nGetMoveableByName(\"hall_door\")\n]]", false, DisplayName = "In a comment of several lines")]
    [DataRow("--[[ Old\n]] GetMoveableByName(\"hall_door\")", true, DisplayName = "Behind a comment")]
    [DataRow("GetMoveableByName(\"hall_door_2\")", false, DisplayName = "Another name")]
    public void ADoorThatOnlyTheLevelScriptNamesIsTakenAsOpen_AndTheCheckSaysSoOnce(string script, bool opens)
    {
        Doorway level = Doorway.Build();
        level.Door().LuaName = "hall_door";

        string path = Path.GetTempFileName();

        try
        {
            File.WriteAllText(path, script);
            level.Level.Settings.TenLuaScriptFile = path;

            PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);
            LevelFinding[] findings = [.. PlayabilityCheck.Findings(report, level.Level)];

            Assert.AreEqual(opens ? PlayProblem.None : PlayProblem.NoTrigger, report.Doors.Single().Problem);
            Assert.AreEqual(opens, RoomOf(report, level.East).Reached > 0, "The room behind the door is judged as if the door were open.");
            Assert.AreEqual(opens ? 1 : 2, findings.Length, "Shut, the door and the room behind it are findings.");
            Assert.AreEqual(opens, findings[0].Message.ToString().Contains("may be opened by a script (named in the level script " + Path.GetFileName(path), StringComparison.Ordinal), findings[0].Message.ToString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void ADoorThatANodeOfAnEventSetNamesIsTakenAsOpen()
    {
        Doorway level = Doorway.Build();
        level.Door().LuaName = "hall_door";

        var set = new VolumeEventSet { Name = "Open the hall" };
        var first = new TriggerNodeAction();
        var second = new TriggerNodeAction();

        second.Arguments.Add(new TriggerNodeArgument { Name = "moveable", Value = "\"hall_door\"" });
        first.Next = second;
        set.Events[EventType.OnVolumeEnter].Nodes.Add(first);
        level.Level.Settings.VolumeEventSets.Add(set);

        DoorReach door = PlayabilityAnalysis.Run(level.Level).Doors.Single();

        Assert.AreEqual((0, "the event set Open the hall"), (door.OpenedAt, door.ScriptedIn?.ToString()));
    }

    [TestMethod]
    public void WithoutTheDoorLaraWalksThroughTheDoorway_SoTheDoorIsWhatShutsIt()
    {
        Doorway level = Doorway.Build();
        level.Item("SMALLMEDI_ITEM", level.East, 4, 2);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(0, report.Items.Single().ReachedAt);
        Assert.AreEqual(0, report.Steps);
    }

    [TestMethod]
    public void ADoorWhoseCodeBitsAreAllSetStartsOpen()
    {
        Doorway level = Doorway.Build();
        level.Door().CodeBits = AllBits;
        level.Item("SMALLMEDI_ITEM", level.East, 4, 2);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.IsTrue(report.Doors.Single().StartsOpen);
        Assert.AreEqual(0, report.Items.Single().ReachedAt);
    }

    [TestMethod]
    public void AKeyBehindTheDoorItOpensIsNeverReached_AndTheHoleAndTheDoorSaySo()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        MoveableInstance hole = level.KeyHoleFor(door, "KEY_HOLE1", level.West, 2, 3);
        level.Item("KEY_ITEM1", level.East, 4, 2);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        LockReach lockReach = report.Locks.Single();
        Assert.AreSame(hole, lockReach.Hole);
        Assert.AreEqual(QuestItem.Parse("KEY_ITEM1"), lockReach.Takes);
        Assert.AreEqual(PlayProblem.ItemNotReached, lockReach.Problem);
        Assert.AreEqual(1, lockReach.Openers.Single().ReachedSectors, "Lara gets to the hole; she lacks the key.");
        Assert.AreEqual(PlayProblem.ItemNotReached, report.Doors.Single().Problem);

        LevelFinding[] told = [.. new PlayabilityCheck().Run(level.Level).Where(static finding => finding.Sector is not null)];
        CollectionAssert.AreEquivalent(new VectorInt2?[] { new VectorInt2(2, 3), new VectorInt2(6, 2) }, told.Where(static finding => finding.Room?.Name == "West").Select(static finding => finding.Sector).ToArray(), "The hole and the door.");
        Assert.IsTrue(told.All(static finding => finding.Severity == LevelFindingSeverity.Warning), "They depend on where Lara gets.");
    }

    [TestMethod]
    public void AKeyOnLarasSideOpensTheDoor_AndAMissingKeyIsItsOwnProblem()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.KeyHoleFor(door, "KEY_HOLE1", level.West, 2, 3);
        MoveableInstance key = level.Item("KEY_ITEM1", level.West, 4, 3);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(0, report.Locks.Single().UsedAt);
        Assert.AreEqual(1, report.Doors.Single().OpenedAt);

        level.West.Room.RemoveObject(level.Level, key);
        report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(PlayProblem.ItemMissing, report.Locks.Single().Problem);
        Assert.AreEqual(PlayProblem.ItemMissing, report.Doors.Single().Problem);
        Assert.AreEqual(QuestItem.Parse("KEY_ITEM1"), report.Doors.Single().Takes);
    }

    [TestMethod]
    public void TwoPiecesMakeThePuzzleItemThatTheHoleTakes()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.KeyHoleFor(door, "PUZZLE_HOLE2", level.West, 2, 3);
        level.Item("PUZZLE_ITEM2_COMBO1", level.West, 4, 1);

        Assert.AreEqual(PlayProblem.ItemMissing, PlayabilityAnalysis.Run(level.Level).Locks.Single().Problem, "One piece makes no item.");

        level.Item("PUZZLE_ITEM2_COMBO2", level.West, 4, 3);

        Assert.AreEqual(0, PlayabilityAnalysis.Run(level.Level).Locks.Single().UsedAt);
    }

    [TestMethod]
    public void TwoHolesThatTakeTheOnlyKeyAreAShortage()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.KeyHoleFor(door, "KEY_HOLE1", level.West, 2, 3);
        level.KeyHoleFor(door, "KEY_HOLE1", level.West, 2, 1);
        level.Item("KEY_ITEM1", level.West, 4, 3);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        ItemShortage shortage = report.Shortages.Single();
        Assert.AreEqual((2, 1), (shortage.Holes, shortage.Count));
        Assert.IsTrue(new PlayabilityCheck().Run(level.Level).Any(static finding => finding.Id == "Playability.TooFewItems" && finding.Message.ToString().Contains("KEY_ITEM1")));
    }

    [TestMethod]
    public void TriggersThatLaraReachesOpenTheDoorOnlyWhenTheirCodeBitsAddUpToAll()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.TriggerFor(door, level.West, 2, 1).CodeBits = 0b00111;
        TriggerInstance second = level.TriggerFor(door, level.East, 4, 2);
        second.CodeBits = 0b11000;

        DoorReach reach = PlayabilityAnalysis.Run(level.Level).Doors.Single();

        Assert.AreEqual(PlayProblem.CodeBitsMissing, reach.Problem, "The trigger with the other bits is behind the door.");

        level.East.Room.RemoveObject(level.Level, second);
        level.TriggerFor(door, level.West, 3, 1).CodeBits = 0b11000;

        Assert.AreEqual(1, PlayabilityAnalysis.Run(level.Level).Doors.Single().OpenedAt);
    }

    [TestMethod]
    public void AnInvisibleItemIsPickedUpOnceATriggerThatLaraSetsOffShowsIt()
    {
        Doorway level = Doorway.Build();
        MoveableInstance hidden = level.Item("SMALLMEDI_ITEM", level.West, 4, 3);
        hidden.Invisible = true;

        Assert.IsNull(PlayabilityAnalysis.Run(level.Level).Items.Single().ReachedAt);

        level.TriggerFor(hidden, level.West, 3, 3);

        ItemReach item = PlayabilityAnalysis.Run(level.Level).Items.Single();
        Assert.IsTrue(item.StartsHidden);
        Assert.AreEqual(0, item.ReachedAt);
    }

    [TestMethod]
    public void SecretsAndTheFinishCountWhereLaraSetsOffTheirTriggers()
    {
        Doorway level = Doorway.Build();
        level.Door();
        level.West.Add(new TriggerInstance(new RectangleInt2(3, 2, 3, 2)) { TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort(1), Timer = new TriggerParameterUshort(0) });
        level.East.Add(new TriggerInstance(new RectangleInt2(4, 2, 4, 2)) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) });

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual((1, (int?)0), (report.Secrets.Single().Number, report.Secrets.Single().FiredAt));
        Assert.IsNull(report.Finishes.Single().FiredAt);

        LevelFinding finish = new PlayabilityCheck().Run(level.Level).Single(static finding => finding.Message.ToString().Contains("cannot be finished", StringComparison.Ordinal));
        Assert.AreSame(level.East.Room, finish.Room);
        Assert.AreEqual(LevelFindingSeverity.Warning, finish.Severity);
    }

    [TestMethod]
    public void AClosedDoorInsideARoomMakesTheSectorBehindItAWall()
    {
        Doorway level = Doorway.Build();
        level.West.Walls(new RectangleInt2(4, 1, 4, 1)).Walls(new RectangleInt2(4, 3, 4, 3));
        MoveableInstance facingWest = level.Place("DOOR_TYPE1", level.West, 5, 2, 270.0f);
        level.Item("SMALLMEDI_ITEM", level.West, 6, 1);

        Assert.AreEqual(0, PlayabilityAnalysis.Run(level.Level).Items.Single().ReachedAt, "A door turned 270 degrees shuts the sector on its +X side, not the gap at (4, 2).");

        level.West.Room.RemoveObject(level.Level, facingWest);
        level.Place("DOOR_TYPE1", level.West, 5, 2, 90.0f);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);
        Assert.IsNull(report.Items.Single().ReachedAt, "A door turned 90 degrees shuts the sector on its -X side: the gap.");
        Assert.IsFalse(report.Reached.ContainsKey(new RoomCell(level.West.Room, 4, 2)));
    }

    [TestMethod]
    public void TheMovementSettingOfTheLevelDecidesWhatLaraClimbs()
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(5, 1, 6, 3), 1024);
        level.Item("SMALLMEDI_ITEM", level.West, 6, 1);

        Assert.AreEqual(0, PlayabilityAnalysis.Run(level.Level).Items.Single().ReachedAt, "Four clicks are within the climb of the engines.");

        level.Level.Settings.MovementProfile = MovementProfile.Default with { ClimbHeight = 768, JumpGrabRise = 768 };

        Assert.IsNull(PlayabilityAnalysis.Run(level.Level).Items.Single().ReachedAt, "The level climbs three clicks at most.");
    }

    [TestMethod]
    public void TheCheckIsPartOfTheLevelChecks_AndFindsNothingWithoutLara()
    {
        Doorway level = Doorway.Build(placeLara: false);
        level.Door();

        Assert.IsNotNull(LevelChecks.Find(PlayabilityCheck.CheckId));
        Assert.AreEqual(0, new PlayabilityCheck().Run(level.Level).Count());
        Assert.IsNull(PlayabilityAnalysis.Run(level.Level).Start);
    }

    [TestMethod]
    public void ASlantedJumpThroughAShutDoorWaitsForTheDoor()
    {
        // The floor behind the doorway is out of reach but for a ledge beside the line of the door.
        Doorway level = Doorway.Build();
        level.East.Floor(new RectangleInt2(1, 1, 6, 3), -4096).Floor(new RectangleInt2(2, 3, 2, 3), 0);
        MoveableInstance door = level.Door();
        level.SwitchFor(door, level.West, 2, 3);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(1, report.Reached[new RoomCell(level.East.Room, 2, 3)]);
    }

    [TestMethod]
    public void ADoorBesideAWallPortalShutsTheDoorwayFromBothSides()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();

        CollectionAssert.AreEqual(
            new[] { new RoomSector(level.West.Room, 7, 2), new RoomSector(level.East.Room, 0, 2) },
            DoorBlock.SectorsOf(door).ToArray(),
            "The portal sector behind the door, and the sector under the door in the room beyond, which is that room's portal back.");
    }

    [TestMethod]
    public void TheAngleThatTurnsADoorToASideShutsThatSide()
    {
        foreach (Direction side in new[] { Direction.NegativeZ, Direction.NegativeX, Direction.PositiveZ, Direction.PositiveX })
        {
            Assert.AreEqual(side, DoorBlock.SideOf(DoorBlock.RotationOf(side)), side.ToString());
            Assert.AreEqual(LevelSpace.OffsetOf(side), DoorBlock.OffsetOf(DoorBlock.RotationOf(side)), side.ToString());
        }
    }

    [TestMethod]
    public void HolesAndItemsArePairedByTheNumberInTheirSlotNames()
    {
        Assert.AreEqual(new QuestItem(QuestFamily.Key, QuestRole.Item, 2, 0), QuestItem.Parse("KEY_HOLE2")?.Taken);
        Assert.AreEqual(new QuestItem(QuestFamily.Puzzle, QuestRole.Piece, 3, 2), QuestItem.Parse("PUZZLE_ITEM3_COMBO2"));
        Assert.AreEqual(new QuestItem(QuestFamily.Puzzle, QuestRole.Item, 1, 0), QuestItem.Parse("PUZZLE_ITEM_1"), "The spelling with a separator before the number.");
        Assert.IsNull(QuestItem.Parse("KEY_ITEM_COMBO1"), "A piece without a number belongs to no item.");
        Assert.AreEqual(QuestRole.Done, QuestItem.Of(TRVersion.Game.TR4, MoveableId(TRVersion.Game.TR4, "PUZZLE_DONE2"))?.Role);
        Assert.AreEqual("KEY_HOLE3", QuestItem.Of(TRVersion.Game.TR1, MoveableId(TRVersion.Game.TR1, "Lock 3"))?.ToString(),
            "A classic object is read through the Tomb Engine slot of its catalog.");
    }

    [TestMethod]
    public void TheCodeBitsOfASectorAreThoseOfItsSetupTrigger_SoTwoKeysOnOneSectorSetTheBitsOfTheFirst()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        MoveableInstance first = level.Place("KEY_HOLE1", level.West, 2, 3);
        MoveableInstance second = level.Place("KEY_HOLE2", level.West, 2, 3);
        level.Item("KEY_ITEM1", level.West, 3, 1);
        level.Item("KEY_ITEM2", level.West, 4, 1);
        level.TriggerFor(first, level.West, 2, 3, TriggerType.Key).CodeBits = 0b00111;
        level.TriggerFor(second, level.West, 2, 3, TriggerType.Key).CodeBits = 0b11000;
        TriggerInstance opener = level.TriggerFor(door, level.West, 2, 3);

        DoorReach reach = PlayabilityAnalysis.Run(level.Level).Doors.Single();

        Assert.IsNull(reach.OpenedAt, "The game sets only the bits of the first key trigger.");
        Assert.AreEqual(PlayProblem.CodeBitsMissing, reach.Problem);

        Trigger(level, first).CodeBits = AllBits;
        opener.CodeBits = 0;

        Assert.AreEqual(1, PlayabilityAnalysis.Run(level.Level).Doors.Single().OpenedAt, "The bits of the trigger of the door itself do not matter.");
    }

    [TestMethod]
    public void AnAntitriggerThatIsNotTheSetupOfItsSectorOpensTheDoorAsTheSetupTriggerSays()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.West.Add(new TriggerInstance(new RectangleInt2(2, 1, 2, 1)) { TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort(1), Timer = new TriggerParameterUshort(0) });
        level.TriggerFor(door, level.West, 2, 1, TriggerType.Antitrigger);

        DoorReach reach = PlayabilityAnalysis.Run(level.Level).Doors.Single();

        Assert.AreEqual(1, reach.OpenedAt, "The type of the sector is that of its first trigger.");
        Assert.AreEqual(1, reach.Openers.Count, "So the trigger is an opener of the door.");
    }

    [TestMethod]
    public void ADoorThatNoWadHasIsMissingAndNotOpen_AndTheDoorwayIsFree()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Place("DOOR_TYPE1", level.West, 6, 2, 270.0f, inWads: false);
        level.SwitchFor(door, level.West, 2, 3);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        DoorReach reach = report.Doors.Single();
        Assert.IsNull(reach.OpenedAt);
        Assert.AreEqual(PlayProblem.Missing, reach.Problem);
        Assert.AreEqual(0, RoomOf(report, level.East).FirstReachedAt, "The compiler leaves the door out, so nothing shuts the doorway.");
        StringAssert.Contains(PlayabilityText.Of(reach, TRVersion.Game.TombEngine)?.Message.ToString(), "in no loaded wad");
        Assert.AreEqual(0, new PlayabilityCheck().Run(level.Level).Count(), "The check of missing objects reports it.");
    }

    [TestMethod]
    public void ASwitchThatNoWadHasSetsNothingOff_AndAMissingKeyIsNeverPickedUp()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        MoveableInstance device = level.Place("SWITCH_TYPE1", level.West, 2, 3, inWads: false);
        level.TriggerFor(device, level.West, 2, 3, TriggerType.Switch);
        level.TriggerFor(door, level.West, 2, 3);
        MoveableInstance key = level.Place("KEY_ITEM1", level.West, 3, 1, inWads: false);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(PlayProblem.DeviceMissing, report.Doors.Single().Problem);
        Assert.IsNull(report.Doors.Single().OpenedAt);

        ItemReach reach = report.Items.Single(item => item.Item == key);
        Assert.IsTrue(reach.Missing);
        Assert.IsNull(reach.ReachedAt);
    }

    [TestMethod]
    public void ATriggerThatTheEngineDoesNotHaveOpensAndFinishesNothing()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        TriggerInstance opener = level.TriggerFor(door, level.West, 2, 1);
        TriggerInstance finish = level.West.Add(new TriggerInstance(new RectangleInt2(3, 1, 3, 1)) { TargetType = TriggerTargetType.FinishLevel, Target = new TriggerParameterUshort(0), Timer = new TriggerParameterUshort(0) });

        Assert.AreEqual(1, PlayabilityAnalysis.Run(level.Level).Doors.Single().OpenedAt);

        opener.TriggerType = finish.TriggerType = TriggerType.ConditionNg;
        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(PlayProblem.NoTrigger, report.Doors.Single().Problem, "Only the extended trigger set has conditions, so the compiler leaves the trigger out.");
        Assert.AreEqual(0, report.Finishes.Count);
    }

    [TestMethod]
    public void ATrngActionThatNamesADoorIsTakenToOpenIt_AndTheCheckSaysSoOnce()
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        MoveableInstance door = level.Door();
        TriggerInstance trigger = NgAction(level.West, 3, 3, door);

        // The code bits belong to the triggers of objects, so the bits of the sector do not keep the door shut.
        trigger.CodeBits = 0b00001;

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);
        DoorReach reach = report.Doors.Single();

        Assert.AreEqual(1, reach.OpenedAt);
        Assert.IsTrue(reach.IsAssumed);
        Assert.AreSame(trigger, reach.Openers.Single().Trigger);
        Assert.IsTrue(reach.Openers.Single().IsAssumed);
        Assert.AreEqual(1, RoomOf(report, level.East).FirstReachedAt, "The room behind the door is judged as if the trigger opened the door.");

        LevelFinding finding = new PlayabilityCheck().Run(level.Level).Single();

        Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
        StringAssert.Contains(finding.Message.ToString(), "may be opened by a TRNG trigger, a plain trigger with the target type ActionNg in the room 'West' at sector (3, 3)");
    }

    [TestMethod]
    public void ATrngTriggerOutOfLarasReachDoesNotOpenItsDoor()
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);

        NgAction(level.East, 4, 2, level.Door());

        DoorReach reach = PlayabilityAnalysis.Run(level.Level).Doors.Single();

        Assert.IsNull(reach.OpenedAt);
        Assert.AreEqual(PlayProblem.TriggerNotReached, reach.Problem);
    }

    [TestMethod]
    [DataRow(TriggerType.Trigger, false, DisplayName = "A plain trigger of the same sector opens the door for certain")]
    [DataRow(TriggerType.Antitrigger, true, DisplayName = "An anti trigger does not, but the action runs")]
    [DataRow(TriggerType.Dummy, null, DisplayName = "A dummy runs nothing")]
    public void TheTypeOfTheSectorHoldsForTheObjectTriggersAlone(TriggerType type, bool? isAssumed)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        MoveableInstance door = level.Door();

        level.TriggerFor(door, level.West, 3, 3, type);
        NgAction(level.West, 3, 3, door).TriggerType = type;

        DoorReach reach = PlayabilityAnalysis.Run(level.Level).Doors.Single();

        Assert.AreEqual(isAssumed is null ? null : 1, reach.OpenedAt);
        Assert.AreEqual(isAssumed ?? false, reach.IsAssumed);
    }

    [TestMethod]
    public void AConditionThatTestsADoorDoesNotOpenIt_AndTheMessageDoesNotSayThatNoTriggerNamesIt()
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);

        level.West.Add(new TriggerInstance(new RectangleInt2(3, 3, 3, 3))
        {
            TriggerType = TriggerType.ConditionNg,
            TargetType = TriggerTargetType.ParameterNg,
            Target = level.Door(),
            Timer = new TriggerParameterUshort(26)
        });

        DoorReach reach = PlayabilityAnalysis.Run(level.Level).Doors.Single();
        string message = PlayabilityText.Of(reach, TRVersion.Game.TRNG)!.Message.ToString();

        Assert.AreEqual(PlayProblem.NoTrigger, reach.Problem);
        Assert.AreEqual(0, reach.Openers.Count);
        StringAssert.Contains(message, "stays shut: no trigger opens it. It is named by a condition trigger in the room 'West' at sector (3, 3)");
    }

    [TestMethod]
    public void ManyDoorsOfTrngTriggersAreOneFinding()
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        MoveableInstance door = level.Door();
        MoveableInstance second = level.Place("DOOR_TYPE1", level.East, 5, 2, 90.0f);

        NgAction(level.West, 3, 3, door);
        NgAction(level.West, 4, 3, second);

        StringAssert.Contains(new PlayabilityCheck().Run(level.Level).Single().Message.ToString(), "2 doors may be opened by TRNG triggers that name them: ");
    }

    [TestMethod]
    public void ATrngTriggerShowsTheHiddenItemThatItNames()
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        MoveableInstance hidden = level.Item("SMALLMEDI_ITEM", level.West, 4, 3);
        hidden.Invisible = true;

        NgAction(level.West, 3, 3, hidden);

        Assert.AreEqual(0, PlayabilityAnalysis.Run(level.Level).Items.Single().ReachedAt);
    }

    [TestMethod]
    public void AWayThatTheCallerVouchesForLeadsPastAShutDoor_AndADoorSaidToBeOpenIsOpen()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        MoveableInstance item = level.Item("SMALLMEDI_ITEM", level.East, 4, 2);
        var link = new PlayLink(new RoomCell(level.West.Room, 5, 3), new RoomCell(level.East.Room, 5, 1));

        PlayabilityReport linked = PlayabilityAnalysis.Run(level.Level, new PlayabilityAssumptions { Links = [link] });

        Assert.AreEqual(0, linked.Items.Single(reach => reach.Item == item).ReachedAt);
        Assert.IsNull(linked.Doors.Single().OpenedAt, "The link leads past the door and does not open it.");

        PlayabilityReport open = PlayabilityAnalysis.Run(level.Level, new PlayabilityAssumptions { OpenDoors = [door] });

        Assert.AreEqual(0, open.Items.Single().ReachedAt);
        Assert.AreEqual(0, open.Doors.Single().OpenedAt);
    }

    [TestMethod]
    public void WithAFlipMapOnTheFlipRoomIsReadInPlaceOfItsBaseRoom()
    {
        Doorway level = Doorway.Build();
        level.West.Walls(new RectangleInt2(4, 1, 4, 3));
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);

        foreach (Sector sector in Enumerable.Range(1, 3).Select(z => flipped.Room.Sectors[4, z]))
            sector.Type = SectorType.Floor;

        level.Builder.Build();

        Assert.AreEqual(0, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached, "A wall stands across the room.");

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level, new PlayabilityAssumptions { FlipMapsOn = new HashSet<int> { 3 } });

        Assert.AreSame(flipped.Room, report.Start?.Room);
        Assert.AreEqual(RoomOf(report, level.East).Places, RoomOf(report, level.East).Reached);
        Assert.IsFalse(report.Rooms.Any(room => room.Room == level.West.Room));
    }

    [TestMethod]
    [DataRow(TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x1F, true)]
    [DataRow(TriggerType.Antitrigger, TriggerTargetType.FlipMap, 3, 0x1F, true, DisplayName = "The type of the trigger does not count")]
    [DataRow(TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x0F, false, DisplayName = "A code bit is missing")]
    [DataRow(TriggerType.Trigger, TriggerTargetType.FlipMap, 2, 0x1F, false, DisplayName = "Another flip map")]
    [DataRow(TriggerType.Trigger, TriggerTargetType.FlipOn, 3, 0x1F, false, DisplayName = "Flip on needs the code bits of a flip map trigger")]
    [DataRow(TriggerType.Dummy, TriggerTargetType.FlipMap, 3, 0x1F, false)]
    public void ATriggerForAFlipMapLetsLaraGoOnInTheOtherVersionOfTheRoom(TriggerType type, TriggerTargetType target, int map, int bits, bool crosses)
    {
        Doorway level = Doorway.Build();
        FlipAwayTheWall(level);
        FlipTrigger(level, 2, 1, type, target, map, bits);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(crosses ? 1 : null, RoomOf(report, level.East).FirstReachedAt);
    }

    [TestMethod]
    public void TwoTriggersSetTheCodeBitsOfAFlipMapTogether_AndTheOneForFlipOnWaitsForThem()
    {
        Doorway level = Doorway.Build();
        FlipAwayTheWall(level);
        FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x0F);
        FlipTrigger(level, 3, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x10);

        Assert.AreEqual(1, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).FirstReachedAt);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, true)]
    [DataRow(TRVersion.Game.TR4, false)]
    public void InTheFirstGamesEveryFlipMapTurnsAllRooms(TRVersion.Game game, bool crosses)
    {
        Doorway level = Doorway.Build(game: game);
        FlipAwayTheWall(level, group: 0);
        FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 5, 0x1F);

        Assert.AreEqual(crosses, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0);
    }

    [TestMethod]
    [DataRow(TriggerTargetType.FlipOff, TriggerType.Trigger, true)]
    [DataRow(TriggerTargetType.FlipMap, TriggerType.Trigger, false)]
    public void WhatLiesBehindAWallOfTheFlippedRoomIsReachedOnlyAfterItIsTurnedBack(TriggerTargetType back, TriggerType type, bool getsThere)
    {
        // The wall at x = 4 is gone in the flip room, but there the sectors at x = 6 are walls. The secret needs both: out over x = 4 with the flip map on, then back off.
        Doorway level = Doorway.Build();
        RoomBuilder flipped = FlipAwayTheWall(level);
        flipped.Walls(new RectangleInt2(6, 1, 6, 3));
        level.Builder.Build();
        FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x1F);
        TriggerInstance turnBack = FlipTrigger(level, 5, 2, type, back, 3, 0x1F);
        flipped.Add(Copy(turnBack));

        Assert.AreEqual(getsThere, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0);
    }

    [TestMethod]
    public void ADoorThatIsOpenAndAnItemThatSheHoldsStaySoWhenTheRoomsTurn()
    {
        Doorway level = Doorway.Build();
        FlipAwayTheWall(level);
        FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x1F);
        level.SwitchFor(level.Door(), level.West, 1, 1);
        MoveableInstance item = level.Item("PUZZLE_ITEM1", level.West, 5, 1);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.IsTrue(RoomOf(report, level.East).Reached > 0, "The door was opened before the rooms turned.");
        Assert.IsNotNull(report.Items.Single(reach => reach.Item == item).ReachedAt, "The item of the base room is there in the flip room too.");
    }

    [TestMethod]
    [DataRow(0, true)]
    [DataRow(-2048, false)]
    public void LaraGetsBackToTheRoomThatTurnedFromFarAway_OverTheWaysThatSheCame(int farSide, bool getsBack)
    {
        // She jumps over a pit far from the flip room, turns the flip map behind it, and must jump back to the sectors that only the flip room has open. From a far side that lies too low she does not get back.
        Doorway level = Doorway.Build();
        level.West.Walls(new RectangleInt2(1, 1, 1, 3));
        RoomBuilder far = level.Builder.AddRoom("Far", 14, 5, level.East.Room.Position + new VectorInt3(6, 0, 0));
        level.East.Portal(new RectangleInt2(7, 1, 7, 3), PortalDirection.WallPositiveX, far.Room);
        far.Floor(new RectangleInt2(7, 1, 8, 3), -8192).Floor(new RectangleInt2(9, 1, 12, 3), farSide);

        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);

        foreach (Sector sector in Enumerable.Range(1, 3).Select(z => flipped.Room.Sectors[1, z]))
            sector.Type = SectorType.Floor;

        level.Builder.Build();
        FlipTrigger(level, 11, 2, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x1F, far);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.IsTrue(report.Reached.ContainsKey(new RoomCell(far.Room, 11, 2)));
        Assert.AreEqual(getsBack, report.Reached.ContainsKey(new RoomCell(flipped.Room, 1, 2)));
    }

    [TestMethod]
    public void AFlipRoomThatChangesNothingForLaraIsNoPlanOfItsOwn()
    {
        Doorway level = Doorway.Build();
        FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, 0x1F);
        int places = PlayabilityAnalysis.Run(level.Level).Places.Count;

        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, 3);
        level.Builder.Build();
        Assert.AreEqual(places, PlayabilityAnalysis.Run(level.Level).Places.Count);

        flipped.Floor(new RectangleInt2(2, 2, 2, 2), 256);
        level.Builder.Build();
        Assert.IsTrue(PlayabilityAnalysis.Run(level.Level).Places.Count > places);
    }

    [TestMethod]
    [DataRow("PUSHABLE_OBJECT1", false, true)]
    [DataRow("RAISING_BLOCK1", false, true)]
    [DataRow("JEEP", false, true)]
    [DataRow("RAISING_BLOCK1", true, false, DisplayName = "In a room that she does not get to")]
    [DataRow("SMALLMEDI_ITEM", false, false)]
    public void WhereAnObjectThatTheCheckCannotJudgeMayBeTheWay_OneNoteStandsForTheWarnings(string name, bool isFar, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        level.Item("KEY_ITEM1", level.East, 4, 2);
        level.Item(name, isFar ? level.East : level.West, 2, 3);

        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];

        if (!isLeftOut)
        {
            Assert.AreEqual(2, findings.Count(static finding => finding.Severity == LevelFindingSeverity.Warning), "The key and the room.");
            Assert.IsFalse(findings.Any(static finding => finding.Id == "Playability.LeftOut"));
            return;
        }

        LevelFinding note = findings.Single();
        Assert.AreEqual((LevelFindingSeverity.Information, "Playability.LeftOut", (Room?)null), (note.Severity, note.Id, note.Room));
        StringAssert.StartsWith(note.Message.ToString(), "2 problems are not told");
        StringAssert.Contains(note.Message.ToString(), "in the room 'West'");
    }

    [TestMethod]
    public void ANoteLeavesTheWarningsThatNoWayExplains()
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        level.Item("RAISING_BLOCK1", level.West, 2, 3);
        MoveableInstance door = level.Place("DOOR_TYPE1", level.East, 5, 2);
        level.KeyHoleFor(level.Place("DOOR_TYPE2", level.East, 3, 2), "KEY_HOLE1", level.West, 1, 1);

        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];

        Assert.AreEqual(1, findings.Count(static finding => finding.Id == "Playability.HoleItemMissing"), "The level has no key, whatever way she takes.");
        Assert.IsTrue(findings.Any(finding => finding.Severity == LevelFindingSeverity.Warning && finding.Sector == door.SectorPosition), "Nothing opens the door.");
        Assert.AreEqual(1, findings.Count(static finding => finding.Id == "Playability.LeftOut"));
    }

    [TestMethod]
    [DataRow("Lara:SetPosition(TEN.Vec3(0, 0, 0))", true)]
    [DataRow("-- Lara:SetPosition(TEN.Vec3(0, 0, 0))", false)]
    [DataRow("print(Lara:GetPosition())", false)]
    public void AScriptThatMovesLaraMayBeTheWayToEverything(string script, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);

        WithScript(level, script, () =>
        {
            LevelFinding finding = new PlayabilityCheck().Run(level.Level).Single();
            Assert.AreEqual(isLeftOut ? LevelFindingSeverity.Information : LevelFindingSeverity.Warning, finding.Severity);
            Assert.AreEqual(isLeftOut, finding.Message.ToString().Contains("the level script", StringComparison.Ordinal));
        });
    }

    [TestMethod]
    [DataRow("TEN.Flow.FlipMap(3)", true)]
    [DataRow("print(TEN.Flow.GetFlipMapStatus(3))", false)]
    public void AScriptMayTurnTheFlipMaps(string script, bool isLeftOut)
    {
        Doorway level = Doorway.Build();
        FlipAwayTheWall(level);

        WithScript(level, script, () => Assert.AreEqual(isLeftOut, new PlayabilityCheck().Run(level.Level).Single().Severity == LevelFindingSeverity.Information));
    }

    [TestMethod]
    [DataRow(79, true)]
    [DataRow(78, false)]
    public void ATrngFlipEffectThatMovesLaraMayBeTheWay(int effect, bool isLeftOut)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TRNG);
        level.West.Floor(new RectangleInt2(4, 1, 4, 3), 4096);
        level.West.Add(new TriggerInstance(new RectangleInt2(2, 1, 2, 1)) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort((ushort)effect), Timer = new TriggerParameterUshort(0) });

        Assert.AreEqual(isLeftOut, new PlayabilityCheck().Run(level.Level).Single().Severity == LevelFindingSeverity.Information);
    }

    [TestMethod]
    public void TheCheckStopsWhenItIsCancelled()
    {
        Doorway level = Doorway.Build();
        ILevelCheck check = new PlayabilityCheck();

        Assert.ThrowsException<OperationCanceledException>(() => check.Run(level.Level, null, new CancellationToken(canceled: true)).ToArray());
    }

    [TestMethod]
    public void TheCheckCountsThePlacesThatItLookedAt_InEverySetOfFlipMaps()
    {
        Doorway level = Doorway.Build();
        var analysis = new PlayabilityAnalysis(level.Level, PlayabilityAssumptions.None, PlayabilityAnalysis.DefaultMaxPlaces);
        Assert.AreEqual(0, analysis.PlacesReached);

        PlayabilityReport report = analysis.Play();

        Assert.AreEqual(report.Reached.Count, analysis.PlacesReached);
        Assert.AreEqual("12,345 places looked at", PlayabilityText.PlacesLookedAt(12345).ToString());
    }

    /// <summary>Every value of the reachability limits decides whether Lara gets from the west to the east room of a level that is built for it.</summary>
    [TestMethod]
    [DataRow("step", 384, 256)]
    [DataRow("climb", 1792, 1024)]
    [DataRow("crawl", 400, 600)]
    [DataRow("headroom", 762, 900)]
    [DataRow("swim", 256, 400)]
    [DataRow("drop", 3072, 2560)]
    [DataRow("exit", 511, 128)]
    [DataRow("landing gap", 2.0f, 1.5f)]
    [DataRow("grab gap", 3.0f, 2.0f)]
    [DataRow("landing rise", 256, 0)]
    [DataRow("grab rise", 1024, 512)]
    public void EveryReachabilityLimitDecidesWhatLaraReaches(string limit, float enough, float tooLittle)
    {
        Assert.IsTrue(Crosses(enough), "With the value that lets her through.");
        Assert.IsFalse(Crosses(tooLittle), "With the other one.");

        bool Crosses(float value)
        {
            Doorway level = Doorway.Build();
            var toTheDoorway = new RectangleInt2(4, 1, 6, 3);
            var east = new RectangleInt2(1, 1, 6, 3);
            int units = (int)value;
            MovementProfile profile = MovementProfile.Default;

            switch (limit)
            {
                case "step":
                    level.West.Floor(toTheDoorway, 384);
                    profile = profile with { StepHeight = units, ClimbHeight = 256, JumpLandingRise = 0, JumpGrabRise = 0 };
                    break;

                case "climb":
                    level.West.Floor(toTheDoorway, 1536);
                    profile = profile with { ClimbHeight = units };
                    break;

                case "crawl":
                    level.West.Ceiling(toTheDoorway, 512);
                    profile = profile with { CrawlHeight = units };
                    break;

                case "headroom":
                    level.West.Ceiling(toTheDoorway, 800);
                    profile = profile with { Headroom = units, CrawlHeight = 0 };
                    break;

                case "swim":
                    level.West.Ceiling(toTheDoorway, 300).Room.Properties.Type = RoomType.Water;
                    level.East.Room.Properties.Type = RoomType.Water;
                    profile = profile with { SwimHeight = units };
                    break;

                case "drop":
                    level.West.Floor(toTheDoorway, -2816);
                    level.East.Floor(east, -2816);
                    profile = profile with { SafeDropHeight = units };
                    break;

                case "exit":
                    RoomBuilder pool = level.Builder.AddRoom("Pool", 5, 5, new VectorInt3(0, -2048, 0), ceiling: 2048);
                    pool.Room.Properties.Type = RoomType.Water;
                    pool.Portal(new RectangleInt2(1, 1, 3, 3), PortalDirection.Ceiling, level.West.Room);
                    level.West.Floor(toTheDoorway, 256);
                    profile = profile with { WaterExitHeight = units };
                    break;

                // It decides only where she cannot grab the edge, since a grab goes farther.
                case "landing gap":
                    level.West.Floor(new RectangleInt2(4, 1, 5, 3), -8192).Floor(new RectangleInt2(6, 1, 6, 3), 256);
                    profile = profile with { LandingGap = value, JumpGrabRise = 0 };
                    break;

                case "grab gap":
                    level.West.Floor(toTheDoorway, -8192);
                    profile = profile with { GrabGap = value };
                    break;

                case "landing rise":
                    level.West.Floor(new RectangleInt2(4, 1, 4, 3), -8192).Floor(new RectangleInt2(5, 1, 6, 3), 256);
                    profile = profile with { JumpLandingRise = units, JumpGrabRise = 0 };
                    break;

                case "grab rise":
                    level.West.Floor(new RectangleInt2(4, 1, 4, 3), -8192).Floor(new RectangleInt2(5, 1, 6, 3), 768);
                    profile = profile with { JumpGrabRise = units };
                    break;
            }

            level.Builder.Build();
            level.Level.Settings.MovementProfile = profile;

            return RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0;
        }
    }

    private static void WithScript(Doorway level, string script, Action act)
    {
        string path = Path.GetTempFileName();

        try
        {
            File.WriteAllText(path, script);
            level.Level.Settings.TenLuaScriptFile = path;
            act();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A wall across the west room that is gone in its flip room.
    private static RoomBuilder FlipAwayTheWall(Doorway level, short group = 3)
    {
        level.West.Walls(new RectangleInt2(4, 1, 4, 3));
        RoomBuilder flipped = level.Builder.AddFlipRoom(level.West.Room, group);

        foreach (Sector sector in Enumerable.Range(1, 3).Select(z => flipped.Room.Sectors[4, z]))
            sector.Type = SectorType.Floor;

        level.Builder.Build();
        return flipped;
    }

    private static TriggerInstance FlipTrigger(Doorway level, int x, int z, TriggerType type, TriggerTargetType target, int map, int bits, RoomBuilder? room = null)
    {
        var trigger = new TriggerInstance(new RectangleInt2(x, z, x, z))
        {
            TriggerType = type,
            TargetType = target,
            Target = new TriggerParameterUshort((ushort)map),
            Timer = new TriggerParameterUshort(0),
            CodeBits = (byte)bits
        };

        (room ?? level.West).Add(trigger);
        return trigger;
    }

    private static TriggerInstance Copy(TriggerInstance trigger)
        => (TriggerInstance)trigger.Clone();

    [TestMethod]
    [DataRow("ROPE", 4, 4.0f, true)]
    [DataRow("ROPE", 4, 3.0f, false)]
    [DataRow("POLEROPE", 5, 3.0f, true)]
    [DataRow("POLEROPE", 5, 2.0f, false)]
    [DataRow("SMALLMEDI_ITEM", 5, 4.0f, false)]
    public void ARopeOrAPoleOverAPitTakesLaraAsFarAsTheLimitsSay(string name, int x, float gap, bool crosses)
    {
        // The pit is four sectors long, too far for a jump, and ends two and a half sectors from the pole and three and a half from the rope.
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 6, 3), -8192);
        level.East.Floor(new RectangleInt2(1, 1, 1, 3), -8192);
        level.Item(name, level.West, x, 2);
        level.Level.Settings.MovementProfile = MovementProfile.Default with { RopeGap = gap, PoleGap = gap, GrabGap = 2.0f };

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(crosses, report.Reached.ContainsKey(new RoomCell(level.East.Room, 3, 2)));
        Assert.AreEqual(name == "POLEROPE", report.Reached.ContainsKey(new RoomCell(level.West.Room, 5, 2)), "The pole goes down to the floor of the pit, the rope does not.");
    }

    [TestMethod]
    public void AShutDoorIsInTheWayOfASwing_UntilItOpens()
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(4, 1, 6, 3), -8192);
        level.East.Floor(new RectangleInt2(1, 1, 1, 3), -8192);
        level.Item("ROPE", level.West, 5, 2);
        MoveableInstance door = level.Door();
        Assert.AreEqual(0, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached);

        level.SwitchFor(door, level.West, 1, 1);
        Assert.AreEqual(1, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).FirstReachedAt);
    }

    [TestMethod]
    [DataRow("TIGHT_ROPE", 270.0f, 90.0f, true)]
    [DataRow("TIGHT_ROPE", 270.0f, 0.0f, false)]
    [DataRow("SMALLMEDI_ITEM", 270.0f, 90.0f, false)]
    public void ATightRopeLeadsFromEndToEnd_AndItsTriggersFireOnTheWay(string name, float start, float end, bool crosses)
    {
        Doorway level = Doorway.Build();
        level.West.Floor(new RectangleInt2(3, 1, 6, 3), -8192);
        level.East.Floor(new RectangleInt2(1, 1, 3, 3), -8192);
        level.Place(name, level.West, 2, 2, start);
        level.Place(name, level.East, 4, 2, end);
        TriggerInstance secret = level.TriggerFor(level.Item("SMALLMEDI_ITEM", level.West, 1, 1), level.West, 4, 2, TriggerType.TightRope);
        secret.TargetType = TriggerTargetType.Secret;
        secret.Target = new TriggerParameterUshort(1);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(crosses, RoomOf(report, level.East).Reached > 0);
        Assert.AreEqual(crosses, report.Secrets.Single().FiredAt is not null);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TombEngine, 1536, 0, true)]
    [DataRow(TRVersion.Game.TombEngine, 2048, 0, false, DisplayName = "Too high to catch")]
    [DataRow(TRVersion.Game.TombEngine, 1536, 512, false, DisplayName = "A step in the ceiling")]
    [DataRow(TRVersion.Game.TR2, 1536, 0, false, DisplayName = "No monkey swings in this engine")]
    public void AMonkeySwingLeadsOverAPit(TRVersion.Game game, int ceiling, int step, bool crosses)
    {
        Doorway level = Doorway.Build(game: game);
        level.West.Floor(new RectangleInt2(3, 1, 6, 3), -8192).Ceiling(new RectangleInt2(1, 1, 6, 3), ceiling).Flags(new RectangleInt2(2, 2, 6, 2), SectorFlags.Monkey);
        level.West.Ceiling(new RectangleInt2(5, 2, 5, 2), ceiling + step);
        level.East.Floor(new RectangleInt2(1, 1, 3, 3), -8192).Ceiling(new RectangleInt2(1, 1, 6, 3), ceiling).Flags(new RectangleInt2(1, 2, 4, 2), SectorFlags.Monkey);

        if (game == TRVersion.Game.TombEngine)
        {
            TriggerInstance secret = level.TriggerFor(level.Item("SMALLMEDI_ITEM", level.West, 1, 1), level.West, 4, 2, TriggerType.Monkey);
            secret.TargetType = TriggerTargetType.Secret;
            secret.Target = new TriggerParameterUshort(1);
        }

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(crosses, RoomOf(report, level.East).Reached > 0);
        Assert.IsTrue(!crosses || report.Secrets.Single().FiredAt == 0, "The trigger fires while she swings over it.");
    }

    [TestMethod]
    public void AMonkeyTriggerDoesNotFireWhileLaraWalksUnderTheSwing()
    {
        Doorway level = Doorway.Build();
        MoveableInstance door = level.Door();
        level.TriggerFor(door, level.West, 4, 2, TriggerType.Monkey);
        Assert.IsNull(PlayabilityAnalysis.Run(level.Level).Doors.Single().OpenedAt, "There is no swing over the sector.");

        level.West.Ceiling(new RectangleInt2(1, 1, 6, 3), 1536).Flags(new RectangleInt2(4, 2, 4, 2), SectorFlags.Monkey);
        Assert.AreEqual(1, PlayabilityAnalysis.Run(level.Level).Doors.Single().OpenedAt);
    }

    [TestMethod]
    [DataRow("BRIDGE_FLAT", 0.0f, true)]
    [DataRow("CRUMBLING_FLOOR", 0.0f, true)]
    [DataRow("TRAPDOOR1", 0.0f, true)]
    [DataRow("BRIDGE_TILT1", 0.0f, true)]
    [DataRow("SMALLMEDI_ITEM", 0.0f, false)]
    [DataRow("BRIDGE_FLAT", -4096.0f, false)]
    public void AnObjectThatIsAFloorCarriesLaraOverAPit(string name, float height, bool crosses)
    {
        // The only sector to the doorway is a pit that Lara does not jump over, for the walls beside it and the low ceiling above it.
        Doorway level = Pit();
        MoveableInstance floor = level.Item(name, level.West, 4, 2);
        floor.Position = floor.Position with { Y = height };

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(crosses, RoomOf(report, level.East).Reached > 0);
        Assert.AreEqual(0, report.Doors.Count, "A trapdoor is no door of the report.");
    }

    [TestMethod]
    [DataRow(90.0f, 6, true)]
    [DataRow(270.0f, 3, true)]
    [DataRow(270.0f, 6, false)]
    [DataRow(0.0f, 3, false)]
    public void ADrawbridgeLiesOverTheTwoSectorsBeforeItOnceItsTriggerRuns(float rotation, int x, bool crosses)
    {
        Doorway level = Doorway.Build(game: TRVersion.Game.TR2);
        level.West.Ceiling(new RectangleInt2(1, 1, 6, 3), 768).Walls(new RectangleInt2(4, 1, 5, 1)).Walls(new RectangleInt2(4, 3, 5, 3)).Floor(new RectangleInt2(4, 2, 5, 2), -8192);

        MoveableInstance bridge = level.Place("Drawbridge", level.West, x, 2, rotation);
        Assert.AreEqual(0, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached, "It is up until a trigger lets it down.");

        level.TriggerFor(bridge, level.West, 1, 1);
        Assert.AreEqual(crosses, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0);
    }

    [TestMethod]
    [DataRow("TRAPDOOR1", true, 1)]
    [DataRow("TRAPDOOR1", false, null)]
    [DataRow("FLOOR_TRAPDOOR1", false, 0)]
    public void ATrapdoorIsAFloorUntilItOpens_AndThenTheWayDown(string name, bool isTriggered, int? expected)
    {
        Doorway level = Doorway.Build();
        RoomBuilder cellar = level.Builder.AddRoom("Cellar", 3, 3, new VectorInt3(3, -2048, 1), ceiling: 2048);
        level.West.Portal(new RectangleInt2(4, 2, 4, 2), PortalDirection.Floor, cellar.Room);
        level.Builder.Build();

        MoveableInstance trapdoor = level.Item(name, level.West, 4, 2);

        if (isTriggered)
            level.TriggerFor(trapdoor, level.West, 2, 2);

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(expected, report.Reached.TryGetValue(new RoomCell(cellar.Room, 1, 1), out int at) ? at : null);
        Assert.IsTrue(report.Reached.Keys.Any(static place => place.Deck is not null), "She walks over it as well.");
    }

    [TestMethod]
    public void WhatLiesOnABridgeIsReachedThere_AndATriggerUnderItFiresFromAbove()
    {
        Doorway level = Pit();
        MoveableInstance bridge = level.Item("BRIDGE_FLAT", level.West, 4, 2);
        MoveableInstance above = level.Item("SMALLMEDI_ITEM", level.West, 4, 2);
        MoveableInstance below = level.Item("SMALLMEDI_ITEM", level.West, 4, 2);
        below.Position = below.Position with { Y = -8192.0f };
        level.West.Add(new TriggerInstance(new RectangleInt2(4, 2, 4, 2)) { TargetType = TriggerTargetType.Secret, Target = new TriggerParameterUshort(1), Timer = new TriggerParameterUshort(0) });

        PlayabilityReport report = PlayabilityAnalysis.Run(level.Level);

        Assert.AreEqual(0, report.Items.Single(reach => reach.Item == above).ReachedAt);
        Assert.IsNull(report.Items.Single(reach => reach.Item == below).ReachedAt);
        Assert.AreEqual(0, report.Secrets.Single().FiredAt);
        Assert.IsNotNull(bridge.Room);
    }

    [TestMethod]
    public void ABridgeLiesOverTheSectorsUnderItsBox()
    {
        Doorway level = Pit(length: 2);
        MoveableInstance bridge = level.Item("BRIDGE_FLAT", level.West, 4, 2);
        Assert.AreEqual(0, RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached);

        // Two sectors long on Z, turned to lie along X: from the middle of its sector toward +X.
        WadMoveable moveable = level.Level.Settings.WadTryGetMoveable(bridge.WadObjectId);
        moveable.Animations.Add(new WadAnimation { KeyFrames = { new WadKeyFrame { BoundingBox = new BoundingBox(new Vector3(-512.0f, -64.0f, -512.0f), new Vector3(512.0f, 0.0f, 1536.0f)) } } });
        bridge.RotationY = 90.0f;

        Assert.IsTrue(RoomOf(PlayabilityAnalysis.Run(level.Level), level.East).Reached > 0);
    }

    // The two rooms, with a deep pit across the west one from sector 4 on, between walls and under a ceiling so low that Lara does not jump over it and only crawls on a bridge.
    private static Doorway Pit(int length = 1)
    {
        Doorway level = Doorway.Build();
        level.West.Ceiling(new RectangleInt2(4, 1, 3 + length, 3), 512).Walls(new RectangleInt2(4, 1, 3 + length, 1)).Walls(new RectangleInt2(4, 3, 3 + length, 3)).Floor(new RectangleInt2(4, 2, 3 + length, 2), -8192);
        return level;
    }

    // The action that activates an object with a timer.
    private static TriggerInstance NgAction(RoomBuilder room, int x, int z, MoveableInstance target)
    {
        return room.Add(new TriggerInstance(new RectangleInt2(x, z, x, z))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = target,
            Timer = new TriggerParameterUshort(43),
            Extra = new TriggerParameterUshort(0)
        });
    }

    private static TriggerInstance Trigger(Doorway level, MoveableInstance target)
        => level.Level.ExistingRooms.SelectMany(static room => room.Triggers).Single(trigger => trigger.Target == target);

    private static uint MoveableId(TRVersion.Game game, string name)
    {
        uint? id = TrCatalog.GetItemIndex(game, name, out bool isMoveable);
        Assert.IsTrue(id.HasValue && isMoveable, name + " is a moveable of the catalog of " + game + ".");

        return id.Value;
    }

    private static RoomReach RoomOf(PlayabilityReport report, RoomBuilder room)
        => report.Rooms.Single(reach => reach.Room == room.Room);

    private sealed class Doorway
    {
        private Doorway(LevelBuilder builder, RoomBuilder west, RoomBuilder east)
        {
            Builder = builder;
            West = west;
            East = east;
        }

        public LevelBuilder Builder { get; }

        public Level Level
            => Builder.Level;

        public RoomBuilder West { get; }

        public RoomBuilder East { get; }

        // One room of a level, for the levels without a doorway.
        public static Doorway Around(LevelBuilder builder, RoomBuilder room)
            => new(builder, room, room);

        public static Doorway Build(bool placeLara = true, TRVersion.Game game = TRVersion.Game.TombEngine)
        {
            NgCatalogLoader.EnsureLoaded();

            var builder = new LevelBuilder(game);
            RoomBuilder west = builder.AddRoom("West", 8, 5);
            RoomBuilder east = builder.AddRoom("East", 8, 5, new VectorInt3(6, 0, 0));
            west.Portal(new RectangleInt2(7, 2, 7, 2), PortalDirection.WallPositiveX, east.Room);

            var level = new Doorway(builder, west, east);

            if (placeLara)
                level.Place("LARA", west, 2, 2);

            builder.Build();
            return level;
        }

        public MoveableInstance Door()
            => Place("DOOR_TYPE1", West, 6, 2, 270.0f);

        public MoveableInstance Item(string name, RoomBuilder room, int x, int z)
            => Place(name, room, x, z);

        public MoveableInstance Place(string name, RoomBuilder room, int x, int z, float rotation = 0.0f, bool inWads = true)
            => Place(new WadMoveableId(MoveableId(Level.Settings.GameVersion, name)), room, x, z, rotation, inWads);

        public MoveableInstance Place(WadMoveableId id, RoomBuilder room, int x, int z, float rotation = 0.0f, bool inWads = true)
        {
            if (inWads)
                InMemoryWad.AddMoveable(Level.Settings, id);

            return room.Add(new MoveableInstance
            {
                WadObjectId = id,
                Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, 0.0f, (z + 0.5f) * Level.SectorSizeUnit),
                RotationY = rotation
            });
        }

        public TriggerInstance TriggerFor(ObjectInstance target, RoomBuilder room, int x, int z, TriggerType type = TriggerType.Trigger)
            => room.Add(new TriggerInstance(new RectangleInt2(x, z, x, z)) { TriggerType = type, TargetType = TriggerTargetType.Object, Target = (ITriggerParameter)target, Timer = new TriggerParameterUshort(0) });

        // A switch on a sector: the switch trigger names the switch, and a plain trigger on the same sector names the door.
        public MoveableInstance SwitchFor(MoveableInstance door, RoomBuilder room, int x, int z)
        {
            MoveableInstance device = Place("SWITCH_TYPE1", room, x, z);
            TriggerFor(device, room, x, z, TriggerType.Switch);
            TriggerFor(door, room, x, z);
            return device;
        }

        // A hole on a sector: the key trigger names the hole, and a plain trigger on the same sector names the door.
        public MoveableInstance KeyHoleFor(MoveableInstance door, string hole, RoomBuilder room, int x, int z)
        {
            MoveableInstance device = Place(hole, room, x, z);
            TriggerFor(device, room, x, z, TriggerType.Key);
            TriggerFor(door, room, x, z);
            return device;
        }
    }
}
