using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;

namespace TombLib.Tests.LevelData.Analysis.Playability;

// The pickups that Lara does not need: a note tells them, and only where nothing may bring her to them or them to her.
public partial class PlayabilityAnalysisTests
{
    private const string PickupNote = "Playability.PickupNotReached";

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "Small medipack", "Shotgun ammo")]
    [DataRow(TRVersion.Game.TR2, "Large medipack", "Flares (opening box)")]
    [DataRow(TRVersion.Game.TR3, "Uzis (pickup)", "Harpoons (pickup)")]
    [DataRow(TRVersion.Game.TR4, "SMALLMEDI_ITEM", "CROSSBOW_ITEM")]
    [DataRow(TRVersion.Game.TR5, "HK ammo", "Revolver")]
    [DataRow(TRVersion.Game.TombEngine, "SMALLMEDI_ITEM", "FLARE_INV_ITEM")]
    public void PickupsThatLaraDoesNotGetTo_AreOneNoteForTheRoom(TRVersion.Game game, string first, string second)
    {
        Doorway level = Doorway.Build(game: game);
        MoveableInstance[] missed = [PickupOutOfReach(level, first), level.Item(second, level.West, 2, 1), level.Item(second, level.West, 2, 1)];
        level.Item(first, level.West, 3, 3);
        level.Builder.Build();

        LevelFinding note = new PlayabilityCheck().Run(level.Level).Single();

        Assert.AreEqual((PickupNote, LevelFindingSeverity.Information, level.West.Room), (note.Id, note.Severity, note.Room));
        Assert.AreEqual(new VectorInt2(2, 1), note.Sector);
        CollectionAssert.AreEqual(missed, note.Places.Select(static place => place.Object).ToArray());
        StringAssert.Contains(note.Message.ToString(), $"3 pickups of the room from her start: {first}, {second}.");

        foreach (MoveableInstance pickup in missed.Skip(1))
            level.West.Room.RemoveObject(level.Level, pickup);

        note = new PlayabilityCheck().Run(level.Level).Single();
        Assert.AreEqual(PickupNote, note.Id, "The same message, so it is ignored with the other one.");
        Assert.AreEqual(0, note.Places.Count);
        StringAssert.Contains(note.Message.ToString(), first);
    }

    [TestMethod]
    [DataRow("alone", true)]
    [DataRow("pickup trigger", true, DisplayName = "A trigger that waits for it does not bring it")]
    [DataRow("enemy beside", true, DisplayName = "An enemy carries only what lies where it stands")]
    [DataRow("enemy", false)]
    [DataRow("container", false)]
    [DataRow("container beside", false)]
    [DataRow("trigger", false)]
    [DataRow("hidden", false)]
    [DataRow("no wad", false)]
    [DataRow("secret", false, DisplayName = "The secret has its own message")]
    [DataRow("edge", false, DisplayName = "Lara may reach it from the next sector")]
    [DataRow("pushable", false, DisplayName = "What the check cannot judge may be the way")]
    public void APickupThatMayComeToLara_IsNotTold(string how, bool isTold)
    {
        Doorway level = Doorway.Build();
        MoveableInstance pickup = PickupOutOfReach(level, "SMALLMEDI_ITEM", inWads: how != "no wad");

        switch (how)
        {
            case "pickup trigger":
                level.TriggerFor(pickup, level.West, 2, 1, TriggerType.Pickup);
                break;

            case "trigger":
                level.TriggerFor(pickup, level.West, 2, 2);
                break;

            case "enemy" or "enemy beside":
                level.Item("SKELETON", level.West, how == "enemy" ? 2 : 3, 1);
                break;

            case "container" or "container beside":
                level.Item("SEARCH_OBJECT1", level.West, how == "container" ? 2 : 3, 1);
                break;

            case "hidden":
                pickup.Invisible = true;
                break;

            case "secret":
                FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.Secret, 0, AllBits);
                break;

            case "edge":
                pickup.Position += new Vector3(400.0f, 512.0f, 0.0f);
                break;

            case "pushable":
                level.Item("PUSHABLE_OBJECT1", level.West, 4, 3);
                break;
        }

        level.Builder.Build();
        LevelFinding[] findings = [.. new PlayabilityCheck().Run(level.Level)];

        Assert.AreEqual(isTold, findings.Any(static finding => finding.Id == PickupNote));
        Assert.IsFalse(findings.Any(static finding => finding.Id == "Playability.LeftOut"), "The second run is not made for pickups.");
    }

    [TestMethod]
    public void APickupThatAScriptNames_IsNotTold()
    {
        Doorway level = Doorway.Build();
        PickupOutOfReach(level, "SMALLMEDI_ITEM").LuaName = "medipack_1";
        level.Builder.Build();

        WithScript(level, "GetMoveableByName(\"medipack_1\"):SetPosition(place)", () => Assert.AreEqual(0, new PlayabilityCheck().Run(level.Level).Count()));
        WithScript(level, "GetMoveableByName(\"another\"):Enable()", () => Assert.AreEqual(PickupNote, new PlayabilityCheck().Run(level.Level).Single().Id));
    }

    // Beside a warning the second run is made anyway, and it knows which pickups the unsure ways lead to.
    [TestMethod]
    [DataRow(null, true, true)]
    [DataRow("PUSHABLE_OBJECT1", false, false)]
    public void BesideAWarning_TheSecondRunDecidesForThePickupsToo(string? unsure, bool tellsFinish, bool tellsPickup)
    {
        Doorway level = Doorway.Build();
        PickupOutOfReach(level, "SMALLMEDI_ITEM");
        FlipTrigger(level, 2, 1, TriggerType.Trigger, TriggerTargetType.FinishLevel, 0, AllBits);

        if (unsure is not null)
            level.Item(unsure, level.West, 4, 3);

        level.Builder.Build();
        string[] ids = [.. new PlayabilityCheck().Run(level.Level).Select(static finding => finding.Id!)];

        Assert.AreEqual(tellsFinish, ids.Contains("Playability.FinishNotReached"), string.Join(", ", ids));
        Assert.AreEqual(tellsPickup, ids.Contains(PickupNote), string.Join(", ", ids));
    }

    [TestMethod]
    public void WhenThePlayStopsAtItsLimit_NoPickupIsTold()
    {
        Doorway level = Doorway.Build();
        PickupOutOfReach(level, "SMALLMEDI_ITEM");
        level.Builder.Build();

        Assert.IsFalse(new PlayabilityCheck { MaxPlaces = 3 }.Run(level.Level).Any(static finding => finding.Id == PickupNote));
    }

    [TestMethod]
    public void APickupBehindAWallThatAFlipMapTakesAway_IsNotTold()
    {
        Doorway level = Doorway.Build();
        level.Item("SMALLMEDI_ITEM", level.East, 4, 1);
        FlipAwayTheWall(level);
        Assert.IsTrue(new PlayabilityCheck().Run(level.Level).Any(static finding => finding.Id == PickupNote));

        FlipTrigger(level, 2, 3, TriggerType.Trigger, TriggerTargetType.FlipMap, 3, AllBits);
        Assert.IsFalse(new PlayabilityCheck().Run(level.Level).Any(static finding => finding.Id == PickupNote));
    }

    private static MoveableInstance PickupOutOfReach(Doorway level, string name, bool inWads = true)
    {
        PutOutOfReach(level, "pen");

        return level.Place(name, level.West, 2, 1, inWads: inWads);
    }
}
