using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// The normal map of a level texture in the TombEngine compiler: the one of its material comes first, then the custom bump map of the texture, and without either the bump levels of its
/// squares. A bump map that cannot be used is warned about, like the maps of a material.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CustomBumpMapTests
{
    private const int Size = 64;

    private static readonly ColorC s_flat = new(128, 128, 255);
    private static readonly ColorC s_bump = new(30, 60, 90);
    private static readonly ColorC s_material = new(90, 120, 150);

    private string _folder = string.Empty;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("te-bump-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheCustomBumpMapOfATextureIsItsNormalMap()
    {
        Write("bump.png", Size, s_bump);

        AssertNormalMap(s_bump, null);
    }

    [TestMethod]
    public void TheNormalMapOfTheMaterialGoesBeforeTheCustomBumpMap()
    {
        Write("bump.png", Size, s_bump);
        Write("wall_N.png", Size, s_material);

        AssertNormalMap(s_material, null);
    }

    [TestMethod]
    public void AMissingCustomBumpMapIsWarnedAbout()
        => AssertNormalMap(s_flat, "Custom bump map not found: " + Path.Combine(_folder, "bump.png"));

    [TestMethod]
    public void AnUnreadableCustomBumpMapIsWarnedAbout()
    {
        File.WriteAllText(Path.Combine(_folder, "bump.png"), "no picture");

        AssertNormalMap(s_flat, "Error while loading custom bump map: " + Path.Combine(_folder, "bump.png"));
    }

    [TestMethod]
    public void ACustomBumpMapOfAnotherSizeIsWarnedAbout()
    {
        Write("bump.png", Size / 2, s_bump);

        AssertNormalMap(s_flat, "has a custom bump map with a different size and was ignored.");
    }

    private void AssertNormalMap(ColorC expected, string? expectedWarning)
    {
        var level = new Level();
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        level.Settings.LevelFilePath = Path.Combine(_folder, "level.prj2");
        level.Settings.TexturePadding = 0;

        var texture = new MemoryTexture(level.Settings, Path.Combine(_folder, "wall.png"), Filled(Size, new ColorC(200, 200, 200)))
        {
            BumpPath = level.Settings.MakeRelative(Path.Combine(_folder, "bump.png"), VariableType.LevelDirectory)
        };

        texture.ResizeBumpMappingInfos(1, 1);
        level.Settings.Textures.Add(texture);

        var area = new Rectangle2(0, 0, Size, Size);
        var face = new TextureArea { Texture = texture, TexCoord0 = area.TopLeft, TexCoord1 = area.TopRight, TexCoord2 = area.BottomRight, TexCoord3 = area.BottomLeft };
        var reporter = new CollectingProgressReporter();
        var manager = new TombEngineTexInfoManager(level, reporter, 256);

        manager.AddTexture(new TextureRequest(face, TextureDestination.RoomOrAggressive, false) { SortingBlendMode = face.BlendMode });
        manager.LayOutAllData();

        ImageC normalMap = manager.RoomsAtlas.Single().NormalMap ?? throw new AssertFailedException("The atlas has a normal map.");
        var corner = manager.GetObjectTextures().Single().TexCoordFloat[0];

        ColorC actual = normalMap.GetPixel((int)(corner.X * normalMap.Width) + Size / 2, (int)(corner.Y * normalMap.Height) + Size / 2);

        Assert.AreEqual((expected.R, expected.G, expected.B), (actual.R, actual.G, actual.B));

        if (expectedWarning is null)
            Assert.AreEqual(0, reporter.Warnings.Count, string.Join(" ", reporter.Warnings));
        else
            StringAssert.Contains(reporter.Warnings.Single(), expectedWarning);
    }

    private void Write(string name, int size, ColorC color)
        => Filled(size, color).SaveToFile(Path.Combine(_folder, name));

    private static ImageC Filled(int size, ColorC color)
    {
        ImageC image = ImageC.CreateNew(size, size);
        image.Fill(color);

        return image;
    }
}
