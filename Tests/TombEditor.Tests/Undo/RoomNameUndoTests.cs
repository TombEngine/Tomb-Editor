using TombEditor.Rooms;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class RoomNameUndoTests
{
    [TestMethod]
    public void RenameUndoesAndRedoes()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;
        string before = room.Name;

        workspace.Get<RoomNames>().Rename(room, "Entrance");

        Assert.AreEqual("Entrance", room.Name);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.AreEqual(before, room.Name);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.AreEqual("Entrance", room.Name);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void RenameToTheSameNamePushesNothing()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        workspace.Get<RoomNames>().Rename(room, room.Name);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void UndoOfADeletedRoomIsIgnored()
    {
        using var workspace = Workspace.Create();
        var level = workspace.Level;

        level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1");

        var second = level.Rooms[1];

        var messages = new List<string>();

        workspace.Undo.MessageSent += (_, e) => messages.Add(e.Message);

        workspace.Get<RoomNames>().Rename(second, "Second");

        Assert.IsTrue(workspace.Undo.UndoPossible);

        level.DeleteRoom(second);

        workspace.Undo.Undo();

        Assert.AreEqual("Second", second.Name);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }
}
