using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>Animated textures in the level renderer. What a face shows at a time looks exactly as a face that is painted with that picture.</summary>
[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class LevelRendererAnimationTests
{
    private const int ImageSize = 256;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, BlendMode.Normal, false)]
    [DataRow(TRVersion.Game.TR4, BlendMode.Normal, false)]
    [DataRow(TRVersion.Game.TR4, BlendMode.Additive, true)]
    [DataRow(TRVersion.Game.TombEngine, BlendMode.Normal, true)]
    public void ARoomLooksAsIfItWerePaintedWithTheFrameOfTheTime(TRVersion.Game version, BlendMode blendMode, bool doubleSided)
    {
        using var view = new View(AnimatedLevel.Create(version));
        var pictures = new List<byte[]>();
        view.Paint(1, blendMode, doubleSided);

        for (int step = 0; step <= AnimatedLevel.FrameCount; step++)
            pictures.Add(view.Draw(TimeSpan.FromSeconds((step + 0.5) / 6.0)));

        Assert.AreEqual(TimeSpan.FromSeconds(4.0 / 6.0).TotalMilliseconds, view.NextChange?.TotalMilliseconds ?? 0.0, 0.01);
        WriteContactSheet(pictures, $"animated-{version}-{blendMode}.png");

        for (int step = 0; step < pictures.Count; step++)
        {
            view.Paint((1 + step) % AnimatedLevel.FrameCount, blendMode, doubleSided);
            AssertSame(view.Draw(null), pictures[step], $"Step {step}");
        }

        Assert.IsTrue(CountDifferences(pictures[0], pictures[1]) > ImageSize * ImageSize / 4, "The frames differ.");
        view.AssertValid();
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TRNG, 0.0f, 0, -16)]
    [DataRow(TRVersion.Game.TombEngine, 0.0f, 0, -16)]
    [DataRow(TRVersion.Game.TombEngine, 90.0f, 16, 0)]
    public void AScrollingTextureComesInAgainOnTheOtherSide(TRVersion.Game version, float direction, int x, int y)
    {
        Level level = AnimatedLevel.Create(version, AnimatedTextureAnimationType.UVRotate);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
        (set.Fps, set.UvRotate, set.TenUvRotateDirection, set.TenUvRotateSpeed) = (1.0f, 16, direction, 0.25f);

        using var view = new View(level);
        view.Paint(1);
        byte[] still = view.Draw(null);
        byte[] start = view.Draw(TimeSpan.Zero);
        byte[] moved = view.Draw(TimeSpan.FromSeconds(1.0));

        // The same picture, moved within the frame by hand.
        ImageC picture = level.Settings.Textures[0].Image;
        ImageC original = ImageC.CreateNew(AnimatedLevel.FrameSize, AnimatedLevel.FrameSize);
        original.CopyFrom(0, 0, picture, AnimatedLevel.FrameSize, 0, AnimatedLevel.FrameSize, AnimatedLevel.FrameSize);

        for (int row = 0; row < AnimatedLevel.FrameSize; row++)
        {
            for (int column = 0; column < AnimatedLevel.FrameSize; column++)
            {
                picture.SetPixel(AnimatedLevel.FrameSize + column, row,
                    original.GetPixel((column + x + AnimatedLevel.FrameSize) % AnimatedLevel.FrameSize, (row + y + AnimatedLevel.FrameSize) % AnimatedLevel.FrameSize));
            }
        }

        view.Renderer.InvalidateAllRooms();
        byte[] expected = view.Draw(null);
        WriteContactSheet([still, start, moved, expected], $"scrolling-{version}-{direction}.png");

        // Only at the edges of the faces, a filter takes the next pixel of the texture instead of the last one again.
        Assert.IsTrue(CountDifferences(still, start) < ImageSize * ImageSize / 50, $"{CountDifferences(still, start)} pixels differ at the start.");
        Assert.IsTrue(CountDifferences(expected, moved) < ImageSize * ImageSize / 50, $"{CountDifferences(expected, moved)} pixels differ after the move.");
        Assert.IsTrue(CountDifferences(still, moved) > ImageSize * ImageSize / 4);
        view.AssertValid();
    }

    [TestMethod]
    public void WithoutATimeThePictureIsTheSameAsBefore()
    {
        using var view = new View(AnimatedLevel.Create(TRVersion.Game.TR4));
        view.Paint(1);
        byte[] before = view.Draw(null);
        Assert.IsNull(view.NextChange);

        _ = view.Draw(TimeSpan.FromSeconds(0.2));
        Assert.IsNotNull(view.NextChange);

        byte[] after = view.Draw(null);
        Assert.IsNull(view.NextChange);
        Assert.AreEqual(0, CountDifferences(before, after, 0));
        view.AssertValid();
    }

    [TestMethod]
    public void NothingChangesWhenNoAnimatedFaceIsInTheView()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TR4);
        using var view = new View(level);

        view.Paint(AnimatedLevel.FrameCount);
        _ = view.Draw(TimeSpan.Zero);
        Assert.IsNull(view.NextChange, "No face is animated.");

        // One animated sector on the floor, behind the camera and then in front of it.
        view.Room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, AnimatedLevel.GetFrame(level, 0));
        view.Rebuild();
        _ = view.Draw(TimeSpan.Zero, lookAway: true);
        Assert.IsNull(view.NextChange, "The animated face is out of the view.");

        _ = view.Draw(TimeSpan.Zero);
        Assert.IsNotNull(view.NextChange);

        _ = view.Draw(TimeSpan.Zero, mode: EditorMode.Geometry);
        Assert.IsNull(view.NextChange, "The geometry view has no textures.");
        view.AssertValid();
    }

    [TestMethod]
    public void AChangeOfTheSetAndOfThePaintShowsAtOnce()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TR4);
        AnimatedTextureSet set = level.Settings.AnimatedTextureSets[0];
        TimeSpan time = TimeSpan.FromSeconds(1.5 / 6.0);

        using var view = new View(level);
        view.Paint(1);
        byte[] second = view.Draw(null);
        byte[] third = view.Draw(time);

        set.Fps = 1.0f;
        AssertSame(second, view.Draw(time), "Slower");

        set.Fps = 6.0f;
        AssertSame(third, view.Draw(time), "As before");

        view.Paint(0);
        AssertSame(second, view.Draw(time), "Painted with the first frame");

        level.Settings.AnimatedTextureSets.Clear();
        byte[] first = view.Draw(time);
        Assert.IsNull(view.NextChange);
        AssertSame(view.Draw(null), first, "No sets");
        view.AssertValid();
    }

    [TestMethod]
    public void FramesWithHolesShowWhatIsBehindThem()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TR4);
        ImageC picture = level.Settings.Textures[0].Image;

        // Only the third frame has a hole, so the painted one is solid.
        for (int row = 16; row < 48; row++)
        {
            for (int column = 16; column < 48; column++)
                picture.SetPixel(2 * AnimatedLevel.FrameSize + column, row, 0, 0, 0, 0);
        }

        using var view = new View(level);
        view.Paint(1);
        byte[] shown = view.Draw(TimeSpan.FromSeconds(1.5 / 6.0));
        view.Paint(2);

        byte[] expected = view.Draw(null);
        WriteContactSheet([shown, expected], "animated-holes.png");
        AssertSame(expected, shown, "Third frame");
        view.AssertValid();
    }

    [TestMethod]
    public void TheLightLiesOnTheMovingFacesToo()
    {
        Level level = AnimatedLevel.Create(TRVersion.Game.TR4);
        using var view = new View(level);
        view.Room.Properties.AmbientLight = new Vector3(0.3f, 0.6f, 0.2f);
        view.Paint(1);
        view.Rebuild();
        byte[] shown = view.Draw(TimeSpan.FromSeconds(1.5 / 6.0), mode: EditorMode.Lighting);
        view.Paint(2);
        view.Rebuild();

        AssertSame(view.Draw(null, mode: EditorMode.Lighting), shown, "Third frame");
        view.AssertValid();
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, false)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, false)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void LightAboveOneLiesOnTheMovingFacesToo(TRVersion.Game version, bool doubleSided)
    {
        using var view = new View(AnimatedLevel.Create(version));
        view.Room.Properties.AmbientLight = new Vector3(1.6f, 1.3f, 1.8f);
        view.Paint(1, doubleSided: doubleSided);
        view.Rebuild();
        byte[] shown = view.Draw(TimeSpan.FromSeconds(1.5 / 6.0), mode: EditorMode.Lighting);
        view.Paint(2, doubleSided: doubleSided);
        view.Rebuild();
        byte[] expected = view.Draw(null, mode: EditorMode.Lighting);

        WriteContactSheet([shown, expected], $"animated-bright-{version}-{doubleSided}.png");
        AssertSame(expected, shown, "Third frame");
        view.AssertValid();
    }

    private static void AssertSame(byte[] expected, byte[] actual, string label)
    {
        int count = CountDifferences(expected, actual);
        Assert.IsTrue(count < ImageSize * ImageSize / 500, $"{label}: {count} pixels differ.");
    }

    private static int CountDifferences(byte[] first, byte[] second, int tolerance = 6)
    {
        int count = 0;

        for (int offset = 0; offset < first.Length; offset += 4)
        {
            if (Enumerable.Range(offset, 3).Any(i => Math.Abs(first[i] - second[i]) > tolerance))
                count++;
        }

        return count;
    }

    // Writes the pictures side by side to the folder of the variable TOMBEDITOR_RENDER_DIR, so they can be looked at; it does nothing without the variable.
    private static void WriteContactSheet(IReadOnlyList<byte[]> pictures, string fileName)
    {
        string? folder = Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR");

        if (string.IsNullOrEmpty(folder))
            return;

        int width = ImageSize * pictures.Count;
        var sheet = new byte[width * ImageSize * 4];

        for (int index = 0; index < pictures.Count; index++)
        {
            for (int y = 0; y < ImageSize; y++)
                Array.Copy(pictures[index], y * ImageSize * 4, sheet, (y * width + index * ImageSize) * 4, ImageSize * 4);
        }

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(sheet, width, ImageSize).SaveToFile(Path.Combine(folder, fileName));
    }

    // The inside of the room of a level, seen from its middle.
    private sealed class View : IDisposable
    {
        private readonly Level _level;
        private readonly IRhiDevice _device = CreateDevice();
        private readonly OffscreenSurface _surface;
        private readonly SectorColoringInfo _colors = new(ColorScheme.Default);

        public View(Level level)
        {
            _level = level;
            Renderer = new LevelRenderer(_device, new WadSceneGeometry());
            _surface = new OffscreenSurface(_device, ImageSize, ImageSize, antialias: false);
        }

        public LevelRenderer Renderer { get; }

        public Room Room
            => _level.Rooms[0];

        public TimeSpan? NextChange
            => Renderer.NextAnimationChange;

        public void Paint(int frame, BlendMode blendMode = BlendMode.Normal, bool doubleSided = false)
        {
            TextureArea texture = AnimatedLevel.GetFrame(_level, frame);
            (texture.BlendMode, texture.DoubleSided) = (blendMode, doubleSided);
            AnimatedLevel.Paint(Room, texture);
            Renderer.InvalidateRoomTextures(Room);
        }

        public void Rebuild()
        {
            Room.Rebuild(relight: true, highQualityLighting: false);
            Renderer.InvalidateRoom(Room);
        }

        public byte[] Draw(TimeSpan? time, bool lookAway = false, EditorMode mode = EditorMode.FaceEdit)
        {
            // From high above one corner of the room, down to the opposite one.
            Vector3 target = Room.WorldPos + Room.GetLocalCenter();
            var camera = new ArcBallCamera(lookAway ? target + new Vector3(0.0f, 100000.0f, 0.0f) : target, 0.7f, 0.6f, -1.57f, 1.57f, 9 * Level.SectorSizeUnit, 10, 1000000, 0.9f);
            var scene = new RenderScene(_level, camera, new System.Drawing.Size(ImageSize, ImageSize), camera.GetViewProjectionMatrix(ImageSize, ImageSize), Room,
                SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, _colors, false, false, false, false, false, false, false,
                false, false, false, false, mode, 1.5f / 1024.0f, animationTime: time);

            return _surface.Draw(new Vector4(0.0f, 0.0f, 0.4f, 1.0f), commands => Renderer.RenderFrame(commands, scene, [Room]));
        }

        public void AssertValid()
            => AssertNoValidationErrors(_device);

        public void Dispose()
        {
            _surface.Dispose();
            Renderer.Dispose();
            _device.Dispose();
        }
    }
}
