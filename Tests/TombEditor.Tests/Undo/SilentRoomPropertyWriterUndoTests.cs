using Nickelony.Toolkit.MessageBox;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Texturing;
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

        editor.Service<LockedRooms>().Unlock([first, second, open]);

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
    public void AMoveThatUnlocksTheRoomFirst_IsTakenBackBeforeTheUnlock()
    {
        using var editor = UndoTestSupport.CreateEditor();
        Room room = editor.SelectedRoom;
        VectorInt3 before = room.Position;

        room.Properties.Locked = true;

        var commands = new RoomInteractiveCommands(
            editor.Service<ISelectionService>(),
            editor.Service<INotificationService>(),
            editor.Service<ILevelDocument>(),
            editor.Service<LockedRooms>(),
            editor.Service<UserRoomServices>(),
            editor.Service<RoomShapeServices>(),
            editor.Service<RoomPropertyServices>(),
            editor.Service<RoomSelectionServices>(),
            static _ => MessageBoxOutcome.Yes);

        commands.MoveSelected(new VectorInt3(1, 0, 0));

        VectorInt3 moved = room.Position;

        Assert.AreNotEqual(before, moved);
        Assert.IsFalse(room.Properties.Locked);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, room.Position);
        Assert.IsFalse(room.Properties.Locked);

        editor.UndoManager.Undo();

        Assert.IsTrue(room.Properties.Locked);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();
        editor.UndoManager.Redo();

        Assert.AreEqual(moved, room.Position);
        Assert.IsFalse(room.Properties.Locked);
    }

    [TestMethod]
    public void UnlockingUnlockedRoomsPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();

        editor.Service<LockedRooms>().Unlock([editor.SelectedRoom]);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AutoSkyboxOnInvisibleTextureUndoesTheFlag()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        _ = editor.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        editor.Service<FaceTexturing>().ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, texture);

        Assert.IsTrue(room.Properties.FlagHorizon);

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        // One undo restores the texture and the flag.
        editor.UndoManager.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsNull(room.GetSector(new VectorInt2(3, 3)).GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.AreSame(TextureInvisible.Instance, room.GetSector(new VectorInt2(3, 3)).GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void AutoSkyboxOnTexturizeAllUndoesTheFlagWithTheTextures()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        _ = editor.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        editor.Service<FaceTexturing>().TexturizeAll(room, SectorSelection.None, texture, SectorFaceType.Floor);

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsFalse(editor.UndoManager.UndoPossible);

        editor.UndoManager.Redo();

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void AutoSkyboxAppliedBeforeDoesNotAddAStep()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        _ = editor.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;
        room.Properties.FlagHorizon = true;

        editor.Service<FaceTexturing>().ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, new TextureArea { Texture = TextureInvisible.Instance });
        editor.UndoManager.Undo();

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void AutoSkyboxPushesOnlyOnceForARoom()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var room = editor.SelectedRoom;

        _ = editor.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        editor.Service<FaceTexturing>().ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, texture, disableUndo: true);
        editor.Service<FaceTexturing>().ApplyTexture(room, new VectorInt2(4, 3), SectorFace.Floor, texture, disableUndo: true);

        editor.UndoManager.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }
}
