using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The texture and sprite packing of both compilers, driven directly with one set of faces and sprites and compared with goldens: which texture info
/// each face gets and how it is turned, the texture infos and animated textures as written, the pages and atlases (sizes and pixels) and the warnings.
/// The faces cover lookups of the same, turned and nested areas, merged parents, blend modes, alpha, bump mapping, group texturing, areas out of bounds
/// or too large, frame animations with their turned, mirrored and slightly moved variations, the remapping of wad textures onto animations, padding
/// of zero, the default and a wide one, and pages that overflow. The compiled output goldens lock the same code for the levels they compile; these reach
/// the corners those levels do not. The other scenes each have one subject and several engines and settings in one golden.
/// </summary>
/// <remarks>
/// The pixels come from plain copies inside <see cref="ImageC"/> and are the same on every platform, but for the animated UV pages of the classic
/// compiler, which GDI+ resamples: that case compares its other data everywhere and its pages with a golden per platform.
/// </remarks>
[TestClass]
[DoNotParallelize]
public partial class TexturePackingGoldenTests
{
    private const int TombEnginePageSize = 512;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Goldens");

    private static readonly PackingCase[] s_classicCases =
    [
        new("Tr4", TRVersion.Game.TR4, 8),
        new("Tr4NoPadding", TRVersion.Game.TR4, 0),
        new("Tr4WidePadding", TRVersion.Game.TR4, 32),
        new("Tr4Aggressive", TRVersion.Game.TR4, 8, Aggressive: true),
        new("Tr4FastMode", TRVersion.Game.TR4, 8, FastMode: true),
        new("Tr4UvRotate", TRVersion.Game.TR4, 8, UvRotate: true),
        new("Tr3", TRVersion.Game.TR3, 8),
        new("Tr2", TRVersion.Game.TR2, 8),
        new("Tr5", TRVersion.Game.TR5, 8)
    ];

    private static readonly PackingCase[] s_tombEngineCases =
    [
        new("TombEngine", TRVersion.Game.TombEngine, 8),
        new("TombEngineNoPadding", TRVersion.Game.TombEngine, 0),
        new("TombEngineWidePadding", TRVersion.Game.TombEngine, 32),
        new("TombEngineFastMode", TRVersion.Game.TombEngine, 8, FastMode: true),
        new("TombEngineUvRotate", TRVersion.Game.TombEngine, 8, UvRotate: true)
    ];

    private static readonly int[] s_spritePaddings = [0, 8, 32];

    private enum Target
    {
        Room,
        Moveable,
        Static
    }

    public static IEnumerable<object[]> ClassicCases
        => s_classicCases.Select(packingCase => new object[] { packingCase.Name });

    public static IEnumerable<object[]> TombEngineCases
        => s_tombEngineCases.Select(packingCase => new object[] { packingCase.Name });

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DynamicData(nameof(ClassicCases), DynamicDataSourceType.Property)]
    public void TheClassicTexturePackingIsWhatTheGoldenSays(string caseName)
    {
        PackingCase packingCase = s_classicCases.Single(candidate => candidate.Name == caseName);
        (string portable, _) = Invariant.InInvariantCulture(() => DescribeClassic(packingCase));

        Golden.Verify(s_goldenFolder, caseName + ".packing", portable);
    }

    [TestMethod]
    public void TheClassicAnimatedUvPagesAreWhatThePlatformGoldenSays()
    {
        PackingCase packingCase = s_classicCases.Single(candidate => candidate.UvRotate);
        (_, string pages) = Invariant.InInvariantCulture(() => DescribeClassic(packingCase));

        Golden.VerifyForPlatform(s_goldenFolder, packingCase.Name + ".packing.pages", pages);
    }

    [TestMethod]
    [DynamicData(nameof(TombEngineCases), DynamicDataSourceType.Property)]
    public void TheTombEngineTexturePackingIsWhatTheGoldenSays(string caseName)
    {
        PackingCase packingCase = s_tombEngineCases.Single(candidate => candidate.Name == caseName);

        Golden.Verify(s_goldenFolder, caseName + ".packing", Invariant.InInvariantCulture(() => DescribeTombEngine(packingCase)));
    }

    [TestMethod]
    public void TheClassicSpritePagesAreWhatTheGoldenSays()
    {
        var text = new StringBuilder();
        List<WadTexture> sprites = Sprites();
        var allocator = new SpriteAllocator(new ClassicSpritePackingRules());
        var ids = new List<int>();

        foreach (WadTexture sprite in sprites)
            ids.Add(allocator.GetOrAllocateTextureID(sprite));

        ids.Add(allocator.GetOrAllocateTextureID(new SpriteAllocator.TextureView(sprites[2], new RectangleInt2(8, 8, 40, 40))));
        text.AppendLine("ids: " + string.Join(" ", ids.Select(id => Invariant.I(id))));

        List<ImageC> pages = allocator.PackTextures();
        text.AppendLine("pages: " + Invariant.I(pages.Count));

        foreach (ImageC page in pages)
            text.AppendLine("  " + Pixels(page));

        foreach (int id in ids.Where(id => id >= 0).Distinct())
        {
            SpriteAllocator.Result placement = allocator.GetPackInfo(id);
            text.AppendLine("  " + Invariant.I(id) + " page " + Invariant.I(placement.OutputTextureID) + " at " + Position(placement.Pos));
        }

        Golden.Verify(s_goldenFolder, "Sprites.classic.packing", text.ToString());
    }

    [TestMethod]
    public void TheTombEngineSpriteAtlasesAreWhatTheGoldenSays()
    {
        var text = new StringBuilder();

        foreach (int padding in s_spritePaddings)
        {
            List<WadTexture> sprites = Sprites();
            var allocator = new SpriteAllocator(new TombEngineSpritePackingRules(TombEnginePageSize, padding));
            var ids = new List<int>();

            foreach (WadTexture sprite in sprites)
                ids.Add(allocator.GetOrAllocateTextureID(sprite));

            ids.Add(allocator.GetOrAllocateTextureID(new SpriteAllocator.TextureView(sprites[2], new RectangleInt2(8, 8, 40, 40))));
            text.AppendLine("== padding " + Invariant.I(padding) + " ==");
            text.AppendLine("ids: " + string.Join(" ", ids.Select(id => Invariant.I(id))));

            List<ImageC> atlases = allocator.PackTextures();
            text.AppendLine("atlases: " + Invariant.I(atlases.Count));

            foreach (ImageC atlas in atlases)
                text.AppendLine("  " + Pixels(atlas));

            foreach (int id in ids.Where(id => id >= 0).Distinct())
            {
                SpriteAllocator.Result placement = allocator.GetPackInfo(id);
                text.AppendLine("  " + Invariant.I(id) + " atlas " + Invariant.I(placement.OutputTextureID) + " at " + Position(placement.Pos));
            }
        }

        Golden.Verify(s_goldenFolder, "Sprites.tombengine.packing", text.ToString());
    }

    // The portable text of a classic case, and the pixels of its pages (which hold resampled GDI+ pictures when the case has an animated UV set).
    private static (string Portable, string Pages) DescribeClassic(PackingCase packingCase)
    {
        (string portable, string pages) = DescribeClassic(Scene.Create(packingCase));

        return (packingCase.UvRotate ? portable : portable + pages, pages);
    }

    private static (string Portable, string Pages) DescribeClassic(Scene scene)
    {
        var reporter = new CollectingProgressReporter();
        var manager = new TexInfoManager(scene.Level, reporter, 256);
        var text = new StringBuilder();

        text.AppendLine("faces:");

        foreach (Face face in scene.Faces)
        {
            TexInfoManager.Result result = manager.AddTexture(ClassicRequest(face));
            text.AppendLine("  " + face.Name + " -> " + Invariant.I(result.TexInfoIndex) + " turned " + Invariant.I(result.Rotation)
                + (result.ConvertToQuad ? " as quad" : string.Empty));
        }

        manager.LayOutAllData(scene.Level.Settings.GameVersion);

        text.AppendLine("texture infos: " + Invariant.I(manager.TexInfoCount));
        text.AppendLine("uv rotate sets: " + Invariant.I(manager.UvRotateCount));
        text.AppendLine("pages: rooms " + Invariant.I(manager.NumRoomPages) + " objects " + Invariant.I(manager.NumObjectsPages) + " bump "
            + Invariant.I(manager.NumBumpPages));
        WriteAnimatedTextures(text, manager.AnimatedTextures.Select(entry => (entry.Key.Name, (IEnumerable<int>)entry.Value.Select(index => (int)index))));
        WriteHex(text, "object textures as written", CompilerStateText.Written(writer => manager.WriteTextureInfos(writer, scene.Level)));
        WriteHex(text, "animated textures as written", CompilerStateText.Written(manager.WriteAnimatedTextures));
        WriteWarnings(text, reporter);

        var pages = new StringBuilder();
        pages.AppendLine("room pages: " + Pixels(manager.RoomPages));
        pages.AppendLine("object pages: " + Pixels(manager.ObjectsPages));
        pages.AppendLine("bump pages: " + Pixels(manager.BumpPages));

        return (text.ToString(), pages.ToString());
    }

    private static TextureRequest ClassicRequest(Face face)
        => new(face.Area, face.Target == Target.Room ? TextureDestination.RoomOrAggressive : TextureDestination.Object, face.Triangle) { TopmostAndUnpadded = face.Topmost };

    private static string DescribeTombEngine(PackingCase packingCase)
        => DescribeTombEngine(Scene.Create(packingCase));

    private static string DescribeTombEngine(Scene scene)
    {
        var reporter = new CollectingProgressReporter();
        var manager = new TombEngineTexInfoManager(scene.Level, reporter, TombEnginePageSize);
        var text = new StringBuilder();

        text.AppendLine("faces:");

        foreach (Face face in scene.Faces)
        {
            TextureDestination destination = face.Target switch
            {
                Target.Moveable => TextureDestination.Moveable,
                Target.Static => TextureDestination.Static,
                _ => TextureDestination.RoomOrAggressive
            };

            TombEngineTexInfoManager.Result result = manager.AddTexture(new TextureRequest(face.Area, destination, face.Triangle) { SortingBlendMode = face.Area.BlendMode });
            text.AppendLine("  " + face.Name + " -> " + Invariant.I(result.TexInfoIndex) + " turned " + Invariant.I(result.Rotation)
                + (result.Animated ? " animated" : string.Empty));
        }

        manager.LayOutAllData();

        text.AppendLine("texture infos: " + Invariant.I(manager.TexturesCount));
        text.AppendLine("uv rotate sets: " + Invariant.I(manager.UvRotateCount));
        WriteAnimatedTextures(text, manager.AnimatedTextures.Select(entry => (entry.Key.Name, (IEnumerable<int>)entry.Value)));
        WriteHex(text, "animated textures as written", CompilerStateText.Written(manager.WriteAnimatedTextures));
        text.AppendLine("object textures:");

        foreach (TombEngineTexInfoManager.ObjectTexture texture in manager.GetObjectTextures())
        {
            int corners = texture.IsForTriangle ? 3 : 4;
            text.AppendLine("  " + texture.Destination + " " + texture.BlendMode + " bump " + texture.BumpLevel + " atlas " + Invariant.I(texture.AtlasIndex)
                + " of " + Position(texture.AtlasDimensions) + " corners " + string.Join(" ", texture.TexCoord.Take(corners).Select(Position)) + " uv "
                + string.Join(" ", texture.TexCoordFloat.Take(corners).Select(uv => "(" + Exact(uv.X) + "," + Exact(uv.Y) + ")")));
        }

        WriteAtlases(text, "room", manager.RoomsAtlas);
        WriteAtlases(text, "moveable", manager.MoveablesAtlas);
        WriteAtlases(text, "static", manager.StaticsAtlas);
        WriteAtlases(text, "animated", manager.AnimatedAtlas);
        WriteWarnings(text, reporter);

        return text.ToString();
    }

    private static void WriteAnimatedTextures(StringBuilder text, IEnumerable<(string? Name, IEnumerable<int> Frames)> sets)
    {
        text.AppendLine("animated textures:");

        foreach ((string? name, IEnumerable<int> frames) in sets)
            text.AppendLine("  " + name + ": " + string.Join(" ", frames.Select(frame => Invariant.I(frame))));
    }

    private static void WriteAtlases(StringBuilder text, string title, List<TombEngineAtlas> atlases)
    {
        text.AppendLine(title + " atlases: " + Invariant.I(atlases.Count));

        foreach (TombEngineAtlas atlas in atlases)
        {
            text.AppendLine("  color " + Pixels(atlas.ColorMap));

            if (atlas.NormalMap is ImageC normal)
                text.AppendLine("  normal " + Pixels(normal));

            if (atlas.ORSHMap is ImageC orsh)
                text.AppendLine("  roughness, specular and height " + Pixels(orsh));

            if (atlas.EmissiveMap is ImageC emissive)
                text.AppendLine("  emissive " + Pixels(emissive));
        }
    }

    // The bytes in full, 32 to a line, so a change shows where it is.
    private static void WriteHex(StringBuilder text, string title, byte[] bytes)
    {
        text.AppendLine(title + ": " + Invariant.I(bytes.Length) + " bytes");

        for (int start = 0; start < bytes.Length; start += 32)
            text.AppendLine("  " + Convert.ToHexString(bytes, start, Math.Min(32, bytes.Length - start)).ToLowerInvariant());
    }

    private static void WriteWarnings(StringBuilder text, CollectingProgressReporter reporter)
    {
        text.AppendLine("warnings: " + Invariant.I(reporter.Warnings.Count));

        foreach (string warning in reporter.Warnings)
            text.AppendLine("  " + warning);
    }

    private static string Pixels(ImageC image)
        => Invariant.I(image.Width) + "x" + Invariant.I(image.Height) + " fnv=" + TextChecksum.Of(image.ToByteArray());

    private static string Position(VectorInt2 position)
        => "(" + Invariant.I(position.X) + "," + Invariant.I(position.Y) + ")";

    // The shortest text that reads back as the same float.
    private static string Exact(float value)
        => value.ToString("R", CultureInfo.InvariantCulture);

    // Sprites of many sizes: two too large for a classic page, one too large for the TombEngine atlas of the test, and one with the same pixels as
    // another, so its hash finds the first.
    private static List<WadTexture> Sprites()
    {
        List<WadTexture> sprites =
        [
            WadFixture.GradientTexture(16, 16, 1),
            WadFixture.GradientTexture(32, 16, 2),
            WadFixture.GradientTexture(64, 64, 3),
            WadFixture.GradientTexture(200, 100, 4),
            WadFixture.GradientTexture(200, 100, 5),
            WadFixture.GradientTexture(256, 256, 6),
            WadFixture.GradientTexture(300, 20, 7),
            WadFixture.GradientTexture(16, 16, 1),
            WadFixture.GradientTexture(100, 200, 8),
            WadFixture.GradientTexture(600, 10, 9),
            WadFixture.CheckerTexture(48, 48)
        ];

        return sprites;
    }

    private sealed record PackingCase(string Name, TRVersion.Game Version, int Padding, bool UvRotate = false, bool FastMode = false, bool Aggressive = false);

    private readonly record struct Face(string Name, TextureArea Area, Target Target = Target.Room, bool Triangle = false, bool Topmost = false);

    // The level settings of a case and the faces it adds, in order. Room faces use two level textures: a 256 pixel one with a hole of transparent
    // pixels and two bump mapped tiles, and a 512 pixel one whose tiles fill pages. Object faces use three wad textures; one holds a copy of a tile of
    // the first level texture that a frame animation covers.
    private sealed class Scene
    {
        public Scene(Level level, List<Face> faces)
        {
            Level = level;
            Faces = faces;
        }

        public Level Level { get; }

        public List<Face> Faces { get; }

        public static Scene Create(PackingCase packingCase)
        {
            var level = new Level();
            level.Settings.GameVersion = packingCase.Version;
            level.Settings.TexturePadding = packingCase.Padding;
            level.Settings.FastMode = packingCase.FastMode;
            level.Settings.AgressiveTexturePacking = packingCase.Aggressive;
            level.Settings.RemapAnimatedTextures = true;

            ImageC firstImage = TexturePictures.ColoredTiles(256, 256, 64, seed: 11);

            for (int y = 72; y < 88; y++)
            {
                for (int x = 200; x < 216; x++)
                    firstImage.SetPixel(x, y, 0, 0, 0, 0);
            }

            var first = new MemoryTexture(level.Settings, "first.png", firstImage);
            first.ResizeBumpMappingInfos(4, 4);
            first.SetBumpMappingLevel(1, 1, BumpMappingLevel.Level2);
            first.SetBumpMappingLevel(2, 1, BumpMappingLevel.Level1);

            var second = new MemoryTexture(level.Settings, "second.png", TexturePictures.ColoredTiles(512, 512, 128, seed: 23));

            WadTexture gradient = WadFixture.GradientTexture(128, 128, 5);
            WadTexture checker = WadFixture.CheckerTexture(64, 64);
            ImageC copiedTile = ImageC.CreateNew(64, 64);
            copiedTile.CopyFrom(0, 0, firstImage, 0, 192, 64, 64);
            var copy = new WadTexture(copiedTile);

            var frames = new AnimatedTextureSet { Name = "Frames", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 6.0f };
            frames.Frames.Add(Frame(first, 0, 192, 64, 256, 1));
            frames.Frames.Add(Frame(first, 64, 192, 128, 256, 2));
            frames.Frames.Add(Frame(first, 128, 192, 192, 256, 1));
            level.Settings.AnimatedTextureSets.Add(frames);

            if (packingCase.UvRotate)
            {
                var rotating = new AnimatedTextureSet { Name = "Rotating", AnimationType = AnimatedTextureAnimationType.UVRotate, Fps = 6.0f };
                rotating.Frames.Add(Frame(first, 128, 128, 192, 192, 1));
                level.Settings.AnimatedTextureSets.Add(rotating);
            }

            var faces = new List<Face>
            {
                new("tile", Quad(first, 0, 0, 64, 64)),
                new("same tile", Quad(first, 0, 0, 64, 64)),
                new("turned tile", Turned(Quad(first, 0, 0, 64, 64), 1)),
                new("half tile", Quad(first, 0, 0, 64, 64), Target.Room, Triangle: true),
                new("inner area", Quad(first, 16, 16, 48, 48)),
                new("next tile", Quad(first, 64, 0, 128, 64)),
                new("enclosing area", Quad(first, 0, 0, 128, 128)),
                new("normal tile", Quad(first, 128, 0, 192, 64)),
                new("additive tile", Quad(first, 128, 0, 192, 64, BlendMode.Additive)),
                new("topmost tile", Quad(first, 192, 0, 256, 64), Target.Room, Topmost: true),
                new("bumped tile", Quad(first, 128, 64, 192, 128)),
                new("transparent tile", Quad(first, 192, 64, 256, 128)),
                new("slanted area", Corners(first, new(10.5f, 130.25f), new(60.0f, 128.0f), new(62.0f, 190.0f), new(8.0f, 188.5f))),
                new("grouped area", Grouped(first, new Rectangle2(0.0f, 128.0f, 32.0f, 160.0f), new Rectangle2(0.0f, 128.0f, 64.0f, 192.0f))),
                new("wide strip", Quad(first, 0, 236, 250, 256)),
                new("first frame", Quad(first, 0, 192, 64, 256)),
                new("half of second frame", Quad(first, 64, 192, 128, 256), Target.Room, Triangle: true),
                new("mirrored third frame", Mirrored(Quad(first, 128, 192, 192, 256))),
                new("first frame moved by two pixels", Moved(Quad(first, 0, 192, 64, 256), 2.0f)),
                new("half of second frame moved by two pixels", Moved(Quad(first, 64, 192, 128, 256), 2.0f), Target.Room, Triangle: true),
                new("rotating tile", Quad(first, 128, 128, 192, 192)),
                new("half of rotating tile", Quad(first, 128, 128, 192, 192), Target.Room, Triangle: true),
                new("turned rotating tile", Turned(Quad(first, 128, 128, 192, 192), 2)),
                new("area beyond the classic page", Quad(second, 250, 0, 300, 50)),
                new("parent area too large", Grouped(second, new Rectangle2(0.0f, 200.0f, 64.0f, 264.0f), new Rectangle2(0.0f, 200.0f, 300.0f, 500.0f)))
            };

            for (int y = 0; y < 4; y++)
            {
                for (int x = 0; x < 4; x++)
                    faces.Add(new("second tile " + Invariant.I(x) + "," + Invariant.I(y), Quad(second, x * 128, y * 128, x * 128 + 128, y * 128 + 128)));
            }

            faces.AddRange(
            [
                new("moveable tile", Quad(gradient, 0, 0, 64, 64), Target.Moveable),
                new("moveable half", Quad(gradient, 32, 32, 96, 96), Target.Moveable, Triangle: true),
                new("moveable picture", Quad(gradient, 0, 0, 128, 128), Target.Moveable),
                new("static picture", Quad(checker, 0, 0, 64, 64), Target.Static),
                new("moveable checker", Quad(checker, 0, 0, 64, 64), Target.Moveable),
                new("moveable copy of first frame", Quad(copy, 0, 0, 64, 64), Target.Moveable),
                new("additive static", Quad(gradient, 64, 64, 128, 128, BlendMode.Additive), Target.Static)
            ]);

            return new Scene(level, faces);
        }

        private static AnimatedTextureFrame Frame(Texture texture, float x0, float y0, float x1, float y1, int repeat)
        {
            return new AnimatedTextureFrame
            {
                Texture = texture,
                TexCoord0 = new Vector2(x0, y0),
                TexCoord1 = new Vector2(x1, y0),
                TexCoord2 = new Vector2(x1, y1),
                TexCoord3 = new Vector2(x0, y1),
                Repeat = repeat
            };
        }

        public static TextureArea Quad(Texture texture, float x0, float y0, float x1, float y1, BlendMode blendMode = BlendMode.Normal)
            => Corners(texture, new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1), blendMode);

        private static TextureArea Corners(Texture texture, Vector2 first, Vector2 second, Vector2 third, Vector2 fourth, BlendMode blendMode = BlendMode.Normal)
            => new() { Texture = texture, TexCoord0 = first, TexCoord1 = second, TexCoord2 = third, TexCoord3 = fourth, BlendMode = blendMode };

        public static TextureArea Grouped(Texture texture, Rectangle2 area, Rectangle2 parent)
        {
            TextureArea result = Quad(texture, area.X0, area.Y0, area.X1, area.Y1);
            result.ParentArea = parent;
            return result;
        }

        public static TextureArea Turned(TextureArea area, int steps)
        {
            TextureArea result = area;

            for (int i = 0; i < 4; i++)
                result.SetTexCoord(i, area.GetTexCoord((i + steps) % 4));

            return result;
        }

        public static TextureArea Mirrored(TextureArea area)
        {
            TextureArea result = area;
            result.Mirror();
            return result;
        }

        // Moves the corners right and up, so the area stays inside the picture.
        public static TextureArea Moved(TextureArea area, float distance)
        {
            TextureArea result = area;

            for (int i = 0; i < 4; i++)
                result.SetTexCoord(i, area.GetTexCoord(i) + new Vector2(distance, -distance));

            return result;
        }
    }
}
