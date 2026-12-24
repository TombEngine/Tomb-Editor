using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TexturePacking;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TexturePacking;

/// <summary>
/// The group texturing tools spread one frame of an animation over several faces. Both texture managers give each face an animation of its part of the frames, and the parts of
/// the faces play in step.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimatedTexturePartTests
{
    private const int FrameSize = 64;
    private const int FrameCount = 3;

    private static readonly Rectangle2 s_secondFrame = new(64.0f, 0.0f, 128.0f, 64.0f);

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void EveryPartOfAFrameIsAnimated_AndTheSamePartIsShared(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        Manager manager = Manager.Create(level);
        var area = new RectangleInt2(1, 1, 2, 2);
        var indices = new List<int>();

        for (int round = 0; round < 2; round++)
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                    indices.Add(manager.Add(TextureSpan.ForSector(Quad(level, s_secondFrame), area, new VectorInt2(x, z)), false));
            }
        }

        IReadOnlyList<(AnimatedTextureSet Origin, IReadOnlyList<int> Frames)> sequences = manager.LayOut();

        Assert.AreEqual(4, sequences.Count, "One sequence for each of the four parts.");
        CollectionAssert.AreEqual(indices.Take(4).ToArray(), indices.Skip(4).ToArray(), "The second group shares the sequences of the first one.");

        for (int part = 0; part < 4; part++)
        {
            Assert.AreSame(level.Settings.AnimatedTextureSets[0], sequences[part].Origin);
            Assert.AreEqual(FrameCount, sequences[part].Frames.Count);
            Assert.AreEqual(indices[part], sequences[part].Frames[1], "Every part shows the second frame at the same time.");
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TrianglesAndTurnedFacesHaveAnimatedPartsToo(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        Manager manager = Manager.Create(level);
        TextureArea part = Part(level, new Rectangle2(64.0f, 0.0f, 96.0f, 32.0f), s_secondFrame);
        TextureArea turned = part;
        turned.Rotate(1);
        TextureArea triangle = part;
        triangle.TexCoord3 = triangle.TexCoord2;

        int first = manager.Add(part, false);

        Assert.AreEqual(first, manager.Add(turned, false), "A turned face shares the part.");
        Assert.AreNotEqual(first, manager.Add(triangle, true));

        IReadOnlyList<(AnimatedTextureSet Origin, IReadOnlyList<int> Frames)> sequences = manager.LayOut();
        Assert.AreEqual(2, sequences.Count);
        Assert.AreEqual(2 * FrameCount, sequences.Sum(sequence => sequence.Frames.Count));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void PartsOfAFewPixelsAreNotMistakenForTheirNeighbors(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        Manager manager = Manager.Create(level);
        var area = new RectangleInt2(1, 1, 16, 1);
        var indices = new HashSet<int>();

        // Sixteen faces along the frame, four pixels each.
        for (int x = area.X0; x <= area.X1; x++)
            indices.Add(manager.Add(TextureSpan.ForSector(Quad(level, s_secondFrame), area, new VectorInt2(x, 1)), false));

        Assert.AreEqual(16, indices.Count);
        Assert.AreEqual(16, manager.LayOut().Count);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void APartThinnerThanAPixelCompiles(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        Manager manager = Manager.Create(level);

        manager.Add(Part(level, new Rectangle2(64.0f, 10.1f, 128.0f, 10.3f), s_secondFrame), false);

        Assert.AreEqual(1, manager.LayOut().Count);
        Assert.AreEqual(0, manager.Warnings.Count, string.Join(" ", manager.Warnings));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void APartBesideASlightlyCrookedFrameIsAnimated(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
        SetCorners(set.Frames[1], new(64.0f, 64.0f), new(80.0f, 64.0f), new(80.34f, 80.34f), new(64.0f, 80.0f));
        Manager manager = Manager.Create(level);

        // The parent area is a few pixels off the frame, and the face reaches as far beyond it.
        int part = manager.Add(Part(level, new Rectangle2(76.0f, 76.0f, 84.9f, 84.9f), new Rectangle2(68.9f, 68.9f, 84.9f, 84.9f)), false);
        IReadOnlyList<(AnimatedTextureSet Origin, IReadOnlyList<int> Frames)> sequences = manager.LayOut();

        Assert.AreEqual(1, sequences.Count);
        Assert.AreEqual(part, sequences[0].Frames[1]);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AWholeFrameAndAnOrdinaryTextureStayAsTheyAre(TRVersion.Game version)
    {
        Level level = CreateLevel(version);
        Manager manager = Manager.Create(level);
        var quarter = new Rectangle2(64.0f, 0.0f, 96.0f, 32.0f);

        int part = manager.Add(Part(level, quarter, s_secondFrame), false);
        int ordinary = manager.Add(Quad(level, quarter), false);
        int whole = manager.Add(Part(level, s_secondFrame, s_secondFrame), false);
        int elsewhere = manager.Add(Part(level, new Rectangle2(0.0f, 128.0f, 32.0f, 160.0f), new Rectangle2(0.0f, 128.0f, 64.0f, 192.0f)), false);
        IReadOnlyList<(AnimatedTextureSet Origin, IReadOnlyList<int> Frames)> sequences = manager.LayOut();
        int[] animated = [.. sequences.SelectMany(sequence => sequence.Frames)];

        Assert.AreEqual(2, sequences.Count);
        CollectionAssert.Contains(animated, part);
        CollectionAssert.Contains(animated, whole);
        CollectionAssert.DoesNotContain(animated, ordinary, "An ordinary texture that shows the same pixels as a part stays still.");
        CollectionAssert.DoesNotContain(animated, elsewhere, "A part of a texture that is no frame stays still.");
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, AnimatedTextureAnimationType.UVRotate)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.UVRotate)]
    [DataRow(TRVersion.Game.TombEngine, AnimatedTextureAnimationType.Video)]
    public void AScrollingAnimationAndAVideoHaveNoParts(TRVersion.Game version, AnimatedTextureAnimationType type)
    {
        Level level = CreateLevel(version);
        level.Settings.AnimatedTextureSets[0].AnimationType = type;
        Manager manager = Manager.Create(level);

        manager.Add(Part(level, new Rectangle2(64.0f, 0.0f, 96.0f, 32.0f), s_secondFrame), false);

        Assert.AreEqual(0, manager.LayOut().Count);
    }

    [TestMethod]
    public void ThePartFollowsTheCornersOfEachFrame()
    {
        Level level = CreateLevel(TRVersion.Game.TombEngine);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];

        // The first frame is half as wide and twice as high, the third one is turned by a quarter.
        SetCorners(set.Frames[0], new(0.0f, 64.0f), new(32.0f, 64.0f), new(32.0f, 192.0f), new(0.0f, 192.0f));
        SetCorners(set.Frames[2], new(192.0f, 0.0f), new(192.0f, 64.0f), new(128.0f, 64.0f), new(128.0f, 0.0f));
        set.Frames[0].Repeat = 2;

        TextureArea face = Part(level, new Rectangle2(64.0f, 0.0f, 80.0f, 32.0f), s_secondFrame);
        AnimatedTexturePart part = AnimatedTexturePart.Find(level.Settings.AnimatedTextureSets, face, false, 5.0f) ?? throw new AssertFailedException("The parent area is the second frame.");
        IReadOnlyList<TextureArea> frames = part.CutFrames(false);

        Assert.AreEqual(4, frames.Count, "The first frame shows twice.");
        AssertCorners(frames[0], new(0.0f, 64.0f), new(8.0f, 64.0f), new(8.0f, 128.0f), new(0.0f, 128.0f));
        AssertCorners(frames[1], new(0.0f, 64.0f), new(8.0f, 64.0f), new(8.0f, 128.0f), new(0.0f, 128.0f));
        AssertCorners(frames[2], face.TexCoord0, face.TexCoord1, face.TexCoord2, face.TexCoord3);
        AssertCorners(frames[3], new(192.0f, 0.0f), new(192.0f, 16.0f), new(160.0f, 16.0f), new(160.0f, 0.0f));
    }

    private static void AssertCorners(TextureArea actual, params Vector2[] expected)
    {
        for (int i = 0; i < expected.Length; i++)
            Assert.IsTrue(Vector2.Distance(expected[i], actual.GetTexCoord(i)) < 0.001f, $"Corner {i}: expected {expected[i]}, got {actual.GetTexCoord(i)}.");
    }

    private static Level CreateLevel(TRVersion.Game version)
    {
        var level = new Level();
        level.Settings.GameVersion = version;
        level.Settings.TexturePadding = 8;

        var texture = new MemoryTexture(level.Settings, "animated.png", TexturePictures.ColoredTiles(256, 256, 16, seed: 5));
        level.Settings.Textures.Add(texture);

        var set = new AnimatedTextureSet { Name = "Frames", AnimationType = AnimatedTextureAnimationType.Frames, Fps = 6.0f };

        for (int i = 0; i < FrameCount; i++)
        {
            var frame = new AnimatedTextureFrame { Texture = texture };
            float left = i * FrameSize;
            SetCorners(frame, new(left, 0.0f), new(left + FrameSize, 0.0f), new(left + FrameSize, FrameSize), new(left, FrameSize));
            set.Frames.Add(frame);
        }

        level.Settings.AnimatedTextureSets.Add(set);

        return level;
    }

    private static void SetCorners(AnimatedTextureFrame frame, Vector2 first, Vector2 second, Vector2 third, Vector2 fourth)
    {
        frame.TexCoord0 = first;
        frame.TexCoord1 = second;
        frame.TexCoord2 = third;
        frame.TexCoord3 = fourth;
    }

    private static TextureArea Quad(Level level, Rectangle2 area)
    {
        return new()
        {
            Texture = level.Settings.Textures[0],
            TexCoord0 = area.TopLeft,
            TexCoord1 = area.TopRight,
            TexCoord2 = area.BottomRight,
            TexCoord3 = area.BottomLeft
        };
    }

    private static TextureArea Part(Level level, Rectangle2 area, Rectangle2 frame)
    {
        TextureArea result = Quad(level, area);
        result.ParentArea = frame;

        return result;
    }

    // One of the two texture managers, behind what the tests ask of both: add a face of a room, which gives its texture info, and lay out, which gives the sequences.
    private sealed record Manager(Func<TextureArea, bool, int> Add, Func<IReadOnlyList<(AnimatedTextureSet Origin, IReadOnlyList<int> Frames)>> LayOut, List<string> Warnings)
    {
        public static Manager Create(Level level)
        {
            var reporter = new CollectingProgressReporter();

            if (level.Settings.GameVersion == TRVersion.Game.TombEngine)
            {
                var manager = new TombEngineTexInfoManager(level, reporter, 512);

                return new Manager(
                    (texture, isForTriangle) => manager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, isForTriangle)).TexInfoIndex,
                    () =>
                    {
                        manager.LayOutAllData();
                        return [.. manager.AnimatedTextures.Select(set => (set.Key, (IReadOnlyList<int>)[.. set.Value.Select(index => (int)index)]))];
                    },
                    reporter.Warnings);
            }

            var classicManager = new TexInfoManager(level, reporter, 256);

            return new Manager(
                (texture, isForTriangle) => classicManager.AddTexture(new TextureRequest(texture, TextureDestination.RoomOrAggressive, isForTriangle)).TexInfoIndex,
                () =>
                {
                    classicManager.LayOutAllData(level.Settings.GameVersion);
                    return [.. classicManager.AnimatedTextures.Select(set => (set.Key, (IReadOnlyList<int>)[.. set.Value.Select(index => (int)index)]))];
                },
                reporter.Warnings);
        }
    }
}
