using System.Numerics;
using TombEditor.Commands;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Undo;

/// <summary>
/// A trigger that holds an object or a room in its timer or extra (a flip effect that works on one static mesh or one room) goes with that
/// object or room, like a trigger that targets it, and the undo of the delete puts it back where it was, with the same parameters.
/// </summary>
[TestClass]
[DoNotParallelize]
public class TriggerReferenceUndoTests
{
    // The flip effects whose timer is a static mesh ("Shatter static") and a room ("Stop all rotations of moveables in room").
    private const ushort StaticTimerEffect = 160;
    private const ushort RoomTimerEffect = 176;

    [TestMethod]
    public void DeletedObjectComesBackWithTheTriggersThatPointAtItThroughTimerAndExtraInEveryRoom()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var byTimer = AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        var byExtra = AddTrigger(scenario.Room3, StaticExtraTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        var byBoth = AddTrigger(scenario.Room1, new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Object, Target = mesh, Timer = mesh, Extra = mesh });

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([mesh]));

        // After the last redo the object and the three triggers are gone.
        Assert.IsNull(mesh.Room);
        Assert.IsNull(byTimer.Room, "The trigger whose timer is the object stays behind.");
        Assert.IsNull(byExtra.Room, "The trigger whose extra is the object stays behind.");
        Assert.IsNull(byBoth.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room0, byTimer.Room);
        Assert.AreSame(mesh, byTimer.Timer);
        Assert.AreSame(scenario.Room3, byExtra.Room);
        Assert.AreSame(mesh, byExtra.Extra);
        Assert.AreSame(scenario.Room1, byBoth.Room);
        Assert.AreEqual(1, scenario.Room1.Sectors[2, 2].Triggers.Count(trigger => trigger == byBoth), "A trigger that holds the object three times comes back once.");
    }

    [TestMethod]
    public void TriggersThatPointAtTheObjectThroughTheTimerComeBackAtTheirPlaceInTheTriggerListOfASector()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var area = new RectangleInt2(8, 8, 11, 10);
        var first = AddTrigger(scenario.Room1, new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera });
        var middle = AddTrigger(scenario.Room1, StaticTimerTrigger(mesh, area));
        var last = AddTrigger(scenario.Room1, new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera });

        scenario.Editor.UndoManager.ClearAll();

        var order = scenario.Room1.Sectors[9, 9].Triggers.ToArray();

        CollectionAssert.AreEqual(new[] { scenario.TriggerInRoom1, first, middle, last }, order);

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([mesh]));
        Assert.IsNull(middle.Room);
        CollectionAssert.AreEqual(new[] { scenario.TriggerInRoom1, first, last }, scenario.Room1.Sectors[9, 9].Triggers);

        scenario.Editor.UndoManager.Undo();

        CollectionAssert.AreEqual(order, scenario.Room1.Sectors[9, 9].Triggers);
    }

    [TestMethod]
    public void SeveralDeletedObjectsComeBackWithTheTriggersThatHoldThemInOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var camera = scenario.Camera;
        var both = AddTrigger(scenario.Room3, new TriggerInstance(new RectangleInt2(6, 6, 6, 6))
        {
            TargetType = TriggerTargetType.FlipEffect,
            Target = new TriggerParameterUshort(StaticTimerEffect),
            Timer = mesh,
            Extra = camera
        });
        var byTimer = AddTrigger(scenario.Room0, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([mesh, camera]));

        Assert.IsNull(both.Room);
        Assert.IsNull(byTimer.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room3, both.Room);
        Assert.AreSame(mesh, both.Timer);
        Assert.AreSame(camera, both.Extra);
        Assert.AreEqual(1, scenario.Room3.Sectors[6, 6].Triggers.Count(trigger => trigger == both));
        Assert.AreSame(scenario.Room0, byTimer.Room);
    }

    // A pin: the selection holds the trigger as well, so the trigger is deleted with or without the fix; the test guards that it comes back once.
    [TestMethod]
    public void ObjectAndTheTriggerThatHoldsItInTheTimerComeBackOnceWhateverTheOrderOfTheSelection()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var trigger = AddTrigger(scenario.Room3, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.UndoManager.ClearAll();

        // The object first: deleting it removes the trigger, so the trigger is gone before the delete loop reaches it.
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([mesh, trigger]));

        Assert.IsNull(trigger.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(1, scenario.Room3.Sectors[6, 6].Triggers.Count(candidate => candidate == trigger));
    }

    [TestMethod]
    public void PortalAndObjectComeBackTogetherWithTheTriggerThatHoldsTheObject()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var trigger = AddTrigger(scenario.Room3, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        var portal = scenario.Room0.Portals.Single();

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([portal, mesh]));

        Assert.IsNull(portal.Room);
        Assert.IsNull(trigger.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room3, trigger.Room);
        Assert.AreSame(mesh, trigger.Timer);
    }

    [TestMethod]
    public void RedoIsRefusedWhenATriggerWithoutUndoHoldsTheObjectInItsTimer()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var messages = new List<string>();

        scenario.Editor.UndoManager.ClearAll();
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([mesh]);
        scenario.Editor.UndoManager.Undo();

        // An edit that skips the undo stack adds a trigger for the restored object.
        var late = AddTrigger(scenario.Room1, StaticTimerTrigger(mesh, new RectangleInt2(12, 12, 12, 12)));
        var before = scenario.Fingerprint;

        scenario.Editor.UndoManager.Redo();

        Assert.AreEqual(before, scenario.Fingerprint, "The refused redo changed the level.");
        Assert.AreSame(scenario.Room1, mesh.Room);
        Assert.AreSame(scenario.Room1, late.Room);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void RedoIsRefusedWhenATriggerWithoutUndoHoldsTheObjectInItsExtra()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var messages = new List<string>();

        scenario.Editor.UndoManager.ClearAll();
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([mesh]);
        scenario.Editor.UndoManager.Undo();

        var late = AddTrigger(scenario.Room1, StaticExtraTrigger(mesh, new RectangleInt2(12, 12, 12, 12)));

        scenario.Editor.UndoManager.Redo();

        Assert.AreSame(scenario.Room1, mesh.Room);
        Assert.AreSame(scenario.Room1, late.Room);
        Assert.AreEqual(1, messages.Count);
    }

    [TestMethod]
    public void DeletedRoomComesBackWithTheTriggersOfOtherRoomsThatHoldItInTheTimerAndTheExtra()
    {
        using var scenario = new RoomStructureScenario();
        var byTimer = AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        var byExtra = AddTrigger(scenario.Room0, new TriggerInstance(new RectangleInt2(6, 6, 6, 6))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = new TriggerParameterUshort(3),
            Timer = new TriggerParameterUshort(1),
            Extra = scenario.Room2
        });
        var unrelated = AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room1, new RectangleInt2(7, 7, 7, 7)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomDeletion>().Delete([scenario.Room2]));

        Assert.IsNull(byTimer.Room, "The trigger whose timer is the deleted room stays behind.");
        Assert.IsNull(byExtra.Room, "The trigger whose extra is the deleted room stays behind.");
        Assert.AreSame(scenario.Room3, unrelated.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room3, byTimer.Room);
        Assert.AreSame(scenario.Room2, byTimer.Timer);
        Assert.AreSame(scenario.Room0, byExtra.Room);
        Assert.AreSame(scenario.Room2, byExtra.Extra);
    }

    [TestMethod]
    public void DeletedFlipRoomComesBackWithTheTriggerThatHoldsItInTheTimer()
    {
        using var scenario = new RoomStructureScenario();
        var flip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1);
        var trigger = AddTrigger(scenario.Room3, RoomTimerTrigger(flip, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<FlipRooms>().Delete(scenario.Room1));

        Assert.IsNull(trigger.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room3, trigger.Room);
        Assert.AreSame(flip, trigger.Timer);
    }

    [TestMethod]
    public void MergedRoomKeepsTheTriggersThatPointAtItByRemappingThemToTheKeptRoom()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var byTimer = AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        var byTarget = AddTrigger(scenario.Room0, new TriggerInstance(new RectangleInt2(6, 6, 6, 6)) { TargetType = TriggerTargetType.FlipMap, Target = scenario.Room2 });
        var byExtra = AddTrigger(scenario.Room0, new TriggerInstance(new RectangleInt2(7, 7, 7, 7))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = new TriggerParameterUshort(3),
            Timer = new TriggerParameterUshort(1),
            Extra = scenario.Room2
        });
        var inside = AddTrigger(scenario.Room2, RoomTimerTrigger(scenario.Room2, new RectangleInt2(5, 5, 5, 5)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomStructureCommands>().Merge([scenario.Room1, scenario.Room2], null));

        // After the last redo the rooms are merged: nothing is deleted, and nothing points at the merged room any more.
        Assert.IsNull(scenario.Level.Rooms[2]);
        Assert.AreSame(scenario.Room3, byTimer.Room, "The trigger whose timer is the merged room was deleted with it.");
        Assert.AreSame(scenario.Room1, byTimer.Timer);
        Assert.AreSame(scenario.Room0, byTarget.Room);
        Assert.AreSame(scenario.Room1, byTarget.Target);
        Assert.AreSame(scenario.Room0, byExtra.Room);
        Assert.AreSame(scenario.Room1, byExtra.Extra);
        Assert.IsTrue(scenario.Room1.Triggers.Any(trigger => ReferenceEquals(trigger.Timer, scenario.Room1)), "The trigger inside the merged room that held the room is gone.");
        Assert.IsFalse(scenario.Level.ExistingRooms.SelectMany(room => room.Triggers).Any(trigger => trigger.IsPointingTo(scenario.Room2)));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room2, byTimer.Timer);
        Assert.AreSame(scenario.Room2, byTarget.Target);
        Assert.AreSame(scenario.Room2, byExtra.Extra);
        Assert.AreSame(scenario.Room2, inside.Room);
        Assert.AreSame(scenario.Room2, inside.Timer);
    }

    [TestMethod]
    public void MergedFlipRoomKeepsTheTriggersThatPointAtItByRemappingThemToTheKeptFlipRoom()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var keptFlip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1, 1);
        var mergedFlip = scenario.AddFlipRoomWithoutTriggers(scenario.Room2, 2);
        var byFlip = AddTrigger(scenario.Room3, RoomTimerTrigger(mergedFlip, new RectangleInt2(6, 6, 6, 6)));
        var byBase = AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(7, 7, 7, 7)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomStructureCommands>().Merge([scenario.Room1, scenario.Room2], null));

        Assert.AreSame(scenario.Room3, byFlip.Room);
        Assert.AreSame(keptFlip, byFlip.Timer, "The trigger that held the merged flip room must hold the kept flip room.");
        Assert.AreSame(scenario.Room3, byBase.Room);
        Assert.AreSame(scenario.Room1, byBase.Timer);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(mergedFlip, byFlip.Timer);
        Assert.AreSame(scenario.Room2, byBase.Timer);
    }

    [TestMethod]
    public void UndoIsRefusedWhenTheRestoredTriggerWouldPointAtAnObjectThatIsGone()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var trigger = AddTrigger(scenario.Room3, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));
        var messages = new List<string>();

        scenario.Editor.UndoManager.ClearAll();
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([trigger]);

        // An edit that has no undo step removes the object that the deleted trigger holds.
        scenario.Editor.Service<ObjectDeletion>().Delete([mesh], recordUndo: false);
        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(trigger.Room, "The undo brought back a trigger that points at an object that is gone.");
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void UndoIsRefusedWhenTheRestoredTriggerWouldPointAtARoomThatIsGone()
    {
        using var scenario = new RoomStructureScenario();
        var trigger = AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        var messages = new List<string>();

        scenario.Editor.UndoManager.ClearAll();
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([trigger]);
        scenario.Level.DeleteRoom(scenario.Room2);
        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(trigger.Room, "The undo brought back a trigger that points at a room that is gone.");
        Assert.AreEqual(1, messages.Count);
    }

    [TestMethod]
    public void UndoOfADeletedTriggerStillWorksWhenItsObjectIsThere()
    {
        using var scenario = new RoomStructureScenario();
        var mesh = AddStatic(scenario);
        var trigger = AddTrigger(scenario.Room3, StaticTimerTrigger(mesh, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([trigger]));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room3, trigger.Room);
    }

    [TestMethod]
    public void UndoOfARoomCreationComesAfterTheUndoOfTheTriggerThatHoldsTheRoom()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Editor.Service<NewRooms>().Make(5);

        AssertTriggerGoesBeforeItsRoom(scenario, scenario.Level.Rooms[5]);
    }

    [TestMethod]
    public void UndoOfAnAdjoiningRoomCreationComesAfterTheUndoOfTheTriggerThatHoldsTheRoom()
    {
        using var scenario = new RoomStructureScenario();
        var eastWall = new SectorSelection { Start = new VectorInt2(Room.DefaultRoomDimensions - 1, 1), End = new VectorInt2(Room.DefaultRoomDimensions - 1, Room.DefaultRoomDimensions - 2) };

        scenario.Editor.SelectRoom(scenario.Room2);

        var room = scenario.Editor.Service<AdjoiningRooms>().Make(scenario.Room2, eastWall, PortalDirection.WallPositiveX, false, 12);

        Assert.AreSame(room, scenario.Editor.SelectedRoom);
        AssertTriggerGoesBeforeItsRoom(scenario, room);
        Assert.AreSame(scenario.Room2, scenario.Editor.SelectedRoom, "The room that the new one was made at is selected again.");
        Assert.IsFalse(scenario.Room2.Portals.Any(portal => portal.AdjoiningRoom == room));
    }

    [TestMethod]
    public void MergedUnflippedRoomKeepsItsTriggersWhenTheKeptRoomHasAFlipRoom()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var keptFlip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1, 1);
        var byMerged = AddTrigger(scenario.Room3, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));
        var byKeptFlip = AddTrigger(scenario.Room3, RoomTimerTrigger(keptFlip, new RectangleInt2(7, 7, 7, 7)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => scenario.Editor.Service<RoomStructureCommands>().Merge([scenario.Room1, scenario.Room2], null));

        Assert.AreSame(scenario.Room3, byMerged.Room);
        Assert.AreSame(scenario.Room1, byMerged.Timer, "A merged room without a flip room goes into the kept base room.");
        Assert.AreSame(keptFlip, byKeptFlip.Timer);
        Assert.IsTrue(keptFlip.ExistsInLevel);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room2, byMerged.Timer);
    }

    // A pin: without a trigger that holds the room the undo of the creation deletes it, with or without the refusal.
    [TestMethod]
    public void UndoOfARoomCreationDeletesTheRoomWhenNoTriggerHoldsIt()
    {
        using var scenario = new RoomStructureScenario();

        scenario.Editor.Service<NewRooms>().Make(5);

        var room = scenario.Level.Rooms[5];

        scenario.Editor.UndoManager.Undo();

        Assert.IsFalse(room.ExistsInLevel);
    }

    [TestMethod]
    public void RotatedRoomKeepsTheTriggerOfAnUntouchedRoomThatHoldsItInTheTimer()
    {
        using var scenario = new RoomStructureScenario();
        var oldRoom = scenario.Room1;
        var trigger = AddTrigger(scenario.Room3, RoomTimerTrigger(oldRoom, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Editor.Service<RoomTransforms>().Transform(scenario.Editor.SelectedRooms, new RectTransformation { QuadrantRotation = 1 }, _ => true)));

        // After the last redo the room is a new instance, and the trigger of the untouched room follows it.
        var newRoom = scenario.Level.Rooms[1];

        Assert.AreNotSame(oldRoom, newRoom);
        Assert.AreSame(scenario.Room3, trigger.Room);
        Assert.AreSame(newRoom, trigger.Timer, "The trigger still holds the rotated room that is no longer part of the level.");
        Assert.IsTrue(((Room)trigger.Timer!).ExistsInLevel);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(oldRoom, trigger.Timer);
    }

    [TestMethod]
    public void MirroredRoomKeepsTheTriggerOfAnUntouchedRoomThatHoldsItAsTargetAndExtra()
    {
        using var scenario = new RoomStructureScenario();
        var oldRoom = scenario.Room1;
        var byTarget = AddTrigger(scenario.Room3, new TriggerInstance(new RectangleInt2(6, 6, 6, 6)) { TargetType = TriggerTargetType.FlipMap, Target = oldRoom });
        var byExtra = AddTrigger(scenario.Room3, new TriggerInstance(new RectangleInt2(7, 7, 7, 7))
        {
            TargetType = TriggerTargetType.ActionNg,
            Target = new TriggerParameterUshort(3),
            Timer = new TriggerParameterUshort(1),
            Extra = oldRoom
        });

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Editor.Service<RoomTransforms>().Transform(scenario.Editor.SelectedRooms, new RectTransformation { MirrorX = true }, _ => true)));

        var newRoom = scenario.Level.Rooms[1];

        Assert.AreNotSame(oldRoom, newRoom);
        Assert.AreSame(newRoom, byTarget.Target);
        Assert.AreSame(newRoom, byExtra.Extra);
        Assert.IsTrue(newRoom.ExistsInLevel);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(oldRoom, byTarget.Target);
        Assert.AreSame(oldRoom, byExtra.Extra);
    }

    // A pin: the triggers inside the transformed rooms were remapped before.
    [TestMethod]
    public void TriggerInsideATransformedRoomFollowsAnotherTransformedRoom()
    {
        using var scenario = new RoomStructureScenario();
        var inside = AddTrigger(scenario.Room1, RoomTimerTrigger(scenario.Room2, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.SelectedRooms = [scenario.Room1, scenario.Room2];
        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Editor.Service<RoomTransforms>().Transform(scenario.Editor.SelectedRooms, new RectTransformation { QuadrantRotation = 1 }, _ => true)));

        Assert.AreSame(scenario.Level.Rooms[2], inside.Timer);
        Assert.IsTrue(scenario.Level.Rooms[2]!.ExistsInLevel);
    }

    [TestMethod]
    public void TransformedFlipRoomKeepsTheTriggerOfAnUntouchedRoomThatHoldsIt()
    {
        using var scenario = new RoomStructureScenario();
        var flip = scenario.AddFlipRoomWithoutTriggers(scenario.Room1);
        var byFlip = AddTrigger(scenario.Room3, RoomTimerTrigger(flip, new RectangleInt2(6, 6, 6, 6)));

        scenario.Editor.UndoManager.ClearAll();
        scenario.AssertRoundTrip(() => Assert.IsNotNull(scenario.Editor.Service<RoomTransforms>().Transform(scenario.Editor.SelectedRooms, new RectTransformation { MirrorX = true }, _ => true)));

        var newRoom = scenario.Level.Rooms[1]!;

        Assert.AreSame(newRoom.AlternateRoom, byFlip.Timer, "The trigger must hold the new flip room of the new room.");
        Assert.IsTrue(newRoom.AlternateRoom!.ExistsInLevel);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(flip, byFlip.Timer);
    }

    // The trigger of another room that holds a new room goes with its own step before the step of the room, and both come back in the order that they were made in.
    private static void AssertTriggerGoesBeforeItsRoom(RoomStructureScenario scenario, Room room)
    {
        var undoManager = scenario.Editor.UndoManager;
        var trigger = AddTrigger(scenario.Room3, RoomTimerTrigger(room, new RectangleInt2(6, 6, 6, 6)));

        undoManager.PushSectorObjectCreated(trigger);
        undoManager.Undo();

        Assert.IsNull(trigger.Room);
        Assert.IsTrue(room.ExistsInLevel, "The first undo takes only the trigger away.");

        undoManager.Undo();

        Assert.IsFalse(room.ExistsInLevel);

        undoManager.Redo();
        undoManager.Redo();

        Assert.IsTrue(room.ExistsInLevel);
        Assert.AreSame(scenario.Room3, trigger.Room);
        Assert.AreSame(room, trigger.Timer);

        undoManager.Undo();
        undoManager.Undo();

        Assert.IsFalse(room.ExistsInLevel);
        Assert.IsNull(trigger.Room);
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
