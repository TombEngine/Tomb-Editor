using System.Numerics;
using TombEditor.Objects;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Deleting objects and triggers: the undo puts the objects back at their old index in the room's object list and the triggers
/// that the deletion removed back into their rooms and their old places in the trigger lists of the sectors.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ObjectDeleteUndoTests
{
    [TestMethod]
    public void DeletedObjectComesBackAtItsIndexWithItsTriggersInEveryRoom()
    {
        using var scenario = new RoomStructureScenario();
        var camera = scenario.Camera;

        Assert.AreEqual(0, scenario.Room1.Objects.ToList().IndexOf(camera));

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([camera]));

        // After the last redo the camera and its three triggers are gone; one more undo brings everything back.
        Assert.IsNull(camera.Room);
        Assert.IsFalse(scenario.Room0.Triggers.Contains(scenario.TriggerInRoom0));

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(0, scenario.Room1.Objects.ToList().IndexOf(camera));
        Assert.AreSame(camera, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.AreSame(scenario.Room0, scenario.TriggerInRoom0.Room);
        Assert.AreSame(scenario.Room1, scenario.TriggerInRoom1.Room);
        Assert.AreSame(scenario.Room3, scenario.TriggerInRoom3.Room);
        Assert.AreSame(camera, scenario.TriggerInRoom3.Target);
    }

    [TestMethod]
    public void TriggersComeBackAtTheirPlaceInTheTriggerListOfASector()
    {
        using var scenario = new RoomStructureScenario();
        var level = scenario.Level;
        var area = new RectangleInt2(8, 8, 11, 10);

        // The sector list of room 1 reads: other, deleted, another. Rebuild it so that the deleted trigger is in the middle.
        scenario.Room1.RemoveObjectAndSingularPortalAndKeepAlive(level, scenario.TriggerInRoom1);

        var first = new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera };
        var last = new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera };

        scenario.Room1.AddObject(level, first);
        scenario.Room1.AddObject(level, scenario.TriggerInRoom1);
        scenario.Room1.AddObject(level, last);

        CollectionAssert.AreEqual(new[] { first, scenario.TriggerInRoom1, last }, scenario.Room1.Sectors[9, 9].Triggers);

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Camera]));

        scenario.Editor.UndoManager.Undo();

        CollectionAssert.AreEqual(new[] { first, scenario.TriggerInRoom1, last }, scenario.Room1.Sectors[9, 9].Triggers);
    }

    [TestMethod]
    public void SeveralObjectsComeBackInTheirOldOrderWhateverTheOrderOfTheDeletion()
    {
        using var scenario = new RoomStructureScenario();
        var level = scenario.Level;
        var extra = new CameraInstance { Position = new Vector3(4096.0f, 0.0f, 4096.0f) };
        var other = new CameraInstance { Position = new Vector3(5120.0f, 0.0f, 4096.0f) };

        scenario.Room1.AddObject(level, extra);
        scenario.Room1.AddObject(level, other);

        // The room holds camera, light, extra, other. Delete the second and the first object in reverse order.
        CollectionAssert.AreEqual(new PositionBasedObjectInstance[] { scenario.Camera, scenario.Light, extra, other }, scenario.Room1.Objects.ToList());

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([extra, scenario.Camera]));

        scenario.Editor.UndoManager.Undo();

        CollectionAssert.AreEqual(new PositionBasedObjectInstance[] { scenario.Camera, scenario.Light, extra, other }, scenario.Room1.Objects.ToList());
    }

    [TestMethod]
    public void DeletedTriggerComesBackAtItsPlaceAndIsDeletedAgainByTheRedo()
    {
        using var scenario = new RoomStructureScenario();
        var level = scenario.Level;
        var area = new RectangleInt2(8, 8, 11, 10);

        scenario.Room1.RemoveObjectAndSingularPortalAndKeepAlive(level, scenario.TriggerInRoom1);

        var first = new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera };
        var last = new TriggerInstance(area) { TargetType = TriggerTargetType.Camera, Target = scenario.FarCamera };

        scenario.Room1.AddObject(level, first);
        scenario.Room1.AddObject(level, scenario.TriggerInRoom1);
        scenario.Room1.AddObject(level, last);

        var trigger = scenario.TriggerInRoom1;

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([trigger]));

        Assert.IsNull(trigger.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room1, trigger.Room);
        CollectionAssert.AreEqual(new[] { first, trigger, last }, scenario.Room1.Sectors[9, 9].Triggers);
    }

    [TestMethod]
    public void ObjectAndTriggerOfOneDeletionComeBackOnce()
    {
        using var scenario = new RoomStructureScenario();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([scenario.TriggerInRoom1, scenario.Camera]));
    }

    [TestMethod]
    public void ObjectAndTriggerThatPointsAtItComeBackOnceWhateverTheOrderOfTheSelection()
    {
        using var scenario = new RoomStructureScenario();

        // The object first: deleting it removes the trigger, so the trigger is gone before the delete loop reaches it.
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Camera, scenario.TriggerInRoom1]));

        Assert.IsNull(scenario.TriggerInRoom1.Room);

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room1, scenario.TriggerInRoom1.Room);
        Assert.AreEqual(1, scenario.Room1.Sectors[9, 9].Triggers.Count(trigger => trigger == scenario.TriggerInRoom1));
    }

    [TestMethod]
    public void LuaNameThatOtherObjectsSharedBeforeTheDeleteDoesNotBlockTheUndo()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var camera = scenario.Camera;
        var twin = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f), LuaName = "shared" };

        camera.LuaName = "shared";
        scenario.Room2.AddObject(scenario.Level, twin);

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([camera]));
    }

    [TestMethod]
    public void LuaNameThatOnlyTheDeletedObjectsSharedIsProtected()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var messages = new List<string>();

        scenario.Camera.LuaName = "x";
        scenario.FarCamera.LuaName = "x";
        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Camera, scenario.FarCamera]));

        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        var third = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f), LuaName = "x" };

        scenario.Room0.AddObject(scenario.Level, third);
        scenario.Editor.UndoManager.Undo();

        // After the round trip the cameras are deleted again; a third object took the name, so the undo is refused.
        Assert.IsNull(scenario.Camera.Room);
        Assert.IsNull(scenario.FarCamera.Room);
        Assert.AreEqual(1, messages.Count);
    }

    [TestMethod]
    public void CamerasOfTheFlybyTimelineComeBackAtTheirIndexesInOneStep()
    {
        using var scenario = new RoomStructureScenario();
        var level = scenario.Level;
        var cameras = Enumerable.Range(0, 3)
            .Select(number => new FlybyCameraInstance { Number = (ushort)number, Position = new Vector3(2048.0f + number * 1024.0f, 0.0f, 2048.0f) })
            .ToList();

        foreach (var camera in cameras)
            scenario.Room1.AddObject(level, camera);

        var before = scenario.Fingerprint;

        // What the timeline does: capture the selected cameras (in selection order), push the entry, delete them.
        var deletion = ObjectsDeletionUndoInstance.Capture(scenario.Editor.UndoManager, [cameras[2], cameras[0]]);

        Assert.IsNotNull(deletion);

        scenario.Editor.Service<ObjectDeletion>().Delete([cameras[2], cameras[0]], recordUndo: false);
        scenario.Editor.UndoManager.Push(deletion);

        scenario.Editor.UndoManager.Undo();

        Assert.AreEqual(before, scenario.Fingerprint);
        CollectionAssert.AreEqual(cameras, scenario.Room1.Objects.OfType<FlybyCameraInstance>().ToList());
    }

    [TestMethod]
    public void ObjectRemovedBeforeTheEntryWasCreatedComesBackNamedAndTheLevelIsNotScanned()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var camera = scenario.Camera;

        camera.LuaName = "erased";

        // What the eraser brush does: the object is removed first, then the entry is created with the room it came from.
        scenario.Room1.RemoveObject(scenario.Level, camera);
        scenario.Editor.UndoManager.Push(new AddRemoveObjectUndoInstance(scenario.Editor.UndoManager, camera, false, scenario.Room1));

        scenario.Editor.UndoManager.Undo();

        Assert.AreSame(scenario.Room1, camera.Room);
        Assert.AreEqual("erased", camera.LuaName);
        Assert.AreSame(camera, scenario.Level.GlobalScriptingIdsTable[7]);

        scenario.Editor.UndoManager.Redo();

        Assert.IsNull(camera.Room);
    }

    [TestMethod]
    public void RedoIsRefusedWhenATriggerWithoutUndoPointsAtTheObject()
    {
        using var scenario = new RoomStructureScenario();
        var camera = scenario.Camera;
        var messages = new List<string>();

        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([camera]);
        scenario.Editor.UndoManager.Undo();

        // An edit that skips the undo stack adds a trigger for the restored camera.
        var late = new TriggerInstance(new RectangleInt2(12, 12, 12, 12)) { TargetType = TriggerTargetType.Camera, Target = camera };

        scenario.Room1.AddObject(scenario.Level, late);

        var before = scenario.Fingerprint;

        scenario.Editor.UndoManager.Redo();

        Assert.AreEqual(before, scenario.Fingerprint, "The refused redo changed the level.");
        Assert.AreSame(scenario.Room1, camera.Room);
        Assert.AreSame(scenario.Room1, late.Room);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void RedoDeletesWhenEveryTriggerOfTheObjectIsKnownToTheStep()
    {
        using var scenario = new RoomStructureScenario();

        scenario.AssertRoundTrip(() => scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Camera]));

        Assert.IsNull(scenario.Camera.Room);
    }

    [TestMethod]
    public void RedoPrunesADeletedItemFromTheSelectedGroupAndKeepsTheOthers()
    {
        using var scenario = new RoomStructureScenario();
        var (first, second) = AddStatics(scenario);

        scenario.Editor.Service<ObjectDeletion>().Delete([first]);
        scenario.Editor.UndoManager.Undo();
        scenario.Editor.SelectedObject = new ObjectGroup([first, second]);

        scenario.Editor.UndoManager.Redo();

        Assert.IsNull(first.Room);
        Assert.AreSame(second, scenario.Editor.SelectedObject, "The other member should stay selected.");
    }

    [TestMethod]
    public void RedoClearsAGroupThatEndsUpEmpty()
    {
        using var scenario = new RoomStructureScenario();
        var (first, _) = AddStatics(scenario);

        scenario.Editor.Service<ObjectDeletion>().Delete([first]);
        scenario.Editor.UndoManager.Undo();
        scenario.Editor.SelectedObject = new ObjectGroup([first]);

        scenario.Editor.UndoManager.Redo();

        Assert.IsNull(scenario.Editor.SelectedObject);
    }

    [TestMethod]
    public void RedoPrunesADeletedLightFromTheSelectedGroupAndRebuildsTheLighting()
    {
        using var scenario = new RoomStructureScenario();
        var (_, second) = AddStatics(scenario);
        var events = new EditorEventLog();

        scenario.Editor.Mode = EditorMode.Lighting;
        scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Light]);
        scenario.Editor.UndoManager.Undo();
        scenario.Editor.SelectedObject = new ObjectGroup([scenario.Light, second]);
        scenario.Editor.EditorEventRaised += events.Add;

        scenario.Editor.UndoManager.Redo();

        Assert.IsNull(scenario.Light.Room);
        Assert.AreSame(second, scenario.Editor.SelectedObject, "The other member should stay selected.");
        Assert.AreEqual(1, events.OfType<Editor.RoomLightingChangedEvent>().Count(changed => changed.Room == scenario.Room1), "The lighting of the room is rebuilt once.");
    }

    private static (StaticInstance First, StaticInstance Second) AddStatics(RoomStructureScenario scenario)
    {
        var first = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(6144.0f, 0.0f, 6144.0f) };
        var second = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(7168.0f, 0.0f, 6144.0f) };

        scenario.Room1.AddObject(scenario.Level, first);
        scenario.Room1.AddObject(scenario.Level, second);
        scenario.Editor.UndoManager.ClearAll();

        return (first, second);
    }

    [TestMethod]
    public void UndoIsRefusedWhenAnotherObjectTookOverTheScriptId()
    {
        using var scenario = new RoomStructureScenario();
        var camera = scenario.Camera;
        var messages = new List<string>();

        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([camera]);

        var thief = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f) };

        scenario.Room2.AddObject(scenario.Level, thief);
        thief.ScriptId = 7;

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(camera.Room);
        Assert.AreSame(thief, scenario.Level.GlobalScriptingIdsTable[7]);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void UndoIsRefusedWhenAnotherObjectTookOverTheLuaName()
    {
        using var scenario = new RoomStructureScenario(TRVersion.Game.TombEngine);
        var camera = scenario.Camera;
        var messages = new List<string>();

        camera.LuaName = "cam_one";
        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([camera]);

        var thief = new CameraInstance { Position = new Vector3(2048.0f, 0.0f, 2048.0f), LuaName = "cam_one" };

        scenario.Room2.AddObject(scenario.Level, thief);

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(camera.Room);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    [TestMethod]
    public void UndoIsRefusedWhenTheRoomOfATriggerIsGone()
    {
        using var scenario = new RoomStructureScenario();
        var messages = new List<string>();

        scenario.Editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        scenario.Editor.Service<ObjectDeletion>().Delete([scenario.Camera]);
        scenario.Level.DeleteRoom(scenario.Room3);

        scenario.Editor.UndoManager.Undo();

        Assert.IsNull(scenario.Camera.Room);
        Assert.AreEqual(1, messages.Count);
    }
}
