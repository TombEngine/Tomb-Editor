using TombEditor.Rooms;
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

        editor.Service<RoomNames>().Rename(room, "Entrance");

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

        editor.Service<RoomNames>().Rename(room, room.Name);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void UndoOfADeletedRoomIsIgnored()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var level = editor.Level;

        level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1");

        var second = level.Rooms[1];

        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        editor.Service<RoomNames>().Rename(second, "Second");

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        level.DeleteRoom(second);

        editor.UndoManager.Undo();

        Assert.AreEqual("Second", second.Name);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }
}
