using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// What comes out where a sector is made out of another one: by a copy, by taking over the geometry of another sector, by turning and mirroring, and by an undo of a change of rooms. The order
/// of the textures counts everywhere, because it is the order of the faces in a compiled level.
/// </summary>
[TestClass]
public sealed class SectorCopyTests
{
    private const int GoldenSeeds = 12;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "Goldens");

    private static readonly SectorFace[] s_someFaces = [SectorFace.Wall_NegativeX_QA, SectorFace.Ceiling, SectorFace.Wall_Diagonal_Middle, SectorFace.Floor];

    [TestMethod]
    public void EachWayMakesTheSectorsThatTheGoldenSays()
    {
        CatalogSetup.EnsureLoaded();

        IEnumerable<string> lines = Enumerable.Range(0, GoldenSeeds).SelectMany(SectorCopies.Run).GroupBy(static copies => copies.Way)
            .Select(static ways => $"{ways.Key}: {TextChecksum.OfLines(ways.SelectMany(static copies => copies.Sectors))}");

        Golden.Verify(s_goldenFolder, "SectorCopies", string.Join("\n", lines));
    }

    // The sector that takes over the geometry keeps the places that its textures have in the order, and new ones come behind them.
    [TestMethod]
    public void TakingOverTheGeometry_KeepsTheOrderOfTheFacesThatHadTextures()
    {
        Level level = CreateLevel();
        Sector source = CreateSector(level, s_someFaces);
        Sector target = CreateSector(level, SectorFace.Floor, SectorFace.Ceiling);

        target.ReplaceGeometry(level, source);

        Assert.AreEqual("Floor Ceiling Wall_NegativeX_QA Wall_Diagonal_Middle", OrderOf(target));
        Assert.IsTrue(target.HasSameGeometry(source));
        Assert.AreEqual(string.Join(' ', s_someFaces), OrderOf(source.Clone()));
    }

    // A paste from another level: a face whose texture the level does not have keeps the one it has.
    [TestMethod]
    public void TakingOverTheGeometry_LeavesOutTheTexturesThatTheLevelLacks_AndACopyDoesNot()
    {
        Level level = CreateLevel();
        Sector source = CreateSector(CreateLevel("other.png"), s_someFaces);
        Sector target = CreateSector(level, SectorFace.Floor, SectorFace.Wall_PositiveX_WS);
        source.SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);

        TextureArea floor = target.GetFaceTexture(SectorFace.Floor);
        target.ReplaceGeometry(level, source);

        Assert.AreEqual("Floor Ceiling", OrderOf(target));
        Assert.AreEqual(floor, target.GetFaceTexture(SectorFace.Floor));
        Assert.AreEqual(string.Join(' ', s_someFaces), OrderOf(source.Clone()));
    }

    // A copy of a sector of another level knows the area, but not the texture. A face without a texture can have an area too, and it is taken over with it.
    [TestMethod]
    public void TakingOverTheGeometry_KeepsTheTextureWhereTheNewOneIsUnknown_ButNotWhereThereIsNone()
    {
        Level level = CreateLevel();
        Sector source = CreateSector(level, SectorFace.Floor);
        Sector target = CreateSector(level, SectorFace.Floor, SectorFace.Ceiling, SectorFace.Wall_PositiveX_WS, SectorFace.Wall_PositiveX_QA);
        TextureArea floor = target.GetFaceTexture(SectorFace.Floor);
        TextureArea emptied = floor with { Texture = null };

        source.SetFaceTexture(SectorFace.Floor, floor with { Texture = UnknownTexture.Instance });
        source.SetFaceTexture(SectorFace.Wall_PositiveX_QA, emptied);
        source.SetFaceTexture(SectorFace.Wall_PositiveX_WS, TextureArea.Invisible);
        target.ReplaceGeometry(level, source);

        Assert.AreEqual(floor, target.GetFaceTexture(SectorFace.Floor));
        Assert.AreEqual(TextureArea.None, target.GetFaceTexture(SectorFace.Ceiling));
        Assert.AreEqual(TextureArea.Invisible, target.GetFaceTexture(SectorFace.Wall_PositiveX_WS));
        Assert.AreEqual(emptied, target.GetFaceTexture(SectorFace.Wall_PositiveX_QA));
    }

    // Where a sector folds or has splits, the walls and the halves change places; after a whole turn, and after two mirrors, everything is back.
    [TestMethod]
    public void FourQuarterTurnsAndTwoMirrorsGiveASectorBack()
    {
        Level level = CreateLevel();
        var random = new RandomRooms(3, maxSplits: 2);
        int folded = 0;

        for (int i = 0; i < 300; i++)
        {
            var sector = new Sector(0, Room.DefaultHeight);
            random.Shape(sector);
            sector.ExtraFloorSplits.AddRange(Enumerable.Repeat(0, 2 - sector.ExtraFloorSplits.Count).Select(static height => new SectorSplit(height)));
            sector.ExtraCeilingSplits.AddRange(Enumerable.Repeat(0, 2 - sector.ExtraCeilingSplits.Count).Select(static height => new SectorSplit(height)));
            random.Texture(sector, level.Settings.Textures);
            Sector before = sector.Clone();

            for (int quarter = 0; quarter < 4; quarter++)
                sector.Transform(new RectTransformation { QuadrantRotation = 1 });

            Assert.IsTrue(sector.HasSameGeometry(before), "Four quarter turns of " + SectorText.Describe(before));

            for (int mirror = 0; mirror < 2; mirror++)
                sector.Transform(new RectTransformation { MirrorX = true }, oldFaceIsTriangle: static face => face.IsWall() ? FaceShape.Quad : FaceShape.Triangle);

            Assert.IsTrue(sector.HasSameGeometry(before), "Two mirrors of " + SectorText.Describe(before));
            folded += before.Floor.IsQuad ? 0 : 1;
        }

        Assert.IsTrue(folded is > 100 and < 290, $"{folded} of the floors fold.");
    }

    [TestMethod]
    public void ACopyHasNothingInCommonWithItsSource()
    {
        Level level = CreateLevel();
        Sector source = CreateSector(level, s_someFaces);
        source.ExtraFloorSplits.Add(new SectorSplit(-256));
        source.ExtraCeilingSplits.Add(new SectorSplit(8192));
        string before = Describe(source);
        Sector copy = source.Clone();
        Sector target = CreateSector(level, SectorFace.Floor);
        target.ReplaceGeometry(level, source);

        Change(copy);
        Change(target);

        Assert.AreEqual(before, Describe(source));

        string Describe(Sector sector)
            => $"{SectorText.Describe(sector)}, {SectorText.DescribeTextures(sector, level.Settings.Textures)}";
    }

    private static void Change(Sector sector)
    {
        sector.ExtraFloorSplits[0].XnZp += Level.FullClickHeight;
        sector.ExtraCeilingSplits[0].XnZp += Level.FullClickHeight;
        sector.ExtraFloorSplits.Add(new SectorSplit(0));
        sector.SetFaceTexture(SectorFace.Floor, TextureArea.None);
        sector.SetFaceTexture(SectorFace.Ceiling, TextureArea.Invisible);
        sector.Floor.XnZp += Level.FullClickHeight;
    }

    private static Level CreateLevel(string texture = "texture.png")
    {
        Level level = Level.CreateSimpleLevel();
        level.Settings.Textures.Add(new LevelTexture(level.Settings, texture));

        return level;
    }

    // A sector with a texture of its own on each of the faces, set in their order.
    private static Sector CreateSector(Level level, params SectorFace[] faces)
    {
        var sector = new Sector(0, Room.DefaultHeight);

        foreach (SectorFace face in faces)
        {
            Vector2 start = new((int)face, 0.0f);

            sector.SetFaceTexture(face, new TextureArea
            {
                Texture = level.Settings.Textures[0],
                TexCoord0 = start,
                TexCoord1 = start + new Vector2(64.0f, 0.0f),
                TexCoord2 = start + new Vector2(64.0f, 64.0f),
                TexCoord3 = start + new Vector2(0.0f, 64.0f)
            });
        }

        return sector;
    }

    private static string OrderOf(Sector sector)
        => string.Join(' ', sector.GetFaceTextures().Keys);
}
