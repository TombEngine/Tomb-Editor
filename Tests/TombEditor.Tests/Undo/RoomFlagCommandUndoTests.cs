using TombEditor.Commands;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class RoomFlagCommandUndoTests
{
    [DataTestMethod]
    [DataRow("LockRoom")]
    [DataRow("HideRoom")]
    [DataRow("SetRoomOutside")]
    [DataRow("SetRoomSkybox")]
    [DataRow("SetRoomNoLensflare")]
    [DataRow("SetRoomNoPathfinding")]
    [DataRow("SetRoomCold")]
    [DataRow("SetRoomNoCaustics")]
    [DataRow("SetRoomDamage")]
    public void FlagCommandUndoesAndRedoes(string commandName)
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;
        var flag = GetFlag(commandName);

        Assert.IsFalse(flag(room.Properties));
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        Execute(editor, commandName);

        Assert.IsTrue(flag(room.Properties));
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);

        editor.UndoManager.Undo();

        Assert.IsFalse(flag(editor.Level.Rooms[0].Properties));
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.IsTrue(flag(editor.Level.Rooms[0].Properties));
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void FlagUndoRestoresTheWholePropertySnapshot()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        room.Properties.Reverberation = 3;
        room.Properties.Tags = ["a", "b"];

        Execute(editor, "SetRoomOutside");

        room.Properties.Reverberation = 5;
        editor.UndoManager.Undo();

        // The snapshot is the state before the command, so the later edit of the reverb is reverted with it.
        Assert.AreEqual(3, editor.SelectedRoom.Properties.Reverberation);
        CollectionAssert.AreEqual(new[] { "a", "b" }, editor.SelectedRoom.Properties.Tags);
        Assert.IsFalse(editor.SelectedRoom.Properties.FlagOutside);
    }

    private static void Execute(Editor editor, string commandName)
        => CommandHandler.GetCommand(commandName).Execute(new CommandArgs(null, editor.Service<LevelSession>()));

    private static Func<RoomProperties, bool> GetFlag(string commandName) => commandName switch
    {
        "LockRoom" => static properties => properties.Locked,
        "HideRoom" => static properties => properties.Hidden,
        "SetRoomOutside" => static properties => properties.FlagOutside,
        "SetRoomSkybox" => static properties => properties.FlagHorizon,
        "SetRoomNoLensflare" => static properties => properties.FlagNoLensflare,
        "SetRoomNoPathfinding" => static properties => properties.FlagExcludeFromPathFinding,
        "SetRoomCold" => static properties => properties.FlagCold,
        "SetRoomNoCaustics" => static properties => properties.FlagNoCaustics,
        "SetRoomDamage" => static properties => properties.FlagDamage,
        _ => throw new ArgumentOutOfRangeException(nameof(commandName), commandName, null)
    };
}
