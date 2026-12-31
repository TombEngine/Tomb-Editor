using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>
/// Which texture info a TombEngine face gets when two of them show the same corners. That happens when a picture is there as two files and as a copy without a file: the files count as two textures, but each
/// of them is the same as the copy.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class MergedAreaOrderTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AFaceTakesTheTexInfoOfTheLaterFileAfterTwoMerges(bool fastMode)
    {
        var level = new Level();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        level.Settings.FastMode = fastMode;

        var manager = new TombEngineTexInfoManager(level, new CollectingProgressReporter(), 4096);
        WadTexture firstFile = CreateTexture("/textures/first.png");
        WadTexture secondFile = CreateTexture("/textures/second.png");
        WadTexture copy = CreateTexture(null);

        // Two opposite corners are at the top, so each file keeps the corner with which its face starts.
        FaceTexture first = Add(firstFile, new(16, 16), new(32, 24), new(48, 16), new(32, 48));
        FaceTexture second = Add(secondFile, new(48, 16), new(32, 48), new(16, 16), new(32, 24));

        Assert.AreNotEqual(first.TexInfoIndex, second.TexInfoIndex);

        // The first larger area takes in those of both files, the next one takes in the first.
        Add(copy, new(8, 8), new(72, 8), new(72, 72), new(8, 72));
        Add(copy, new(0, 0), new(128, 0), new(128, 128), new(0, 128));

        FaceTexture last = Add(copy, new(16, 16), new(32, 24), new(48, 16), new(32, 48));

        Assert.AreEqual(second.TexInfoIndex, last.TexInfoIndex);
        Assert.AreEqual(2, last.Rotation);

        FaceTexture Add(WadTexture texture, Vector2 corner0, Vector2 corner1, Vector2 corner2, Vector2 corner3)
        {
            var area = new TextureArea { Texture = texture, TexCoord0 = corner0, TexCoord1 = corner1, TexCoord2 = corner2, TexCoord3 = corner3 };
            return manager.AddTexture(new TextureRequest(area, TextureDestination.Static, IsForTriangle: false));
        }
    }

    private static WadTexture CreateTexture(string? path)
        => new(TexturePictures.ColoredTiles(128, 128, 32, seed: 3)) { AbsolutePath = path ?? string.Empty };
}
