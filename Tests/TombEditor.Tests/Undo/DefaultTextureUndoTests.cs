using TestSupport;
using TombEditor.Commands;
using TombEditor.Rooms;
using TombEditor.Tests.RoomStructureUndo;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Utils;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Undo and redo of edits whose new faces get the default texture of the level (<see cref="LevelSettings.DefaultTexture"/>), also after the default texture changed in the meantime.
/// </summary>
[TestClass]
[DoNotParallelize]
public class DefaultTextureUndoTests
{
    [TestMethod]
    public void ARaisedFloor_LosesTheTexturesOfItsNewWallsWithTheUndo_AndGetsThemBackWithTheRedo()
    {
        using var scenario = new RoomStructureScenario();
        TextureArea texture = SetDefaultTexture(scenario);
        Room room = scenario.Room3;

        room.Rebuild(relight: false);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<SectorServices>().EditGeometry(room, new SectorRegion(new RectangleInt2(8, 8, 8, 8)), ArrowType.EntireFace, SectorVerticalPart.QA, 512, false));
        AssertAllFacesHave(room, texture);
    }

    [TestMethod]
    public void ANewRoom_KeepsItsTexturesThroughUndoAndRedo()
    {
        const int slot = 4;

        using var scenario = new RoomStructureScenario();
        TextureArea texture = SetDefaultTexture(scenario);

        scenario.AssertRoundTrip(() => scenario.Workspace.Get<NewRooms>().Make(slot));

        Room? room = scenario.Level.Rooms[slot];

        Assert.IsNotNull(room);
        AssertAllFacesHave(room, texture);

        // The redo brings the room back as it was, not as a new room would be now.
        scenario.Workspace.Undo.Undo();
        scenario.Level.Settings.DefaultTexture = TextureArea.None;
        scenario.Workspace.Undo.Redo();
        AssertAllFacesHave(room, texture);
    }

    private static TextureArea SetDefaultTexture(RoomStructureScenario scenario)
    {
        TextureArea texture = FaceTextures.Tile;

        scenario.Level.Settings.Textures.Add((LevelTexture)texture.Texture);
        scenario.Level.Settings.DefaultTexture = texture;
        return texture;
    }

    private static void AssertAllFacesHave(Room room, TextureArea texture)
    {
        Assert.AreNotEqual(0, room.Drawn.Faces.Count);

        foreach (RoomFace face in room.Drawn.Faces)
        {
            SectorFaceIdentity identity = face.SectorFace();

            Assert.AreEqual(texture, room.Drawn.TextureOf(face), $"The list, {face.Id}");
            Assert.AreEqual(texture, room.Sectors[identity.Position.X, identity.Position.Y].GetFaceTexture(identity.Face), $"The sector, {face.Id}");
        }
    }
}
