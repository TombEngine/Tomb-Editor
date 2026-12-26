using System.Diagnostics;
using System.Numerics;
using TestSupport;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.Objects;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Undo;

/// <summary>
/// The eraser brush: the undo is recorded before the objects are removed, so an erased object comes back at its index with its name and
/// the triggers that pointed at it, exactly like a delete command does, and one stroke is one undo step.
/// </summary>
[TestClass]
[DoNotParallelize]
public class EraserBrushUndoTests
{
    private const float RoomCenter = Room.DefaultRoomDimensions * Level.SectorSizeUnit * 0.5f;

    [TestMethod]
    public void ErasedNamedObjectComesBackAtItsIndexWithItsNameAndTrigger()
    {
        using var editor = CreateEditor(radius: 256.0f, density: 1.0f);
        var room = editor.Level.Rooms[0];
        var others = AddStatics(editor, room, 3, new Vector3(1024.0f, 0.0f, 1024.0f));
        var target = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(RoomCenter, 0.0f, RoomCenter), LuaName = "tree_one" };

        room.AddObject(editor.Level, target);
        target.ScriptId = 77;
        others.AddRange(AddStatics(editor, room, 2, new Vector3(1024.0f, 0.0f, 3072.0f)));

        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Object, Target = target };

        room.AddObject(editor.Level, trigger);
        editor.UndoManager.ClearAll();

        int index = room.Objects.ToList().IndexOf(target);

        Assert.AreEqual(3, index);

        Erase(editor, room, RoomCenter, RoomCenter);

        Assert.IsNull(target.Room);
        Assert.IsNull(trigger.Room, "The trigger that points at an erased object is deleted with it, like a delete command does.");
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreSame(room, target.Room);
        Assert.AreEqual(index, room.Objects.ToList().IndexOf(target));
        Assert.AreEqual("tree_one", target.LuaName);
        Assert.AreSame(target, editor.Level.GlobalScriptingIdsTable[77]);
        Assert.AreSame(room, trigger.Room);
        Assert.AreSame(target, trigger.Target);
        Assert.AreEqual(1, room.Sectors[2, 2].Triggers.Count(candidate => candidate == trigger));
        Assert.IsFalse(editor.UndoManager.UndoPossible, "One stroke is one undo step.");

        editor.UndoManager.Redo();

        Assert.IsNull(target.Room);
        Assert.IsNull(trigger.Room);
        CollectionAssert.DoesNotContain(room.Objects.ToList(), target);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(index, room.Objects.ToList().IndexOf(target));
        Assert.AreSame(room, trigger.Room);
    }

    [TestMethod]
    public void TriggerInAnotherRoomComesBackToo()
    {
        using var editor = CreateEditor(radius: 256.0f, density: 1.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var other = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1") { Position = new VectorInt3(0, 0, 40) };
        var target = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(RoomCenter, 0.0f, RoomCenter) };

        level.Rooms[1] = other;
        room.AddObject(level, target);

        var trigger = new TriggerInstance(new RectangleInt2(4, 4, 5, 5)) { TargetType = TriggerTargetType.Object, Target = target };

        other.AddObject(level, trigger);
        editor.UndoManager.ClearAll();

        Erase(editor, room, RoomCenter, RoomCenter);

        Assert.IsNull(trigger.Room);

        editor.UndoManager.Undo();

        Assert.AreSame(other, trigger.Room);
        CollectionAssert.Contains(other.Sectors[4, 4].Triggers, trigger);
    }

    [TestMethod]
    public void TriggersThatHoldTheErasedObjectInTheTimerOrTheExtraComeBackToo()
    {
        using var editor = CreateEditor(radius: 256.0f, density: 1.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var other = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room 1") { Position = new VectorInt3(0, 0, 40) };
        var target = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(RoomCenter, 0.0f, RoomCenter) };

        level.Rooms[1] = other;
        room.AddObject(level, target);

        // A flip effect keeps the static mesh that it works on in its timer; an action trigger keeps one in its extra.
        var byTimer = new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(160), Timer = target };
        var byExtra = new TriggerInstance(new RectangleInt2(4, 4, 5, 5)) { TargetType = TriggerTargetType.ActionNg, Target = new TriggerParameterUshort(3), Timer = new TriggerParameterUshort(1), Extra = target };

        room.AddObject(level, byTimer);
        other.AddObject(level, byExtra);
        editor.UndoManager.ClearAll();

        Erase(editor, room, RoomCenter, RoomCenter);

        Assert.IsNull(target.Room);
        Assert.IsNull(byTimer.Room, "The trigger whose timer is an erased object is deleted with it, like a delete command does.");
        Assert.IsNull(byExtra.Room, "The trigger whose extra is an erased object is deleted with it, like a delete command does.");

        editor.UndoManager.Undo();

        Assert.AreSame(room, target.Room);
        Assert.AreSame(room, byTimer.Room);
        Assert.AreSame(target, byTimer.Timer);
        Assert.AreSame(other, byExtra.Room);
        Assert.AreSame(target, byExtra.Extra);
        Assert.AreEqual(1, room.Sectors[2, 2].Triggers.Count(candidate => candidate == byTimer));
        CollectionAssert.Contains(other.Sectors[4, 4].Triggers, byExtra);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "One stroke is one undo step.");

        editor.UndoManager.Redo();

        Assert.IsNull(byTimer.Room);
        Assert.IsNull(byExtra.Room);
    }

    [TestMethod]
    public void ErasingTellsTheUserOnceHowManyTriggersWentWithTheObjects()
    {
        using var editor = CreateEditor(radius: 256.0f, density: 1.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var target = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(RoomCenter, 0.0f, RoomCenter) };

        room.AddObject(level, target);
        room.AddObject(level, new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(160), Timer = target });
        room.AddObject(level, new TriggerInstance(new RectangleInt2(3, 3, 3, 3)) { TargetType = TriggerTargetType.Object, Target = target });
        editor.UndoManager.ClearAll();

        var events = new EditorEventLog();

        editor.EditorEventRaised += events.Add;
        Erase(editor, room, RoomCenter, RoomCenter);

        var message = events.OfType<Editor.MessageEvent>().Single();

        Assert.AreEqual(TombLib.Utils.PopupType.Info, message.Type);
        Assert.AreEqual(DeletionNotice.DescribeDone(2, inOtherRooms: false), message.Message);
    }

    [TestMethod]
    public void StrokeThatErasesTwoObjectsOfOneTriggerInTwoStepsUndoesAsAWhole()
    {
        using var editor = CreateEditor(radius: 256.0f, density: 1.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var first = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(RoomCenter, 0.0f, RoomCenter) };
        var second = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(RoomCenter + 3072.0f, 0.0f, RoomCenter) };

        room.AddObject(level, first);
        room.AddObject(level, second);

        // One trigger holds an object that the first step erases and one that the second step erases (a plugin trigger can hold two objects).
        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Object, Target = first, Extra = second };

        room.AddObject(level, trigger);
        editor.UndoManager.ClearAll();

        var messages = new List<string>();
        var events = new EditorEventLog();

        editor.EditorEventRaised += events.Add;
        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        var start = new Vector3(RoomCenter, 0.0f, RoomCenter);
        var next = new Vector3(RoomCenter + 3072.0f, 0.0f, RoomCenter);

        editor.Service<Actions>().BeginBrushStroke(room, start);
        editor.Service<Actions>().ContinueBrushStroke(room, next, start, 150.0f);
        editor.Service<Actions>().EndBrushStroke();

        Assert.IsNull(first.Room, "The first step did not erase the first object.");
        Assert.IsNull(second.Room, "The second step did not erase the second object.");
        Assert.IsNull(trigger.Room, "The trigger stayed.");

        editor.UndoManager.Undo();

        Assert.AreEqual(0, messages.Count, "The undo of the stroke was refused: " + string.Join("; ", messages));
        Assert.AreSame(room, first.Room);
        Assert.AreSame(room, second.Room);
        Assert.AreSame(room, trigger.Room);
        Assert.IsFalse(editor.UndoManager.UndoPossible, "One stroke is one undo step.");

        editor.UndoManager.Redo();

        Assert.IsNull(first.Room);
        Assert.IsNull(second.Room);
        Assert.IsNull(trigger.Room);
        Assert.AreEqual(0, messages.Count, "The redo of the stroke was refused: " + string.Join("; ", messages));

        // One message for the whole stroke (the undo and redo send none), which speaks of the two erased objects.
        Assert.AreEqual(DeletionNotice.DescribeDone(1, inOtherRooms: false, deleted: 2), events.OfType<Editor.MessageEvent>().Single().Message);
    }

    [TestMethod]
    public void StrokeOfSeveralStepsIsOneUndoStepAndRestoresTheObjectListExactly()
    {
        using var editor = CreateEditor(radius: 4.0f * Level.SectorSizeUnit, density: 0.8f);
        var room = editor.Level.Rooms[0];

        AddStatics(editor, room, 400, new Vector3(RoomCenter, 0.0f, RoomCenter), spread: 6.0f * Level.SectorSizeUnit);
        editor.UndoManager.ClearAll();

        var before = room.Objects.ToList();
        var start = new Vector3(RoomCenter - 3072.0f, 0.0f, RoomCenter);

        editor.Service<Actions>().BeginBrushStroke(room, start);

        for (int step = 1; step <= 6; step++)
            editor.Service<Actions>().ContinueBrushStroke(room, start + new Vector3(step * 1024.0f, 0.0f, 0.0f), start + new Vector3((step - 1) * 1024.0f, 0.0f, 0.0f), 150.0f);

        editor.Service<Actions>().EndBrushStroke();

        var after = room.Objects.ToList();

        Assert.IsTrue(before.Count - after.Count > 20, "The stroke erased too little to test anything: " + (before.Count - after.Count));
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        CollectionAssert.AreEqual(before, room.Objects.ToList(), "The objects did not come back at their old indexes.");
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The stroke pushed more than one undo step.");

        editor.UndoManager.Redo();

        CollectionAssert.AreEqual(after, room.Objects.ToList());

        editor.UndoManager.Undo();

        CollectionAssert.AreEqual(before, room.Objects.ToList());
    }

    [TestMethod]
    public void RecordingTheErasureOf50ObjectsInALevelOf1000IsCheap()
    {
        using var editor = CreateEditor(radius: 9.0f * Level.SectorSizeUnit, density: 0.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var statics = AddStatics(editor, room, 1000, new Vector3(RoomCenter, 0.0f, RoomCenter), spread: 8.0f * Level.SectorSizeUnit);

        // A level with triggers (a third of the objects have one) and named objects, which make the record scan more.
        for (int index = 0; index < statics.Count; index += 3)
        {
            statics[index].LuaName = "named_" + index;
            room.AddObject(level, new TriggerInstance(new RectangleInt2(1 + index % 15, 1 + index / 100 % 15, 1 + index % 15, 1 + index / 100 % 15))
            {
                TargetType = TriggerTargetType.Object,
                Target = statics[index]
            });
        }

        editor.UndoManager.ClearAll();

        // Set the density so that one step of the eraser takes exactly 50 objects.
        float radius = editor.Settings.Get(UiStateSettings.ObjectBrushRadius);
        var shape = editor.Settings.Get(UiStateSettings.ObjectBrushShape);
        float density = 50.0f / (float)(Math.PI * 81.0 * 0.3);

        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushDensity, density).Result;
        Assert.AreEqual(50, Helpers.GetTargetObjectCount(radius, density * 0.3f, shape));

        var objects = editor.Service<Helpers>().CollectObjectsToErase(room, RoomCenter, RoomCenter);

        Assert.AreEqual(50, objects.Count);

        var watch = Stopwatch.StartNew();
        var record = ObjectsDeletionUndoInstance.Capture(editor.UndoManager, objects);

        watch.Stop();
        Console.WriteLine($"Recording the erasure of 50 objects in a level of 1000 objects took {watch.Elapsed.TotalMilliseconds:F2} ms.");

        Assert.IsNotNull(record);
        Assert.IsTrue(watch.ElapsedMilliseconds < 250, $"Recording took {watch.ElapsedMilliseconds} ms.");

        // The whole step (pick, record, remove) of the real stroke.
        watch.Restart();
        Erase(editor, room, RoomCenter, RoomCenter);
        watch.Stop();
        Console.WriteLine($"One step of the eraser (pick, record, remove) took {watch.Elapsed.TotalMilliseconds:F2} ms.");

        Assert.IsTrue(watch.ElapsedMilliseconds < 1000, $"The eraser step took {watch.ElapsedMilliseconds} ms.");
    }

    [TestMethod]
    public void ErasingRaisesOneSectorEventPerRoomThatLostATrigger()
    {
        using var editor = CreateEditor(radius: 4.0f * Level.SectorSizeUnit, density: 2.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var erased = AddStatics(editor, room, 20, new Vector3(RoomCenter, 0.0f, RoomCenter), spread: 2.0f * Level.SectorSizeUnit);

        // Sixty rooms hold triggers. The triggers of rooms 1 to 20 point at the objects under the brush, the others at an object of their own room.
        for (int slot = 1; slot <= 60; slot++)
        {
            var other = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room " + slot) { Position = new VectorInt3(0, 0, 40 * slot) };

            level.Rooms[slot] = other;

            ITriggerParameter target = slot <= 20 ? erased[slot - 1] : new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(2048.0f, 0.0f, 2048.0f) };

            if (slot > 20)
                other.AddObject(level, (StaticInstance)target);

            other.AddObject(level, new TriggerInstance(new RectangleInt2(3, 3, 3, 3)) { TargetType = TriggerTargetType.Object, Target = target });
        }

        editor.UndoManager.ClearAll();

        var events = new EditorEventLog();

        editor.EditorEventRaised += events.Add;
        Erase(editor, room, RoomCenter, RoomCenter);

        Assert.AreEqual(0, room.Objects.Count, "The brush did not take every object under it.");
        Assert.AreEqual(20, events.OfType<Editor.RoomSectorPropertiesChangedEvent>().Count(), "One sector event per room that lost a trigger, not per room that has triggers.");
        Assert.AreEqual(20, events.OfType<Editor.RoomSectorPropertiesChangedEvent>().Select(changed => changed.Room).Distinct().Count());
        Assert.AreEqual(40, events.OfType<Editor.ObjectChangedEvent>().Count(changed => changed.ChangeType == ObjectChangeType.Remove), "20 objects and their 20 triggers.");

        events.Clear();
        editor.UndoManager.Undo();

        Assert.AreEqual(20, events.OfType<Editor.RoomSectorPropertiesChangedEvent>().Count(), "The undo is one batch.");

        events.Clear();
        editor.UndoManager.Redo();

        Assert.AreEqual(20, events.OfType<Editor.RoomSectorPropertiesChangedEvent>().Count(), "The redo is one batch.");
    }

    [TestMethod]
    public void DeleteCommandRaisesOneSectorEventPerRoomThatLostATrigger()
    {
        using var editor = CreateEditor(radius: 256.0f, density: 1.0f);
        var level = editor.Level;
        var room = level.Rooms[0];
        var target = AddStatics(editor, room, 1, new Vector3(RoomCenter, 0.0f, RoomCenter))[0];

        for (int slot = 1; slot <= 60; slot++)
        {
            var other = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, Vector3.Zero, "Room " + slot) { Position = new VectorInt3(0, 0, 40 * slot) };
            var own = new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(2048.0f, 0.0f, 2048.0f) };

            level.Rooms[slot] = other;
            other.AddObject(level, own);
            other.AddObject(level, new TriggerInstance(new RectangleInt2(3, 3, 3, 3)) { TargetType = TriggerTargetType.Object, Target = slot == 7 ? target : own });
        }

        editor.UndoManager.ClearAll();

        var events = new EditorEventLog();

        editor.EditorEventRaised += events.Add;
        editor.Service<ObjectDeletion>().Delete([target]);

        var sectorEvents = events.OfType<Editor.RoomSectorPropertiesChangedEvent>().ToList();

        Assert.AreEqual(1, sectorEvents.Count);
        Assert.AreSame(level.Rooms[7], sectorEvents[0].Room);
    }

    private static Editor CreateEditor(float radius, float density)
    {
        CatalogSetup.EnsureLoaded();

        var editor = UndoTestSupport.CreateEditor();

        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushRadius, radius).Result;
        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushDensity, density).Result;
        _ = editor.Settings.SetAsync(UiStateSettings.ObjectBrushPlaceInAdjacentRooms, false).Result;
        editor.ChosenItems = [new WadStatic(new WadStaticId(0))];
        editor.Tool = new EditorTool { Tool = EditorToolType.Eraser };

        return editor;
    }

    private static List<StaticInstance> AddStatics(Editor editor, Room room, int count, Vector3 center, float spread = 0.0f)
    {
        var random = new Random(1234);
        var result = new List<StaticInstance>();

        for (int index = 0; index < count; index++)
        {
            double angle = random.NextDouble() * Math.PI * 2.0;
            double distance = Math.Sqrt(random.NextDouble()) * spread;
            var position = center + new Vector3((float)(Math.Cos(angle) * distance), 0.0f, (float)(Math.Sin(angle) * distance));
            var instance = new StaticInstance { WadObjectId = new WadStaticId(0), Position = position };

            room.AddObject(editor.Level, instance);
            result.Add(instance);
        }

        return result;
    }

    // One click of the eraser: the stroke begins and ends at the same place.
    private static void Erase(Editor editor, Room room, float worldX, float worldZ)
    {
        editor.Service<Actions>().BeginBrushStroke(room, new Vector3(worldX, 0.0f, worldZ));
        editor.Service<Actions>().EndBrushStroke();
    }
}
