using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>
/// The check for faces without a texture: it names the sector and the faces that the compilers leave out, one finding for a room with no texture at all, and passes faces that are
/// invisible on purpose, stored textures of faces that are not drawn, and hidden rooms.
/// </summary>
[TestClass]
public class UntexturedCheckTests
{
    [TestMethod]
    public void AFaceThatAReshapeMakesIsFoundAtItsSector_AndATexturedRoomPasses()
    {
        Level level = OneRoom(out RoomBuilder room);
        FaceTextures.Fill(level);

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count());

        room.Floor(new RectangleInt2(2, 2, 2, 2), 512);
        room.Room.Rebuild(relight: false);

        LevelFinding[] findings = [.. new UntexturedCheck().Run(level)];

        Assert.IsTrue(findings.Length > 0, "The raised floor has new sides.");
        Assert.IsTrue(findings.All(finding => finding.Room == room.Room && finding.Severity == LevelFindingSeverity.Warning && finding.Suggestion is not null));

        SectorFaceIdentity[] untextured = [.. room.Room.RoomGeometry.VertexRangeLookup.Keys
            .Where(face => room.Room.Sectors[face.Position.X, face.Position.Y].GetFaceTexture(face.Face).Texture is null)];

        CollectionAssert.AreEquivalent(untextured.Select(static face => (VectorInt2?)face.Position).Distinct().ToArray(), findings.Select(static finding => finding.Sector).ToArray());

        foreach (SectorFaceIdentity face in untextured)
        {
            string name = char.ToLowerInvariant(face.Face.ToString()[0]) + face.Face.ToString()[1..];

            StringAssert.Contains(findings.Single(finding => finding.Sector == face.Position).Message, name);
        }
    }

    [TestMethod]
    public void AFaceThatIsInvisibleOnPurposePasses_AndATextureLeftOnAFaceThatIsNotDrawnDoesNotCount()
    {
        Level level = OneRoom(out RoomBuilder room);
        FaceTextures.Fill(level);
        room.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count());

        room.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.AreEqual(new VectorInt2(1, 1), finding.Sector);
        StringAssert.Contains(finding.Message, "floor");
    }

    [TestMethod]
    public void ARoomWithoutAnyTextureIsOneFindingOfTheRoom_AndAHiddenRoomIsNone()
    {
        Level level = OneRoom(out RoomBuilder room);

        LevelFinding finding = new UntexturedCheck().Run(level).Single();

        Assert.AreSame(room.Room, finding.Room);
        Assert.IsNull(finding.Sector);
        StringAssert.Contains(finding.Message, room.Room.RoomGeometry.VertexRangeLookup.Count + " faces");

        room.Room.Properties.Hidden = true;

        Assert.AreEqual(0, new UntexturedCheck().Run(level).Count(), "The compilers do not write a hidden room.");
    }

    private static Level OneRoom(out RoomBuilder room)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        room = builder.AddRoom("Room", 5, 5);

        return builder.Build();
    }
}
