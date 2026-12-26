using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>
/// What an undo step changed, read from its instances (<see cref="UndoStepChanges"/>): an object that a step created or deleted by the direction of its instance, the rooms of a move,
/// the instances of a batch, and the rooms in the order of their slots with a room that is not in the level last.
/// </summary>
[TestClass]
[DoNotParallelize]
public class UndoStepChangesTests
{
    [TestMethod]
    public void AnObjectThatTheStepCreatedOrDeletedIsCountedByTheDirectionOfItsInstance_AndABatchIsReadInstanceByInstance()
    {
        using var editor = UndoTestSupport.CreateEditor();
        Room room = editor.Level.Rooms[0]!;
        var added = new MoveableInstance();
        var deleted = new MoveableInstance();

        room.AddObject(editor.Level, added);
        room.AddObject(editor.Level, deleted);

        var batch = new EditorUndoRedoBatch(editor.UndoManager, [new TransformObjectUndoInstance(editor.UndoManager, added)]);
        UndoStepChanges changes = UndoStepChanges.Of(
            [[new AddRemoveObjectUndoInstance(editor.UndoManager, added, created: true)], [new AddRemoveObjectUndoInstance(editor.UndoManager, deleted, created: false), batch]],
            editor.Level);

        CollectionAssert.AreEqual(
            new[] { new UndoChangeCount(UndoChangeKind.ObjectsAdded, 1), new UndoChangeCount(UndoChangeKind.ObjectsDeleted, 1), new UndoChangeCount(UndoChangeKind.ObjectsMoved, 1) },
            changes.Counts.ToArray());
        Assert.AreEqual(new UndoStepRoom(0, room.Name), changes.Rooms.Single(), "Every instance names the same room, which is listed once.");
    }

    [TestMethod]
    public void TheRoomsOfAMoveAreListedInTheOrderOfTheirSlots_AndARoomThatIsNotInTheLevelComesLastWithoutASlot()
    {
        using var editor = UndoTestSupport.CreateEditor();
        Level level = editor.Level;
        Room first = level.Rooms[0]!;
        var second = new Room(level, 4, 4, level.Settings.DefaultAmbientLight, "Second") { Position = new VectorInt3(20, 0, 20) };
        var outside = new Room(level, 4, 4, level.Settings.DefaultAmbientLight, "Outside");

        level.AssignRoomToFree(second);

        UndoStepChanges changes = UndoStepChanges.Of(
            [[new GeometryUndoInstance(editor.UndoManager, outside), new MoveRoomsUndoInstance(editor.UndoManager, [second, first], new VectorInt3(1, 0, 0))]],
            level);

        CollectionAssert.AreEqual(
            new[] { new UndoStepRoom(0, first.Name), new UndoStepRoom(Array.IndexOf(level.Rooms, second), "Second"), new UndoStepRoom(null, "Outside") },
            changes.Rooms.ToArray());
        CollectionAssert.AreEqual(new[] { new UndoChangeCount(UndoChangeKind.Geometry, 1), new UndoChangeCount(UndoChangeKind.RoomsMoved, 2) }, changes.Counts.ToArray());
    }
}
