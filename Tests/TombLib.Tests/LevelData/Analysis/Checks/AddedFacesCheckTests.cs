using System.Collections.Immutable;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check that names the faces that extensions added, and what the games show differently of them.</summary>
[TestClass]
public class AddedFacesCheckTests
{
    private static readonly ImmutableArray<AddedFaceCorner> s_square = [new(0, 0), new(0, 1024), new(1024, 1024), new(1024, 0)];

    [TestMethod]
    public void ARoomIsOneInformation_WithTheNamesOfTheExtensions()
    {
        Level level = OneRoom(TRVersion.Game.TR4, out Room room);

        Assert.AreEqual(0, Run(level).Length);

        Add(room, 1, 1, "test.rubble", "Rubble", [new(0, 1, 2)]);
        LevelFinding finding = Run(level).Single();

        Assert.AreEqual((LevelFindingSeverity.Information, room, null), (finding.Severity, finding.Room, finding.Sector));
        Assert.AreEqual("This room has 1 face that was added by 'Rubble'. Nothing collides with added faces.", finding.Message.ToString());
        Assert.AreEqual("AddedFaces.Faces", finding.Id, "The message is put together of several texts and can still be ignored.");

        Add(room, 2, 1, "test.rubble", "Rubble", [new(0, 1, 2), new(0, 2, 3)]);
        Add(room, 2, 1, "test.dunes", string.Empty, [new(0, 1, 2)]);
        Add(room, 2, 2, "test.dunes", string.Empty, [new(0, 1, 2)], SurfaceHalf.Main);

        finding = Run(level).Single();

        Assert.AreEqual("This room has 5 faces that were added by 'Rubble' (3), 'test.dunes' (2). 1 of them is not drawn, because the sector does not have the face any more that it belongs to. Nothing collides with added faces.",
            finding.Message.ToString());
        Assert.AreEqual("AddedFaces.Faces", finding.Id);

        room.Properties.Hidden = true;
        Assert.AreEqual(0, Run(level).Length, "The compilers do not write the room.");
    }

    [TestMethod]
    [DataRow(false, 512, 0)]
    [DataRow(false, 513, 1)]
    [DataRow(true, 512, 0)]
    [DataRow(true, 513, 1)]
    public void ACornerFarOutOfTheRoomIsAWarningAtItsSector(bool isAbove, int distance, int expected)
    {
        Level level = OneRoom(TRVersion.Game.TR4, out Room room);

        int offset = isAbove ? room.Sectors[2, 3].Ceiling.XnZn + distance : -distance;

        Add(room, 2, 1, "test.rubble", "Rubble", [new(0, 1, 2)]);
        room.Sectors[2, 3].Looks.AddFaces(new AddedFaceGroup("test.rubble", new AddedFaceTarget(SectorFace.Floor), [.. s_square.SetItem(0, new(0, 0) { OffsetY = (short)offset })], [new(0, 1, 2)]));
        room.Rebuild(relight: false);

        LevelFinding[] warnings = [.. Run(level).Where(static finding => finding.Severity == LevelFindingSeverity.Warning)];

        Assert.AreEqual(expected, warnings.Length);

        if (expected > 0)
        {
            Assert.AreEqual(new VectorInt2(2, 3), warnings[0].Sector);
            StringAssert.StartsWith(warnings[0].Message.ToString(), "Added faces of sector (2, 3) reach more than half a sector out of the box");
        }
    }

    [TestMethod]
    public void SeveralSectorsAreOneWarning_WithAPlaceForEach()
    {
        Level level = OneRoom(TRVersion.Game.TR4, out Room room);
        ImmutableArray<AddedFaceCorner> high = [.. s_square.SetItem(0, new(0, 0) { OffsetY = short.MaxValue })];

        foreach (VectorInt2 sector in new VectorInt2[] { new(3, 1), new(2, 4) })
        {
            room.GetSector(sector).Looks.AddFaces(new AddedFaceGroup("test.rubble", new AddedFaceTarget(SectorFace.Floor), high, [new(0, 1, 2), new(0, 2, 3)]));
            room.GetSector(sector).Looks.AddFaces(new AddedFaceGroup("test.rubble", new AddedFaceTarget(SectorFace.Ceiling), high, [new(2, 1, 0)]));
        }

        room.Rebuild(relight: false);

        LevelFinding warning = Run(level).Single(static finding => finding.Severity == LevelFindingSeverity.Warning);

        Assert.AreEqual(new VectorInt2(2, 4), warning.Sector);
        StringAssert.StartsWith(warning.Message.ToString(), "Added faces of 2 sectors reach");
        Assert.AreEqual("AddedFaces.FarInSector", warning.Id, "Whoever ignores the message of one sector ignores that of several too.");
        CollectionAssert.AreEqual(new[] { "(2, 4) floor, ceiling", "(3, 1) floor, ceiling" }, warning.Places.Select(static place => $"({place.Sector!.Value.X}, {place.Sector.Value.Y}) {place.Text}").ToArray());
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.UVRotate, 1)]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.Frames, 0)]
    [DataRow(TRVersion.Game.TR2, AnimatedTextureAnimationType.UVRotate, 0)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.Video, 1)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.UVRotate, 1)]
    public void PartsOfAMovingPictureAreAWarning_AndAWholeOneIsNot(TRVersion.Game game, AnimatedTextureAnimationType kind, int expected)
    {
        Level level = OneRoom(game, out Room room);
        TextureArea tile = room.Sectors[1, 1].GetFaceTexture(SectorFace.Floor);

        level.Settings.AnimatedTextureSets.Add(new AnimatedTextureSet
        {
            AnimationType = kind,
            Frames = [new AnimatedTextureFrame { Texture = tile.Texture, TexCoord0 = tile.TexCoord0, TexCoord1 = tile.TexCoord1, TexCoord2 = tile.TexCoord2, TexCoord3 = tile.TexCoord3 }]
        });

        Add(room, 1, 1, "test.whole", "Whole", [new(0, 1, 2, 3)]);
        Assert.AreEqual(1, Run(level).Length);

        room.Sectors[2, 1].Looks.AddFaces(new AddedFaceGroup("test.part", new AddedFaceTarget(SectorFace.Floor), [new(0, 0), new(0, 512), new(512, 512), new(512, 0)], [new(0, 1, 2, 3)]));
        room.Rebuild(relight: false);

        LevelFinding[] warnings = [.. Run(level).Where(static finding => finding.Severity == LevelFindingSeverity.Warning)];
        Assert.AreEqual(expected, warnings.Length);

        if (expected > 0)
            Assert.AreEqual(new VectorInt2(2, 1), warnings[0].Sector);
    }

    [TestMethod]
    public void AFaceWithoutATexture_CountsOnlyWhereItShows()
    {
        Level level = OneRoom(TRVersion.Game.TR4, out Room room);

        foreach (int x in new[] { 1, 2, 3 })
            room.Sectors[x, 1].SetFaceTexture(SectorFace.Floor, TextureArea.None);

        ImmutableArray<AddedFacePolygon> halves = [new(0, 1, 2), new(0, 2, 3)];

        // The parts of the first one all have a texture, and one part of the second one shows that of the sector.
        room.Sectors[1, 1].Looks.AddFaces(new AddedFaceGroup("test.own", new AddedFaceTarget(SectorFace.Floor), s_square, halves, [FaceTextures.Tile, FaceTextures.Tile]) { CoversFace = true });
        room.Sectors[2, 1].Looks.AddFaces(new AddedFaceGroup("test.own", new AddedFaceTarget(SectorFace.Floor), s_square, halves, [FaceTextures.Tile, TextureArea.None]) { CoversFace = true });
        room.Sectors[3, 1].Looks.AddFaces(new AddedFaceGroup("test.own", new AddedFaceTarget(SectorFace.Floor), s_square, halves, [FaceTextures.Tile, FaceTextures.Tile]));
        room.Rebuild(relight: false);

        CollectionAssert.AreEqual(new VectorInt2[] { new(2, 1), new(3, 1) }, new UntexturedCheck().Run(level).Single().Places.Select(static place => place.Sector).ToArray());
    }

    private static LevelFinding[] Run(Level level)
        => [.. new AddedFacesCheck().Run(level)];

    private static Level OneRoom(TRVersion.Game game, out Room room)
    {
        var builder = new LevelBuilder(game);
        room = builder.AddRoom("Room", 6, 6).Room;

        return FaceTextures.Fill(builder.Build());
    }

    private static void Add(Room room, int x, int z, string id, string name, ImmutableArray<AddedFacePolygon> faces, SurfaceHalf? half = null)
    {
        room.Sectors[x, z].Looks.AddFaces(new AddedFaceGroup(id, new AddedFaceTarget(SectorFace.Floor, half), s_square, faces) { ExtensionName = name });
        room.Rebuild(relight: false);
    }
}
