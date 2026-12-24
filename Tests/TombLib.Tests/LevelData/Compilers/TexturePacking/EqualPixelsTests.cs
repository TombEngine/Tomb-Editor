using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>
/// Both texture managers put areas that look the same on the page once. Areas of one color hold the same pixels in the same order whatever their shape is, but a face keeps its size, so
/// only areas of the same shape can share a place.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EqualPixelsTests
{
    private static readonly ColorC s_color = new(200, 40, 40);

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AreasOfOneColorWithAnotherShapeKeepTheirOwnPlace(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        Rectangle2[] areas = [new(0, 0, 32, 32), new(64, 0, 128, 16), new(0, 64, 16, 128)];

        (ImageC page, IReadOnlyList<Rectangle2> places) = LayOut(level, areas);

        for (int i = 0; i < areas.Length; i++)
        {
            Rectangle2 place = places[i];

            for (int y = (int)place.Y0 + 1; y < (int)place.Y1 - 1; y++)
            {
                for (int x = (int)place.X0 + 1; x < (int)place.X1 - 1; x++)
                    Assert.AreEqual(s_color, page.GetPixel(x, y), $"The area {areas[i]} shows another texture at {x}, {y}.");
            }
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AreasWithTheSamePixelsAndShapeShareTheirPlace(TRVersion.Game version)
    {
        Level level = CreateLevel(version);

        (_, IReadOnlyList<Rectangle2> places) = LayOut(level, [new(0, 0, 32, 32), new(64, 0, 96, 32)]);

        Assert.AreEqual(places[0], places[1]);
    }

    // Tiles of 64 pixels in noise, with fields of one color in the corners that the tests use.
    private static Level CreateLevel(TRVersion.Game version)
    {
        var level = new Level();
        level.Settings.GameVersion = version;
        level.Settings.TexturePadding = 8;

        ImageC image = TexturePictures.ColoredTiles(256, 256, 4, seed: 5);
        Fill(image, new RectangleInt2(0, 0, 31, 31));
        Fill(image, new RectangleInt2(64, 0, 127, 31));
        Fill(image, new RectangleInt2(0, 64, 15, 127));

        level.Settings.Textures.Add(new MemoryTexture(level.Settings, "colors.png", image));

        return level;
    }

    private static void Fill(ImageC image, RectangleInt2 area)
    {
        for (int y = area.Y0; y <= area.Y1; y++)
        {
            for (int x = area.X0; x <= area.X1; x++)
                image.SetPixel(x, y, s_color);
        }
    }

    // Adds each area as a face of a room and gives the page with the place of each face on it, in pixels.
    private static (ImageC Page, IReadOnlyList<Rectangle2> Places) LayOut(Level level, IEnumerable<Rectangle2> areas)
    {
        var reporter = new CollectingProgressReporter();
        var faces = areas.Select(area => new TextureArea
        {
            Texture = level.Settings.Textures[0],
            TexCoord0 = area.TopLeft,
            TexCoord1 = area.TopRight,
            TexCoord2 = area.BottomRight,
            TexCoord3 = area.BottomLeft
        }).ToList();

        if (level.Settings.GameVersion == TRVersion.Game.TombEngine)
        {
            var manager = new TombEngineTexInfoManager(level, reporter, 512);
            int[] faceIndices = [.. faces.Select(face => manager.AddTexture(new TextureRequest(face, TextureDestination.RoomOrAggressive, false)).TexInfoIndex)];
            manager.LayOutAllData();
            var textures = manager.GetObjectTextures();
            ImageC atlas = manager.RoomsAtlas.Single().ColorMap;

            return (atlas, [.. faceIndices.Select(index => Bounds(textures[index].TexCoordFloat.Select(corner => corner * new Vector2(atlas.Width, atlas.Height))))]);
        }

        var classicManager = new TexInfoManager(level, reporter, 256);
        int[] indices = [.. faces.Select(face => classicManager.AddTexture(new TextureRequest(face, TextureDestination.RoomOrAggressive, false)).TexInfoIndex)];
        classicManager.LayOutAllData(level.Settings.GameVersion);
        var infos = (System.Collections.IDictionary)CompilerStateText.RequiredField(classicManager, "_objectTextures");

        // The corners hold whole pixels in the upper byte.
        return (classicManager.RoomPages,
            [.. indices.Select(index => Bounds(((VectorInt2[])CompilerStateText.RequiredField(infos[index] ?? throw new AssertFailedException("The face has no texture info."), "TexCoord"))
                .Select(corner => new Vector2(corner.X, corner.Y) / 256.0f)))]);
    }

    private static Rectangle2 Bounds(IEnumerable<Vector2> corners)
        => new(corners.Aggregate(Vector2.Min), corners.Aggregate(Vector2.Max));
}
