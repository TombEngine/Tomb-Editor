using System.Numerics;
using System.Runtime.CompilerServices;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.Tests.Undo;

/// <summary>
/// A delete that also removes triggers that point at what is deleted says so: a confirmation adds the count to its question, and a delete that does
/// not ask logs the count and shows it as an information message.
/// </summary>
[TestClass]
[DoNotParallelize]
public class DeletionNoticeTests
{
    private const ushort StaticTimerEffect = 160;
    private const ushort RoomTimerEffect = 176;

    [TestMethod]
    public void TheQuestionAddsNothingForNoTrigger()
    {
        Assert.AreEqual(string.Empty, DeletionNotice.DescribeAhead(0, inOtherRooms: false));
        Assert.AreEqual(string.Empty, DeletionNotice.DescribeAhead(0, inOtherRooms: true));
        Assert.AreEqual(string.Empty, DeletionNotice.DescribeDone(0, inOtherRooms: true));
    }

    [TestMethod]
    public void TheQuestionNamesTheCountOfTheTriggersOfAnObjectDelete()
    {
        Assert.AreEqual("This also removes 1 trigger that points at it.", DeletionNotice.DescribeAhead(1, inOtherRooms: false));
        Assert.AreEqual("This also removes 2 triggers that point at it.", DeletionNotice.DescribeAhead(2, inOtherRooms: false));
    }

    [TestMethod]
    public void TheQuestionNamesTheCountOfTheTriggersOfARoomDelete()
    {
        Assert.AreEqual("This also removes 1 trigger in another room that points at it.", DeletionNotice.DescribeAhead(1, inOtherRooms: true));
        Assert.AreEqual("This also removes 2 triggers in other rooms that point at it.", DeletionNotice.DescribeAhead(2, inOtherRooms: true));
    }

    [TestMethod]
    public void TheQuestionSpeaksOfThemWhenSeveralThingsAreDeleted()
    {
        Assert.AreEqual("This also removes 1 trigger that points at them.", DeletionNotice.DescribeAhead(1, inOtherRooms: false, deleted: 2));
        Assert.AreEqual("This also removes 2 triggers in other rooms that point at them.", DeletionNotice.DescribeAhead(2, inOtherRooms: true, deleted: 3));
        Assert.AreEqual("The delete also removed 2 triggers that pointed at them.", DeletionNotice.DescribeDone(2, inOtherRooms: false, deleted: 2));
    }

    [TestMethod]
    public void TheQuestionOfADeleteGetsTheCountOnANewLine()
    {
        Assert.AreEqual("Delete it?", DeletionNotice.WithNotice("Delete it?", 0, inOtherRooms: false));
        Assert.AreEqual("Delete it?\nThis also removes 1 trigger that points at it.", DeletionNotice.WithNotice("Delete it?", 1, inOtherRooms: false));
        Assert.AreEqual("Delete the flip room?\nThis also removes 2 triggers in other rooms that point at it.", DeletionNotice.WithNotice("Delete the flip room?", 2, inOtherRooms: true));
    }

    [TestMethod]
    public void TheCountOfAFlipRoomDeleteCountsTheTriggersThatHoldTheFlipRoom()
    {
        using var scenario = new RoomStructureScenario();
        var flip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1);

        AddTrigger(scenario.Room3, RoomTimerTrigger(flip, new RectangleInt2(6, 6, 6, 6)));

        Assert.AreEqual(1, DeletionNotice.CountForRooms(scenario.Level, [flip]));
    }

    [TestMethod]
    public void TheCountOfTheSearchWindowDeleteCountsATriggerOnceWhenItHoldsAnObjectAndARoom()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);

        AddTrigger(scenario.Room3, new TriggerInstance(new RectangleInt2(6, 6, 6, 6))
        {
            TargetType = TriggerTargetType.FlipEffect,
            Target = new TriggerParameterUshort(StaticTimerEffect),
            Timer = mesh,
            Extra = scenario.Room2
        });

        Assert.AreEqual(1, DeletionNotice.Count(scenario.Level, [mesh], [scenario.Room2]));
    }

    [TestMethod]
    public void TheWordingCountsOnlyTheObjectsThatATriggerCanPointAt()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var trigger = AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        Assert.AreEqual(2, DeletionNotice.CountPointable([mesh, new ObjectGroup([mesh, scenario.Light])]));
        Assert.AreEqual(1, DeletionNotice.CountPointable([mesh, trigger, scenario.Room0.Portals.Single()]), "A selected trigger or portal is not something a trigger points at.");
    }

    [TestMethod]
    public void TheQuestionOfTheDeleteOfAllObjectsCountsTheTriggersOfTheSameRoomToo()
    {
        using var scenario = new RoomStructureScenario();

        // Room 1 holds the camera and a trigger that targets it, and three triggers of other rooms target the camera as well (see the scenario).
        string before = DeletionNotice.DeleteAllObjectsQuestion(scenario.Level, [scenario.Room1]);
        var mesh = AddStatic(scenario);

        AddTrigger(scenario.Room1, StaticTimerTrigger(mesh, new RectangleInt2(2, 2, 2, 2)));
        AddTrigger(scenario.Room3, StaticExtraTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        string after = DeletionNotice.DeleteAllObjectsQuestion(scenario.Level, [scenario.Room1]);

        StringAssert.EndsWith(before, "This also removes 3 triggers that point at it.");
        StringAssert.EndsWith(after, "This also removes 5 triggers that point at them.");
    }

    [TestMethod]
    public void TheQuestionOfTheDeleteOfMissingObjectsCountsTheTriggersThatGoWithThem()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);

        AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        StringAssert.EndsWith(DeletionNotice.DeleteMissingObjectsQuestion(scenario.Level, [mesh]), "This also removes 1 trigger that points at it.");
        Assert.IsFalse(DeletionNotice.DeleteMissingObjectsQuestion(scenario.Level, []).Contains("This also removes", StringComparison.Ordinal));
    }

    [TestMethod]
    public void TheQuestionOfTheFlipRoomDeleteCountsTheTriggersOfOtherRooms()
    {
        using var scenario = new RoomStructureScenario();
        var flip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1);

        AddTrigger(scenario.Room3, RoomTimerTrigger(flip, new RectangleInt2(6, 6, 6, 6)));

        StringAssert.EndsWith(DeletionNotice.FlipRoomQuestion(scenario.Level, scenario.Room1), "This also removes 1 trigger in another room that points at it.");
    }

    [TestMethod]
    public void TheQuestionOfTheSearchWindowDeleteCountsTheTriggersFromTheLocalizedTexts()
    {
        using var scope = new DialogServiceScope();

        // The language of the suite is loaded once per process by whoever needs it first; this test needs it whichever test ran before.
        Assert.IsTrue(AppLocalization.Instance.LanguageTag is not null || AppLocalization.Instance.LoadLanguage("EN"));

        var texts = new LocalizationService().WithKeysFor((SearchWindowViewModel)RuntimeHelpers.GetUninitializedObject(typeof(SearchWindowViewModel)));

        Assert.AreEqual("Question", SearchWindowViewModel.BuildDeleteQuestion(texts, "Question", 0, 1));
        Assert.AreEqual("Question\nThis also removes 1 trigger that points at it.", SearchWindowViewModel.BuildDeleteQuestion(texts, "Question", 1, 1));
        Assert.AreEqual("Question\nThis also removes 3 triggers that point at them.", SearchWindowViewModel.BuildDeleteQuestion(texts, "Question", 3, 2));
    }

    [TestMethod]
    public void ADeleteThatTheCallerAnnouncedItselfShowsNoSecondMessage()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var events = new EditorEventLog();

        AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        scenario.Editor.EditorEventRaised += events.Add;

        // What the search window does after its own question named the count.
        scenario.Editor.Service<ObjectDeletion>().Delete([mesh], recordUndo: false, announceTriggers: false);
        scenario.Editor.Service<RoomDeletion>().Delete([scenario.Room2], announceTriggers: false);

        Assert.AreEqual(0, events.OfType<Editor.MessageEvent>().Count());
    }

    [TestMethod]
    public void TheCountOfAnObjectDeleteLeavesOutTheSelectedTriggers()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var byTimer = AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        AddTrigger(scenario.Room3, StaticExtraTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        Assert.AreEqual(2, DeletionNotice.CountForObjects(scenario.Level, [mesh]));
        Assert.AreEqual(2, DeletionNotice.CountForObjects(scenario.Level, [new ObjectGroup([mesh])]));
        Assert.AreEqual(1, DeletionNotice.CountForObjects(scenario.Level, [mesh, byTimer]));
        Assert.AreEqual(0, DeletionNotice.CountForObjects(scenario.Level, [byTimer]));
    }

    [TestMethod]
    public void TheCountOfARoomDeleteCountsOnlyTheTriggersOfOtherRooms()
    {
        using var scenario = new RoomStructureScenario();

        // Two triggers in other rooms (one holds the room, one targets an object in it), and one trigger inside the room.
        AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        AddTrigger(scenario.Room0, new TriggerInstance(new RectangleInt2(6, 6, 6, 6)) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera });
        AddTrigger(scenario.Room2, RoomTimerTrigger(scenario.Room2, new RectangleInt2(5, 5, 5, 5)));

        Assert.AreEqual(2, DeletionNotice.CountForRooms(scenario.Level, [scenario.Room2]));
        Assert.AreEqual(0, DeletionNotice.CountForRooms(scenario.Level, [scenario.Room3]));
    }

    [TestMethod]
    public void ADeleteWithoutAnOwnerShowsAnInformationMessageWithTheCount()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var events = new EditorEventLog();

        AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        AddTrigger(scenario.Room3, StaticExtraTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        scenario.Editor.EditorEventRaised += events.Add;

        scenario.Editor.Service<ObjectDeletion>().Delete([mesh]);

        var message = events.OfType<Editor.MessageEvent>().Single();

        Assert.AreEqual(PopupType.Info, message.Type);
        Assert.AreEqual(DeletionNotice.DescribeDone(2, inOtherRooms: false), message.Message);
        StringAssert.Contains(message.Message, "2 triggers");
    }

    [TestMethod]
    public void ADeleteWithoutATriggerShowsNoMessage()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var events = new EditorEventLog();

        scenario.Editor.EditorEventRaised += events.Add;

        scenario.Editor.Service<ObjectDeletion>().Delete([mesh]);

        Assert.AreEqual(0, events.OfType<Editor.MessageEvent>().Count());
    }

    [TestMethod]
    public void ADeleteOfTheObjectAndItsTriggerShowsNoMessage()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var trigger = AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        var events = new EditorEventLog();

        scenario.Editor.EditorEventRaised += events.Add;

        scenario.Editor.Service<ObjectDeletion>().Delete([mesh, trigger]);

        Assert.AreEqual(0, events.OfType<Editor.MessageEvent>().Count(), "The selected trigger is not news to the user.");
    }

    [TestMethod]
    public void ARoomDeleteWithoutAnOwnerShowsAnInformationMessageWithTheCount()
    {
        using var scenario = new RoomStructureScenario();
        var events = new EditorEventLog();

        AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        scenario.Editor.EditorEventRaised += events.Add;

        scenario.Editor.Service<RoomDeletion>().Delete([scenario.Room2]);

        var message = events.OfType<Editor.MessageEvent>().Single();

        Assert.AreEqual(PopupType.Info, message.Type);
        Assert.AreEqual(DeletionNotice.DescribeDone(1, inOtherRooms: true), message.Message);
    }

    [TestMethod]
    public void ARoomDeleteWithoutATriggerShowsNoMessage()
    {
        using var scenario = new RoomStructureScenario();
        var events = new EditorEventLog();

        scenario.Editor.EditorEventRaised += events.Add;

        scenario.Editor.Service<RoomDeletion>().Delete([scenario.Room2]);

        Assert.AreEqual(0, events.OfType<Editor.MessageEvent>().Count());
    }

    private static StaticInstance AddStatic(RoomStructureScenario scenario)
    {
        var mesh = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(6144.0f, 0.0f, 6144.0f) };

        scenario.Room1.AddObject(scenario.Level, mesh);
        mesh.ScriptId = 11;
        return mesh;
    }

    private static TriggerInstance AddTrigger(Room room, TriggerInstance trigger)
    {
        room.AddObject(room.Level, trigger);
        return trigger;
    }

    private static TriggerInstance StaticTimerTrigger(StaticInstance mesh, RectangleInt2 area)
        => new(area) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(StaticTimerEffect), Timer = mesh };

    private static TriggerInstance StaticExtraTrigger(StaticInstance mesh, RectangleInt2 area)
        => new(area) { TargetType = TriggerTargetType.ActionNg, Target = new TriggerParameterUshort(3), Timer = new TriggerParameterUshort(1), Extra = mesh };

    private static TriggerInstance RoomTimerTrigger(Room room, RectangleInt2 area)
        => new(area) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(RoomTimerEffect), Timer = room };
}
