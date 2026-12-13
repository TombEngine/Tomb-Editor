using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class SilentRoomPropertyWriterUndoTests
{
    [TestMethod]
    public void UnlockingRoomsUndoesAsOneStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var level = editor.Level;

        level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1");

        var first = level.Rooms[0];
        var second = level.Rooms[1];
        var open = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 2");

        level.Rooms[2] = open;
        first.Properties.Locked = true;
        second.Properties.Locked = true;

        EditorActions.UnlockRooms([first, second, open]);

        Assert.IsFalse(first.Properties.Locked);
        Assert.IsFalse(second.Properties.Locked);

        editor.UndoManager.Undo();

        Assert.IsTrue(level.Rooms[0].Properties.Locked);
        Assert.IsTrue(level.Rooms[1].Properties.Locked);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.IsFalse(level.Rooms[0].Properties.Locked);
        Assert.IsFalse(level.Rooms[1].Properties.Locked);
    }

    [TestMethod]
    public void UnlockingUnlockedRoomsPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();

        EditorActions.UnlockRooms([editor.SelectedRoom]);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AutoSkyboxOnInvisibleTextureUndoesTheFlag()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        editor.Configuration.UI_AutoSwitchRoomToOutsideOnAppliedInvisibleTexture = true;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        EditorActions.ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, texture);

        Assert.IsTrue(room.Properties.FlagHorizon);

        // The texture application holds its own geometry step; the flag is the newest step.
        editor.UndoManager.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.IsTrue(room.Properties.FlagHorizon);
    }

    [TestMethod]
    public void AutoSkyboxPushesOnlyOnceForARoom()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        editor.Configuration.UI_AutoSwitchRoomToOutsideOnAppliedInvisibleTexture = true;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        EditorActions.ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, texture, disableUndo: true);
        EditorActions.ApplyTexture(room, new VectorInt2(4, 3), SectorFace.Floor, texture, disableUndo: true);

        editor.UndoManager.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }
}
