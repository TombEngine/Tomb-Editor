using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class RoomNameUndoTests
{
    [TestMethod]
    public void RenameUndoesAndRedoes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        string before = room.Name;

        EditorActions.RenameRoom(room, "Entrance");

        Assert.AreEqual("Entrance", room.Name);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, room.Name);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual("Entrance", room.Name);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void RenameToTheSameNamePushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        EditorActions.RenameRoom(room, room.Name);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void UndoOfADeletedRoomIsIgnored()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var level = editor.Level;

        level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1");

        var second = level.Rooms[1];

        EditorActions.RenameRoom(second, "Second");
        level.DeleteRoom(second);

        editor.UndoManager.Undo();

        Assert.AreEqual("Second", second.Name);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }
}
