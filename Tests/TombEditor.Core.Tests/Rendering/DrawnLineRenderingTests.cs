using System.Numerics;
using TombEditor.Extensions;
using TombEditor.Rendering;
using TestSupport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>The lines of extensions that are drawn with a style: how they look, and what they leave free.</summary>
[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class DrawnLineRenderingTests
{
    private const int ImageSize = 768;

    private static readonly Vector4 s_violet = new(0.8f, 0.0f, 0.8f, 1.0f);
    private static readonly LevelLineStyle s_arrow = new() { HasArrow = true };

    [TestMethod]
    public void ALineHasAHead_AndIsFaintBehindAWall()
    {
        using var stage = new Stage();

        MarkLine hidden = Line(new(4.5f, 0.03f, 9.5f), new(15.5f, 0.5f, 9.5f));
        MarkLine open = Line(new(4.5f, 0.03f, 9.5f), new(6.5f, 0.5f, 14.5f));

        Picture none = stage.Draw([]);
        Picture lines = stage.Draw([hidden, open]);

        Assert.IsTrue(none.Equals(stage.Draw([hidden, open], preview: true)), "The view of a camera has no overlays.");
        Assert.IsTrue(lines.GetDistance(stage.At(open, 0.5f), s_violet) < 0.02f, "The line in the open.");

        float faint = lines.GetDistance(stage.At(hidden, 0.5f), s_violet);
        Assert.IsTrue(faint > 0.1f, $"The line behind the pillar is not solid: {faint}.");
        Assert.IsTrue(none.GetDistance(stage.At(hidden, 0.5f), s_violet) > faint + 0.1f, "It is seen all the same.");

        Assert.IsTrue(lines.GetHeightNear(stage.At(hidden, 1.0f), s_violet) >= 6, "The head.");
        Assert.IsTrue(lines.GetHeightNear(stage.At(hidden, 0.8f), s_violet) is >= 1 and <= 3, "The line is thin.");

        Picture wide = stage.Draw([hidden with { Style = new LevelLineStyle { Width = 8, IsSeenThroughWalls = false } }]);

        Assert.IsTrue(wide.GetHeightNear(stage.At(hidden, 0.8f), s_violet) is >= 7 and <= 10);
        Assert.AreEqual(none.GetColor(stage.At(hidden, 0.5f)), wide.GetColor(stage.At(hidden, 0.5f)), "The wall hides it.");
        Assert.IsTrue(wide.GetHeightNear(stage.At(hidden, 1.0f), s_violet) <= 10, "It has no head.");
        stage.AssertIsValid();
    }

    [TestMethod]
    [DataRow(0.9f, true, DisplayName = "A bright line has a dark edge")]
    [DataRow(0.05f, false, DisplayName = "A dark line has a light edge")]
    public void TheEdge_IsFaintAndDiffersFromTheLine(float brightness, bool isDark)
    {
        using var stage = new Stage();
        MarkLine line = Line(new(4.5f, 0.03f, 13.5f), new(14.5f, 0.03f, 13.5f)) with { Color = new Vector4(new Vector3(brightness), 1.0f), Style = new LevelLineStyle { Width = 6 } };

        Picture with = stage.Draw([line], scale: 4.0f);
        Picture without = stage.Draw([line with { Style = new LevelLineStyle { Width = 6, HasEdge = false } }], scale: 4.0f);
        (int x, int y) = with.PixelAt(stage.At(line, 0.5f));
        var changed = Enumerable.Range(y - 40, 81).Where(row => with.GetColor(x, row) != without.GetColor(x, row)).ToArray();

        Assert.IsTrue(changed.Length is >= 2 and <= 6, $"{changed.Length} rows of two edges.");

        foreach (int row in changed)
        {
            Vector3 difference = with.GetColor(x, row) - without.GetColor(x, row);
            float sum = Vector3.Dot(difference, Vector3.One);

            Assert.IsTrue(isDark ? sum < 0.0f : sum > 0.0f, $"{difference}");
            Assert.IsTrue(Vector3.Abs(difference) is { X: < 0.5f, Y: < 0.5f, Z: < 0.5f }, $"{difference}");
        }
    }

    [TestMethod]
    [DataRow(-6.0f, 0.0f, true, false, DisplayName = "It ends at the gizmo")]
    [DataRow(0.0f, 6.0f, false, true, DisplayName = "It begins at the gizmo")]
    [DataRow(-6.0f, 6.0f, true, true, DisplayName = "It goes on behind the gizmo")]
    [DataRow(-0.3f, 0.4f, false, false, DisplayName = "It is within the area of the gizmo")]
    [DataRow(-6.0f, -4.0f, true, false, DisplayName = "It ends before the gizmo")]
    public void ALineLeavesThePlaceOfTheGizmoFree(float from, float to, bool isSeenBefore, bool isSeenBehind)
    {
        using var stage = new Stage();
        Vector3 middle = new(10.0f, 0.5f, 13.0f);
        var gizmo = new StillGizmo(stage.InRoom(middle), stage.View);
        MarkLine line = Line(middle + new Vector3(from, 0.0f, 0.0f), middle + new Vector3(to, 0.0f, 0.0f));

        Picture none = stage.Draw([], gizmo);
        Picture drawn = stage.Draw([line], gizmo);
        Vector3 tip = stage.InRoom(middle) + new Vector3(0.0f, gizmo.Reach, 0.0f);
        (int x, int y) = none.PixelAt(stage.InRoom(middle));
        int reach = y - none.PixelAt(tip).Y;

        int[] changed = [.. Enumerable.Range(0, ImageSize * ImageSize).Where(i => none.GetColor(i % ImageSize, i / ImageSize) != drawn.GetColor(i % ImageSize, i / ImageSize))];

        Assert.IsTrue(reach > 30);
        Assert.AreEqual(0, changed.Count(i => Vector2.Distance(new Vector2(i % ImageSize, i / ImageSize), new Vector2(x, y)) < reach), "Nothing is over the gizmo.");
        Assert.AreEqual(isSeenBefore, changed.Any(i => i % ImageSize < x - reach));
        Assert.AreEqual(isSeenBehind, changed.Any(i => i % ImageSize > x + reach));
        Assert.AreNotEqual(isSeenBefore || isSeenBehind, none.Equals(drawn));

        // The head is at the end that is seen, and a line that goes on behind the gizmo has one only.
        if (isSeenBefore)
            Assert.AreEqual(!isSeenBehind, GetHeight(changed, 0, x - reach) >= 6);

        if (isSeenBehind)
            Assert.IsTrue(GetHeight(changed, x + reach, ImageSize) >= 6);

        stage.AssertIsValid();

        static int GetHeight(int[] changed, int left, int right)
            => changed.Where(i => i % ImageSize >= left && i % ImageSize < right).GroupBy(static i => i % ImageSize).Max(static column => column.Count());
    }

    [TestMethod]
    public void ALineBehindTheViewer_OrWithoutALength_IsNotDrawn_AndAVeryLongOneIs()
    {
        using var stage = new Stage();
        Vector3 eye = stage.ToRoom(stage.Camera.GetPosition());
        Picture none = stage.Draw([]);

        Vector3 ahead = Vector3.Normalize(new Vector3(10.0f, 0.5f, 9.0f) - eye);
        Vector3 side = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY));

        Assert.IsTrue(none.Equals(stage.Draw([Line(eye - (ahead * 2.0f), eye - (ahead * 9.0f) + side)])), "Behind the viewer.");
        Assert.IsTrue(none.Equals(stage.Draw([Line(new(6.0f, 0.5f, 6.0f), new(6.0f, 0.5f, 6.0f))])), "Without a length.");
        Assert.IsTrue(none.Equals(stage.Draw([Line(eye, eye + (ahead * 9.0f))])), "From the eye it is a point.");
        Assert.IsTrue(none.Equals(stage.Draw([Line(new(-1e30f, 0.0f, 0.0f), new(1e30f, 0.0f, 1.0f))])), "Nobody can say where it is.");

        MarkLine past = Line(eye - (ahead * 5.0f) + side, new(6.5f, 0.5f, 14.5f));
        Picture drawn = stage.Draw([past, Line(new(-900.0f, 0.5f, 14.0f), new(900.0f, 0.5f, 14.0f))]);
        Assert.IsTrue(drawn.GetDistance(stage.At(past, 0.95f), s_violet) < 0.02f, "The part before the viewer.");
        Assert.IsTrue(drawn.GetDistance(stage.InRoom(new(12.0f, 0.5f, 14.0f)), s_violet) < 0.02f, "The long line.");

        Assert.IsFalse(none.Equals(stage.Draw([Line(new(6.0f, 0.5f, 6.0f), new(6.02f, 0.5f, 6.0f))])), "A short line is there.");
        Assert.IsFalse(none.Equals(stage.Draw([Line(eye + ahead, eye - ahead + side)])), "The end behind the viewer.");
        stage.AssertIsValid();
    }

    [TestMethod]
    public void ALineBetweenObjects_FollowsThemWithoutACall()
    {
        using var stage = new Stage();
        var first = new CameraInstance { Position = new Vector3(4.5f, 0.5f, 13.0f) * Level.SectorSizeUnit };
        var last = new SinkInstance { Position = new Vector3(8.5f, 0.5f, 13.0f) * Level.SectorSizeUnit };
        var line = new MarkLine(default, default, s_violet) { FromObject = first, ToObject = last, Style = s_arrow };

        Picture none = stage.Draw([]);
        Assert.IsTrue(none.Equals(stage.Draw([line])), "The objects are not in the level.");

        stage.Room.AddObject(stage.Level, first);
        stage.Room.AddObject(stage.Level, last);

        Assert.IsTrue(stage.Draw([line]).GetDistance(stage.InRoom(new(6.5f, 0.5f, 13.0f)), s_violet) < 0.02f);

        last.Position += new Vector3(0.0f, 1.0f, 3.0f) * Level.SectorSizeUnit;
        Assert.IsTrue(stage.Draw([line]).GetDistance(stage.InRoom(new(6.5f, 1.0f, 14.5f)), s_violet) < 0.02f);
        Assert.IsTrue(stage.Draw([line with { Style = null }]).GetDistance(stage.InRoom(new(6.5f, 1.0f, 14.5f)), s_violet) < 0.1f, "A hairline does it too.");

        // The user picks the color of an object: what leads to an object could cover it, and another line stays.
        MarkLine other = Line(new(4.5f, 0.03f, 9.5f), new(6.5f, 0.5f, 14.5f));
        MarkLine[] atObjects = [line, line with { Style = null }, line with { FromObject = null }, line with { ToObject = null, Style = null }];

        Assert.IsFalse(stage.Draw([other]).Equals(stage.Draw([other, .. atObjects])));
        Assert.IsTrue(stage.Draw([other]).Equals(stage.Draw([other, .. atObjects], isSelectionHidden: true)));
        Assert.IsFalse(stage.Draw([]).Equals(stage.Draw([other], isSelectionHidden: true)));

        stage.Room.RemoveObject(stage.Level, last);
        Assert.IsTrue(none.Equals(stage.Draw([line])), "It goes with the object.");
    }

    // In sectors.
    private static MarkLine Line(Vector3 from, Vector3 to)
        => new(from * Level.SectorSizeUnit, to * Level.SectorSizeUnit, s_violet) { Style = s_arrow };

    // A room with a pillar in its middle, seen from the south.
    private sealed class Stage : IDisposable
    {
        private readonly IRhiDevice _device = CreateDevice();
        private readonly LevelRenderer _renderer;
        private readonly OffscreenSurface _surface;
        private readonly Matrix4x4 _projection;

        public Stage()
        {
            for (int x = 9; x <= 10; x++)
                Room.Sectors[x, 6].Floor = new SectorSurface { XnZp = 2048, XpZp = 2048, XpZn = 2048, XnZn = 2048 };

            Room.BuildGeometry();
            _renderer = new LevelRenderer(_device, new WadSceneGeometry());
            _surface = new OffscreenSurface(_device, ImageSize, ImageSize, antialias: false);
            Camera = new ArcBallCamera(InRoom(new(10.0f, 0.5f, 9.0f)), 0.55f, MathF.PI, -1.57f, 1.57f, 13 * Level.SectorSizeUnit, 10, 100000, 0.9f);
            _projection = Camera.GetViewProjectionMatrix(ImageSize, ImageSize);
        }

        public Level Level { get; } = Level.CreateSimpleLevel();

        public Room Room => Level.Rooms[0];

        public Camera Camera { get; }

        public GizmoView View => new(_projection, Camera.GetPosition(), new Vector2(ImageSize), 1.0f);

        public Vector3 InRoom(Vector3 sectors)
            => Room.WorldPos + (sectors * Level.SectorSizeUnit);

        public Vector3 ToRoom(Vector3 world)
            => (world - Room.WorldPos) / Level.SectorSizeUnit;

        public Vector3 At(in MarkLine line, float part)
            => Room.WorldPos + Vector3.Lerp(line.From, line.To, part);

        public Picture Draw(MarkLine[] lines, StillGizmo? gizmo = null, bool preview = false, float scale = 1.0f, bool isSelectionHidden = false)
        {
            var scene = new RenderScene(Level, Camera, new System.Drawing.Size(ImageSize, ImageSize), _projection, Room,
                SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, new SectorColoringInfo(ColorScheme.Default), false, false, false, false, false, false, false,
                false, false, false, false, EditorMode.Geometry, 1.5f / 1024.0f, cameraPreview: preview, markLines: lines.Length == 0 ? null : new Dictionary<Room, MarkLine[]> { [Room] = lines }, markRooms: [Room],
                gizmoState: gizmo?.GetPublicState(), displayScale: scale, hideObjectSelection: isSelectionHidden);

            _renderer.InvalidateAllRooms();

            return new Picture(_surface.Draw(ColorScheme.Default.Color3DBackground, commands => _renderer.RenderFrame(commands, scene, [Room])), _projection);
        }

        public void AssertIsValid()
            => AssertNoValidationErrors(_device);

        public void Dispose()
        {
            _surface.Dispose();
            _renderer.Dispose();
            _device.Dispose();
        }
    }

    private sealed class Picture(byte[] pixels, Matrix4x4 projection)
    {
        public (int X, int Y) PixelAt(Vector3 position)
        {
            Vector4 clip = Vector4.Transform(position, projection);

            return ((int)(((clip.X / clip.W) + 1.0f) * 0.5f * ImageSize), (int)((1.0f - (clip.Y / clip.W)) * 0.5f * ImageSize));
        }

        public Vector3 GetColor(Vector3 position)
            => PixelAt(position) is var (x, y) ? GetColor(x, y) : default;

        public Vector3 GetColor(int x, int y)
        {
            int offset = ((y * ImageSize) + x) * 4;

            return new Vector3(pixels[offset + 2], pixels[offset + 1], pixels[offset]) / 255.0f;
        }

        // How far the nearest color round a place is from a color.
        public float GetDistance(Vector3 position, Vector4 color)
        {
            (int x, int y) = PixelAt(position);

            return Enumerable.Range(0, 9).Min(i => Vector3.Distance(GetColor(x - 1 + (i % 3), y - 1 + (i / 3)), new Vector3(color.X, color.Y, color.Z)));
        }

        // The largest height of a color in the pixels left of a place, across a line that goes to the right.
        public int GetHeightNear(Vector3 position, Vector4 color)
        {
            (int x, int y) = PixelAt(position);

            return Enumerable.Range(x - 24, 25).Max(column => Enumerable.Range(y - 16, 33).Count(row => Vector3.Distance(GetColor(column, row), new Vector3(color.X, color.Y, color.Z)) < 0.02f));
        }

        public override bool Equals(object? obj)
            => obj is Picture other && pixels.AsSpan().SequenceEqual(other.Pixels);

        public override int GetHashCode()
            => pixels.Length;

        private byte[] Pixels => pixels;
    }

    private sealed class StillGizmo(Vector3 place, GizmoView view) : BaseGizmo
    {
        public float Reach => GetPublicState().Size * 1.13f * 1.1f;

        protected override GizmoView? View => view;

        protected override Vector3 Position => place;

        protected override Vector3 Scale => Vector3.One;

        protected override float RotationX => 0.0f;

        protected override float RotationY => 0.0f;

        protected override float RotationZ => 0.0f;

        protected override float Size => 1536.0f;

        protected override float CenterCubeSize => 128.0f;

        protected override float TranslationConeSize => 220.0f;

        protected override float ScaleCubeSize => 128.0f;

        protected override float LineThickness => 45.0f;

        protected override GizmoOrientation Orientation => GizmoOrientation.Normal;

        protected override bool SupportTranslateX => true;

        protected override bool SupportTranslateY => true;

        protected override bool SupportTranslateZ => true;

        protected override bool SupportScale => false;

        protected override bool SupportRotationX => false;

        protected override bool SupportRotationY => true;

        protected override bool SupportRotationZ => false;

        protected override void GizmoMove(Vector3 newPos)
        { }

        protected override void GizmoMoveDelta(Vector3 delta)
        { }

        protected override void GizmoRotateY(float newAngle)
        { }

        protected override void GizmoRotateX(float newAngle)
        { }

        protected override void GizmoRotateZ(float newAngle)
        { }

        protected override void GizmoScaleX(float newScale)
        { }

        protected override void GizmoScaleY(float newScale)
        { }

        protected override void GizmoScaleZ(float newScale)
        { }
    }
}
