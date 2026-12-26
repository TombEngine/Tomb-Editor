using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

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
        using var workspace = Workspace.Create();
        Room room = workspace.Level.Rooms[0]!;
        var added = new MoveableInstance();
        var deleted = new MoveableInstance();

        room.AddObject(workspace.Level, added);
        room.AddObject(workspace.Level, deleted);

        var batch = new EditorUndoRedoBatch(workspace.Undo, [new TransformObjectUndoInstance(workspace.Undo, added)]);
        UndoStepChanges changes = UndoStepChanges.Of(
            [[new AddRemoveObjectUndoInstance(workspace.Undo, added, created: true)], [new AddRemoveObjectUndoInstance(workspace.Undo, deleted, created: false), batch]],
            workspace.Level);

        CollectionAssert.AreEqual(
            new[] { new UndoChangeCount(UndoChangeKind.ObjectsAdded, 1), new UndoChangeCount(UndoChangeKind.ObjectsDeleted, 1), new UndoChangeCount(UndoChangeKind.ObjectsMoved, 1) },
            changes.Counts.ToArray());
        Assert.AreEqual(new UndoStepRoom(0, room.Name), changes.Rooms.Single(), "Every instance names the same room, which is listed once.");
    }

    [TestMethod]
    public void TheRoomsOfAMoveAreListedInTheOrderOfTheirSlots_AndARoomThatIsNotInTheLevelComesLastWithoutASlot()
    {
        using var workspace = Workspace.Create();
        Level level = workspace.Level;
        Room first = level.Rooms[0]!;
        var second = new Room(level, 4, 4, level.Settings.DefaultAmbientLight, "Second") { Position = new VectorInt3(20, 0, 20) };
        var outside = new Room(level, 4, 4, level.Settings.DefaultAmbientLight, "Outside");

        level.AssignRoomToFree(second);

        UndoStepChanges changes = UndoStepChanges.Of(
            [[new GeometryUndoInstance(workspace.Undo, outside), new MoveRoomsUndoInstance(workspace.Undo, [second, first], new VectorInt3(1, 0, 0))]],
            level);

        CollectionAssert.AreEqual(
            new[] { new UndoStepRoom(0, first.Name), new UndoStepRoom(Array.IndexOf(level.Rooms, second), "Second"), new UndoStepRoom(null, "Outside") },
            changes.Rooms.ToArray());
        CollectionAssert.AreEqual(new[] { new UndoChangeCount(UndoChangeKind.Geometry, 1), new UndoChangeCount(UndoChangeKind.RoomsMoved, 2) }, changes.Counts.ToArray());
    }
}
