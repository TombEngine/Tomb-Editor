using Nickelony.Toolkit.MessageBox;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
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
        using var workspace = Workspace.Create();
        var level = workspace.Level;

        level.Rooms[1] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1");

        var first = level.Rooms[0];
        var second = level.Rooms[1];
        var open = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 2");

        level.Rooms[2] = open;
        first.Properties.Locked = true;
        second.Properties.Locked = true;

        workspace.Get<LockedRooms>().Unlock([first, second, open]);

        Assert.IsFalse(first.Properties.Locked);
        Assert.IsFalse(second.Properties.Locked);

        workspace.Undo.Undo();

        Assert.IsTrue(level.Rooms[0].Properties.Locked);
        Assert.IsTrue(level.Rooms[1].Properties.Locked);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.IsFalse(level.Rooms[0].Properties.Locked);
        Assert.IsFalse(level.Rooms[1].Properties.Locked);
    }

    [TestMethod]
    public void AMoveThatUnlocksTheRoomFirst_IsTakenBackBeforeTheUnlock()
    {
        using var workspace = Workspace.Create();
        Room room = workspace.Room;
        VectorInt3 before = room.Position;

        room.Properties.Locked = true;

        var commands = new RoomInteractiveCommands(
            workspace.Get<ISelectionService>(),
            workspace.Get<INotificationService>(),
            workspace.Get<ILevelDocument>(),
            workspace.Get<LockedRooms>(),
            workspace.Get<RoomServices>(),
            workspace.Get<RoomSplitting>(),
            workspace.Get<RoomNames>(),
            workspace.Get<RoomPropertyServices>(),
            workspace.Get<RoomSelectionServices>(),
            static _ => MessageBoxOutcome.Yes);

        commands.MoveSelected(new VectorInt3(1, 0, 0));

        VectorInt3 moved = room.Position;

        Assert.AreNotEqual(before, moved);
        Assert.IsFalse(room.Properties.Locked);

        workspace.Undo.Undo();

        Assert.AreEqual(before, room.Position);
        Assert.IsFalse(room.Properties.Locked);

        workspace.Undo.Undo();

        Assert.IsTrue(room.Properties.Locked);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();
        workspace.Undo.Redo();

        Assert.AreEqual(moved, room.Position);
        Assert.IsFalse(room.Properties.Locked);
    }

    [TestMethod]
    public void UnlockingUnlockedRoomsPushesNothing()
    {
        using var workspace = Workspace.Create();

        workspace.Get<LockedRooms>().Unlock([workspace.Room]);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AutoSkyboxOnInvisibleTextureUndoesTheFlag()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        _ = workspace.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        workspace.Get<FaceTexturing>().ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, texture);

        Assert.IsTrue(room.Properties.FlagHorizon);

        Assert.IsTrue(workspace.Undo.UndoPossible);

        // One undo restores the texture and the flag.
        workspace.Undo.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsNull(room.GetSector(new VectorInt2(3, 3)).GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsTrue(workspace.Undo.RedoPossible);

        workspace.Undo.Redo();

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.AreSame(TextureInvisible.Instance, room.GetSector(new VectorInt2(3, 3)).GetFaceTexture(SectorFace.Floor).Texture);
        Assert.IsTrue(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void AutoSkyboxOnTexturizeAllUndoesTheFlagWithTheTextures()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        _ = workspace.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        workspace.Get<FaceTexturing>().TexturizeAll(room, SectorSelection.None, texture, SectorFaceType.Floor);

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.IsTrue(workspace.Undo.UndoPossible);

        workspace.Undo.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.IsFalse(workspace.Undo.RedoPossible);
    }

    [TestMethod]
    public void AutoSkyboxAppliedBeforeDoesNotAddAStep()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        _ = workspace.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;
        room.Properties.FlagHorizon = true;

        workspace.Get<FaceTexturing>().ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, new TextureArea { Texture = TextureInvisible.Instance });
        workspace.Undo.Undo();

        Assert.IsTrue(room.Properties.FlagHorizon);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void AutoSkyboxPushesOnlyOnceForARoom()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Room;

        _ = workspace.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var texture = new TextureArea { Texture = TextureInvisible.Instance };

        workspace.Get<FaceTexturing>().ApplyTexture(room, new VectorInt2(3, 3), SectorFace.Floor, texture, disableUndo: true);
        workspace.Get<FaceTexturing>().ApplyTexture(room, new VectorInt2(4, 3), SectorFace.Floor, texture, disableUndo: true);

        workspace.Undo.Undo();

        Assert.IsFalse(room.Properties.FlagHorizon);
        Assert.IsFalse(workspace.Undo.UndoPossible);
    }
}
