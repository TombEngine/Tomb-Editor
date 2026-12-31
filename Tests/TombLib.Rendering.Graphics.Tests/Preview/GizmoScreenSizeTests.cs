using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using static TestSupport.RenderingTestDevice;

namespace TombLib.Rendering.Graphics.Tests.Preview;

/// <summary>The gizmo that has the same size on the screen from every distance: what is drawn, what the pointer takes, and what a drag does.</summary>
[TestClass]
[TestCategory("PreviewRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class GizmoScreenSizeTests
{
    private const int Width = 900;
    private const int Height = 700;
    private const uint Yellow = 0xFFFFE040u;

    // In pixels.
    private const float RingRadius = 153.6f;

    private static readonly Vector3 s_middle = new(5000.0f, 600.0f, -3000.0f);

    [TestMethod]
    [DataRow(700.0f)]
    [DataRow(6000.0f)]
    [DataRow(150000.0f)]
    public void TheRingsHaveTheSameSizeFromEveryDistance(float distance)
    {
        var stage = new Stage(distance, pitch: 0.0f, yaw: 0.0f) { HasRings = true };

        // The camera looks along Z, so the ring around Z is a circle. Between the arrows it is alone.
        Vector2 direction = Vector2.Normalize(new Vector2(-1.0f, 1.0f));
        uint[] picture = stage.Draw();

        Vector2 At(float radius) => (new Vector2(Width, Height) * 0.5f) + (direction * radius);

        float outside = Enumerable.Range(0, Height / 2).Last(radius => picture[((int)At(radius).Y * Width) + (int)At(radius).X] != 0);

        Assert.AreEqual(RingRadius + 1.35f, outside, 1.5f);
        Assert.AreEqual(GizmoMode.RotateZ, stage.PickAt(At(RingRadius + 7.0f)));
        Assert.AreEqual(GizmoMode.None, stage.PickAt(At(RingRadius + 14.0f)));
    }

    [TestMethod]
    [DataRow(1.0f, 1600, 1200, 1.0f)]
    [DataRow(1.5f, 1600, 1200, 1.5f)]
    [DataRow(1.0f, 1600, 320, 0.5f)]
    [DataRow(2.0f, 640, 1200, 1.0f)]
    public void TheSizeFollowsTheDisplay_AndASmallView(float displayScale, int width, int height, float expected)
    {
        Matrix4x4 matrix = CreateCamera(4000.0f, 0.4f, 0.7f).GetViewProjectionMatrix(width, height);
        var view = new GizmoView(matrix, Vector3.Zero, new Vector2(width, height), displayScale);

        float pixel = new PixelSize(matrix, height).At(s_middle);

        Assert.AreEqual(expected * 0.1f, view.GetLength(s_middle) / pixel, 0.0001f);
    }

    [TestMethod]
    public void WithoutAPerspective_TheSizeIsTheSameEverywhere_AndBehindTheViewerThereIsNone()
    {
        var flat = new PixelSize(Matrix4x4.CreateOrthographic(2000.0f, 1000.0f, 1.0f, 100000.0f), 500.0f);
        var deep = new PixelSize(CreateCamera(4000.0f, 0.0f, 0.0f).GetViewProjectionMatrix(Width, Height), Height);

        Assert.AreEqual(2.0f, flat.At(new Vector3(0.0f, 0.0f, -10.0f)), 0.001f);
        Assert.AreEqual(2.0f, flat.At(new Vector3(500.0f, 100.0f, -9000.0f)), 0.001f);
        Assert.AreEqual(0.0f, deep.At(CreateCamera(8000.0f, 0.0f, 0.0f).GetPosition()));
    }

    [TestMethod]
    [DataRow(1500.0f, 0.0f, DisplayName = "Near")]
    [DataRow(9000.0f, 0.0f, DisplayName = "Usual")]
    [DataRow(80000.0f, 0.0f, DisplayName = "Far")]
    [DataRow(9000.0f, 35.0f, DisplayName = "Turned")]
    public void TheSquaresAreDrawnWhereTheyArePicked_AndThoseOnTheFarSidesAreFaint(float distance, float turned)
    {
        var stage = new Stage(distance) { Box = new Vector3(distance * 0.5f), Rotation = Quaternion.CreateFromYawPitchRoll(MathC.DegToRad(turned), 0.0f, 0.0f) };
        uint[] picture = stage.Draw();
        GizmoBox box = stage.State.Box!.Value;
        int farCount = 0;

        for (int side = 0; side < GizmoBox.HandleCount; side++)
        {
            Vector3 square = box.GetSquare(side);
            Vector3 across = Vector3.Zero;
            across[((side / 2) + 1) % 3] = square[((side / 2) + 1) % 3];
            Vector2 middle = stage.ToScreen(s_middle + box.GetHandle(side));
            Vector2 inside = stage.ToScreen(s_middle + box.GetHandle(side) + box.Axes.ToWorld(across * 0.8f));
            Vector2 outside = stage.ToScreen(s_middle + box.GetHandle(side) + box.Axes.ToWorld(across * 3.5f));
            uint color = picture[((int)middle.Y * Width) + (int)middle.X];
            int channel = (int)(color >> (16 - (side / 2 * 8))) & 0xFF;

            Assert.AreEqual(GizmoBox.GetMode(side), stage.PickAt(middle), $"The middle of side {side}");
            Assert.AreEqual(GizmoBox.GetMode(side), stage.PickAt(inside), $"Near the edge of side {side}");
            Assert.AreNotEqual(GizmoBox.GetMode(side), stage.PickAt(outside), $"Beside side {side}");

            if (box.IsFar(side))
            {
                farCount++;
                Assert.AreEqual(255 * 0.28f, channel, 8.0f, $"Side {side} is faint.");
            }
            else
            {
                Assert.IsTrue(channel > 230, $"Side {side} is {color:X8}.");
            }
        }

        Assert.IsTrue(farCount is 3 or 4, $"{farCount} sides look away.");
    }

    [TestMethod]
    public void AFarSquareUnderThePointer_IsNotFaint()
    {
        var stage = new Stage(9000.0f) { Box = new Vector3(4500.0f) };
        GizmoBox box = stage.State.Box!.Value;
        int side = Enumerable.Range(0, GizmoBox.HandleCount).First(side => box.IsFar(side));
        Vector2 middle = stage.ToScreen(s_middle + box.GetHandle(side));

        Assert.AreEqual(GizmoBox.GetMode(side), stage.PickAt(middle));
        uint color = stage.Draw()[((int)middle.Y * Width) + (int)middle.X];
        Assert.IsTrue(Enumerable.Range(0, 3).All(channel => (color >> (channel * 8) & 0xFF) > 130), $"{color:X8}");
    }

    [TestMethod]
    public void FromInsideOfABox_NoSquareIsFaint()
    {
        var stage = new Stage(9000.0f) { Box = new Vector3(60000.0f) };
        GizmoBox box = stage.State.Box!.Value;

        Assert.IsFalse(Enumerable.Range(0, GizmoBox.HandleCount).Any(box.IsFar));
    }

    // The middle of the box is behind the viewer, who still sees a side.
    [TestMethod]
    public void ASideOfALargeBoxHasItsHandle_WhenTheMiddleIsBehindTheViewer()
    {
        var stage = new Stage(3000.0f, pitch: 0.0f, yaw: 0.0f, Vector3.UnitZ * -6000.0f) { Box = new Vector3(16000.0f), HasRings = true };
        BaseGizmo.PublicState state = stage.State;
        int side = Enumerable.Range(0, GizmoBox.HandleCount).Single(side => state.Box!.Value.GetSquare(side) is { X: > 0.0f });
        Vector2 middle = stage.ToScreen(s_middle + state.Box!.Value.GetHandle(side));

        Assert.AreEqual(0.0f, state.Size);
        Assert.AreEqual(5, side);
        Assert.AreEqual(GizmoBox.GetMode(side), stage.PickAt(middle));
        Assert.AreNotEqual(0u, stage.Draw()[((int)middle.Y * Width) + (int)middle.X]);
    }

    [TestMethod]
    public void OnlyTheDraggedHandleIsDrawn_AndItIsYellow()
    {
        var stage = new Stage(9000.0f) { Box = new Vector3(4500.0f), HasRings = true, HasScale = true };
        GizmoMode[] handles = [GizmoMode.TranslateX, GizmoMode.TranslateY, GizmoMode.TranslateZ, GizmoMode.ScaleX, GizmoMode.ScaleY, GizmoMode.ScaleZ,
            .. Enumerable.Range(0, GizmoBox.HandleCount).Select(GizmoBox.GetMode)];

        foreach (GizmoMode handle in handles)
        {
            stage.Press(handle);
            uint[] colors = stage.Draw().Where(color => color != 0).Distinct().ToArray();
            stage.Release();

            Assert.IsTrue(colors.Length > 0, $"{handle}");
            Assert.IsTrue(colors.All(IsYellow), $"{handle}: {string.Join(", ", colors.Select(color => color.ToString("X8")))}");
        }

        foreach (GizmoMode handle in new[] { GizmoMode.RotateX, GizmoMode.RotateY, GizmoMode.RotateZ })
        {
            stage.Press(handle);
            uint[] colors = stage.Draw();
            stage.Release();

            Assert.IsTrue(colors.Count(IsYellow) > 500, $"{handle}");
            Assert.IsFalse(colors.Any(color => color is 0xFFFF0000u or 0xFF00FF00u or 0xFF0000FFu), $"{handle}: another handle is there.");
        }

        Assert.IsTrue(stage.Draw().Distinct().Count() > 4, "After the drag they are all back.");
    }

    [TestMethod]
    [DataRow(2000.0f)]
    [DataRow(40000.0f)]
    public void ADragFollowsThePointer(float distance)
    {
        var stage = new Stage(distance, pitch: 0.3f, yaw: 0.0f);
        Vector3 grabbed = s_middle + (Vector3.UnitX * stage.State.Size * 1.13f);

        Assert.AreEqual(GizmoMode.TranslateX, stage.PickAt(stage.ToScreen(grabbed)));
        stage.DragTo(stage.ToScreen(grabbed), stage.ToScreen(grabbed + (Vector3.UnitX * distance * 0.1f)));

        // The pointer takes the front of the tip, which is a little nearer than the axis.
        Assert.AreEqual(distance * 0.1f, stage.Location.X - s_middle.X, distance * 0.003f);
        Assert.AreEqual(s_middle.Y, stage.Location.Y);
    }

    [TestMethod]
    public void TheFixedSize_HasNoView()
    {
        var stage = new Stage(9000.0f) { Box = new Vector3(4500.0f), IsFixed = true };
        BaseGizmo.PublicState state = stage.State;

        Assert.IsNull(state.View);
        Assert.AreEqual(1536.0f, state.Size);
        Assert.AreEqual(45.0f, state.LineThickness);
        Assert.IsFalse(Enumerable.Range(0, GizmoBox.HandleCount).Any(side => state.Box!.Value.IsFar(side)));
    }

    private static bool IsYellow(uint color)
    {
        float light = ((color >> 16) & 0xFF) / 255.0f;

        return light > 0.9f && Enumerable.Range(0, 3).All(channel => Math.Abs((color >> (channel * 8) & 0xFF) - ((Yellow >> (channel * 8) & 0xFF) * light)) <= 2.0f);
    }

    private static ArcBallCamera CreateCamera(float distance, float pitch, float yaw, Vector3 ahead = default)
        => new(s_middle + ahead, pitch, yaw, -1.5f, 1.5f, distance, -1000000.0f, 1000000.0f, 50.0f * MathF.PI / 180.0f);

    private sealed class Stage(float distance, float pitch = 0.5f, float yaw = 0.6f, Vector3 ahead = default) : BaseGizmo
    {
        private readonly ArcBallCamera _camera = CreateCamera(distance, pitch, yaw, ahead);

        public Vector3? Box { get; init; }
        public Quaternion Rotation { get; init; } = Quaternion.Identity;
        public bool HasRings { get; init; }
        public bool HasScale { get; init; }
        public bool IsFixed { get; init; }
        public Vector3 Location { get; private set; } = s_middle;

        public PublicState State => GetPublicState();

        protected override GizmoView? View => IsFixed ? null : new GizmoView(ViewProjection, _camera.GetPosition(), new Vector2(Width, Height), 1.0f);

        protected override Vector3 Position => Location;
        protected override Vector3 Scale => Vector3.One;
        protected override Vector3? BoxSize => Box;
        protected override Quaternion TargetRotation => Rotation;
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
        protected override bool SupportScale => HasScale;
        protected override bool SupportRotationX => HasRings;
        protected override bool SupportRotationY => HasRings;
        protected override bool SupportRotationZ => HasRings;

        private Matrix4x4 ViewProjection => _camera.GetViewProjectionMatrix(Width, Height);

        public uint[] Draw()
        {
            using var device = CreateDevice();
            using var renderer = new GizmoRenderer(device);
            using var surface = new OffscreenSurface(device, Width, Height, antialias: false);
            byte[] pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, State, ViewProjection));

            AssertNoValidationErrors(device);
            return MemoryMarshal.Cast<byte, uint>(pixels).ToArray();
        }

        public Vector2 ToScreen(Vector3 position)
        {
            var clip = Vector4.Transform(position, ViewProjection);
            return new Vector2(((clip.X / clip.W) + 1.0f) * Width * 0.5f, (1.0f - (clip.Y / clip.W)) * Height * 0.5f);
        }

        public GizmoMode PickAt(Vector2 place)
        {
            _ = GizmoUpdateHoverEffect(DoPicking(GetRay(place)));
            return State.HoveredMode;
        }

        public void DragTo(Vector2 from, Vector2 to)
        {
            ActivateGizmo(DoPicking(GetRay(from))!);
            _ = MouseMoved(ViewProjection, GetRay(to));
            _ = MouseUp();
        }

        // Looks for a place where the pointer takes the handle.
        public void Press(GizmoMode handle)
        {
            for (int y = 0; y < Height; y += 3)
            {
                for (int x = 0; x < Width; x += 3)
                {
                    if (PickAt(new Vector2(x, y)) != handle)
                        continue;

                    ActivateGizmo(DoPicking(GetRay(new Vector2(x, y)))!);
                    return;
                }
            }

            Assert.Fail($"{handle} cannot be reached.");
        }

        public void Release()
        {
            _ = MouseUp();
            ResetInteraction();
        }

        protected override void GizmoMove(Vector3 newPos) => Location = newPos;
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoScaleX(float newScale) { }
        protected override void GizmoScaleY(float newScale) { }
        protected override void GizmoScaleZ(float newScale) { }
        protected override void GizmoRotateX(float newAngle) { }
        protected override void GizmoRotateY(float newAngle) { }
        protected override void GizmoRotateZ(float newAngle) { }

        private Ray GetRay(Vector2 place) => Ray.GetPickRay(place, ViewProjection, Width, Height);
    }
}
