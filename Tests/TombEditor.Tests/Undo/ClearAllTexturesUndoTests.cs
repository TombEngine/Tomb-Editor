using System.Numerics;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.RoomStructureUndo;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Clearing the textures of the whole level is one undo step that covers every room, not only the selected one.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ClearAllTexturesUndoTests
{
    [TestMethod]
    public void ClearAllTexturesInLevelUndoRestoresTheTexturesOfEveryRoomInOneStep()
    {
        using var workspace = Workspace.Create();
        var level = workspace.Level;
        var texture = new InMemoryTexture(level.Settings, "clear.png");

        level.Settings.Textures.Add(texture);

        var selected = level.Rooms[0];
        var other = new Room(level, 6, 6, Vector3.Zero, "Other") { Position = new VectorInt3(30, 0, 30) };

        level.Rooms[1] = other;
        selected.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, Textured(texture, 0.0f));
        selected.Sectors[4, 3].SetFaceTexture(SectorFace.Ceiling, Textured(texture, 64.0f));
        other.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, Textured(texture, 0.0f));
        other.Sectors[2, 2].SetFaceTexture(SectorFace.Floor_Triangle2, Textured(texture, 32.0f));
        other.Sectors[1, 3].SetFaceTexture(SectorFace.Ceiling, Textured(texture, 64.0f));
        workspace.Selection.SelectRooms([selected]);

        var before = LevelFingerprint.Of(level);

        workspace.Get<FaceTexturing>().ClearAll(level);

        var after = LevelFingerprint.Of(level);

        Assert.AreNotEqual(before, after, "The command did not clear the textures.");
        Assert.IsTrue(other.Sectors[2, 2].GetFaceTexture(SectorFace.Floor).Texture is null);

        for (int round = 0; round < 2; round++)
        {
            workspace.Undo.Undo();
            Assert.AreEqual(before, LevelFingerprint.Of(level), $"Undo (round {round + 1}) did not restore the textures.");
            Assert.IsFalse(workspace.Undo.UndoPossible, "The command pushed more than one undo step.");

            workspace.Undo.Redo();
            Assert.AreEqual(after, LevelFingerprint.Of(level), $"Redo (round {round + 1}) did not clear the textures again.");
        }
    }

    [TestMethod]
    public void ClearAllTexturesDoesNotSwitchRoomsToASkyboxAndIsOneStep()
    {
        using var workspace = Workspace.Create();
        var level = workspace.Level;
        var texture = new InMemoryTexture(level.Settings, "skybox.png");

        level.Settings.Textures.Add(texture);

        var selected = level.Rooms[0];
        var other = new Room(level, 6, 6, Vector3.Zero, "Other") { Position = new VectorInt3(30, 0, 30) };

        level.Rooms[1] = other;
        selected.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, Textured(texture, 0.0f));
        other.Sectors[2, 2].SetFaceTexture(SectorFace.Floor, Textured(texture, 0.0f));
        workspace.Selection.SelectRooms([selected]);
        _ = workspace.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        var before = LevelFingerprint.Of(level);

        workspace.Get<FaceTexturing>().ClearAll(level);

        var after = LevelFingerprint.Of(level);

        Assert.IsFalse(selected.Properties.FlagHorizon || other.Properties.FlagHorizon, "Clearing a texture switched a room to a skybox.");

        for (int round = 0; round < 2; round++)
        {
            workspace.Undo.Undo();
            Assert.AreEqual(before, LevelFingerprint.Of(level), $"Undo (round {round + 1}) did not restore the textures.");
            Assert.IsFalse(selected.Properties.FlagHorizon || other.Properties.FlagHorizon);
            Assert.IsFalse(workspace.Undo.UndoPossible, "The command pushed more than one undo step.");

            workspace.Undo.Redo();
            Assert.AreEqual(after, LevelFingerprint.Of(level), $"Redo (round {round + 1}) did not repeat the command.");
        }
    }

    [TestMethod]
    public void ClearAllTexturesInRoomDoesNotSwitchTheRoomToASkybox()
    {
        using var workspace = Workspace.Create();
        var room = workspace.Level.Rooms[0];
        var texture = new InMemoryTexture(workspace.Level.Settings, "room.png");

        workspace.Level.Settings.Textures.Add(texture);
        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, Textured(texture, 0.0f));
        workspace.Selection.SelectRooms([room]);
        _ = workspace.Settings.SetAsync(InterfaceSettings.AutoSwitchRoomToOutsideOnAppliedInvisibleTexture, true).Result;

        CommandHandler.GetCommand("ClearAllTexturesInRoom").Execute(new CommandArgs(null, workspace.Get<LevelSession>()));

        Assert.IsTrue(room.Sectors[3, 3].GetFaceTexture(SectorFace.Floor).Texture is null, "The command did not clear the texture.");
        Assert.IsFalse(room.Properties.FlagHorizon, "Clearing a texture switched the room to a skybox.");
    }

    [TestMethod]
    public void ClearAllTexturesOfALevelWithoutTexturesPushesNothing()
    {
        using var workspace = Workspace.Create();

        workspace.Get<FaceTexturing>().ClearAll(workspace.Level);

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    [TestMethod]
    public void TextureApplicationUndoRestoresTheRoomItWasAppliedTo()
    {
        using var workspace = Workspace.Create();
        var level = workspace.Level;
        var texture = new InMemoryTexture(level.Settings, "apply.png");

        level.Settings.Textures.Add(texture);

        var selected = level.Rooms[0];
        var other = new Room(level, 6, 6, Vector3.Zero, "Other") { Position = new VectorInt3(30, 0, 30) };

        level.Rooms[1] = other;
        workspace.Selection.SelectRooms([selected]);

        var before = LevelFingerprint.Of(level);

        // The room that the texture goes to is not the selected room.
        workspace.Get<FaceTexturing>().ApplyTexture(other, new VectorInt2(2, 2), SectorFace.Floor, Textured(texture, 0.0f));

        Assert.AreNotEqual(before, LevelFingerprint.Of(level), "The texture was not applied.");

        workspace.Undo.Undo();

        Assert.AreEqual(before, LevelFingerprint.Of(level));
    }

    private static TextureArea Textured(Texture texture, float offset)
        => new()
        {
            Texture = texture,
            TexCoord0 = new Vector2(offset, offset),
            TexCoord1 = new Vector2(offset + 64.0f, offset),
            TexCoord2 = new Vector2(offset + 64.0f, offset + 64.0f),
            TexCoord3 = new Vector2(offset, offset + 64.0f),
            ParentArea = new Rectangle2(offset, offset, offset + 64.0f, offset + 64.0f)
        };

    /// <summary>A level texture whose image lives in memory; its path names no file.</summary>
    private sealed class InMemoryTexture : LevelTexture
    {
        public InMemoryTexture(LevelSettings settings, string path)
            : base(settings, path)
        {
            Image = ImageC.CreateNew(256, 256);
            LoadException = null;
        }
    }
}
