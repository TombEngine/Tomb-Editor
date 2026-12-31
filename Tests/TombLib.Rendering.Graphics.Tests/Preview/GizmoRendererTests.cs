using System.Numerics;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using static TestSupport.RenderingTestDevice;

namespace TombLib.Rendering.Graphics.Tests.Preview;

[TestClass]
[TestCategory("PreviewRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class GizmoRendererTests
{
    [TestMethod]
    [DataRow(GizmoOrientation.Normal, 1)]
    [DataRow(GizmoOrientation.UpsideDown, -1)]
    public void ShortVerticalHandleCanBeGrabbedAtTheVisibleConeBase(GizmoOrientation orientation, int sign)
    {
        using var device = CreateDevice();
        using var renderer = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new AxisGizmo { Vertical = true, Direction = orientation };
        var projection = Matrix4x4.CreateScale(0.001f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, gizmo.GetPublicState(), projection));
        int row = 200 - sign * 138;
        Assert.AreEqual(0xFF00FF00u, BitConverter.ToUInt32(pixels, (row * 401 + 212) * 4));

        Ray PointAt(float x) => new(new Vector3(x, sign * 690, -1000), Vector3.UnitZ);

        Assert.IsNull(gizmo.DoPicking(PointAt(130)));
        var hit = gizmo.DoPicking(PointAt(60));
        Assert.IsNotNull(hit);
        gizmo.ActivateGizmo(hit);
        Assert.AreEqual(GizmoMode.TranslateY, gizmo.GetPublicState().ActiveMode);
        gizmo.MouseMoved(projection, PointAt(60));
        Assert.AreEqual(0.0f, gizmo.Location.Y, 0.001f);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void HandlesUseConfiguredDiametersAndExtendPastTheTranslationGrabPoint()
    {
        using var device = CreateDevice();
        using var renderer = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new AxisGizmo();
        var projection = Matrix4x4.CreateScale(0.005f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
        var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, gizmo.GetPublicState(), projection));

        uint Pixel(int x, int y) => BitConverter.ToUInt32(pixels, ((200 - y) * 401 + 200 + x) * 4);

        Assert.AreEqual(0xFFFF0000u, Pixel(100, 1));
        Assert.AreEqual(0u, Pixel(100, 3));
        Assert.AreEqual(0xFF0000FFu, Pixel(-128, 0));
        Assert.AreEqual(0u, Pixel(-131, 0));
        Assert.AreEqual(0xFFFF0000u, Pixel(144, 4));
        Assert.AreEqual(0u, Pixel(144, 9));
        Assert.AreEqual(0xFFFF0000u, Pixel(155, 0));
        Assert.AreEqual(0u, Pixel(161, 0));
        Assert.AreNotEqual(0xFFFFFFFFu, Pixel(0, 0));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void ClosestHandleWinsWithinEachGizmoWithoutOcclusionFromPreviousGeometry()
    {
        using var device = CreateDevice();
        using var first = new GizmoRenderer(device);
        using var second = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new AxisGizmo();
        var projection = Matrix4x4.CreateScale(0.005f, 0.005f, 0.002f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);

        uint Center(bool overlay)
        {
            var pixels = surface.Draw(Vector4.Zero, commands =>
            {
                first.Render(commands, gizmo.GetPublicState(), projection);

                if (overlay)
                    second.Render(commands, gizmo.GetPublicState(), Matrix4x4.CreateTranslation(-100, 0, 0) * projection);
            });

            return BitConverter.ToUInt32(pixels, (200 * 401 + 201) * 4);
        }

        // The near side of the X ring crosses in front of the blue Z scale cube.
        gizmo.GizmoUpdateHoverEffect(gizmo.DoPicking(new Ray(new Vector3(144, 0, -100), Vector3.UnitZ)));
        Assert.AreEqual(0xFFFF0000u, Center(false));
        Assert.AreEqual(0xFFFF9999u, Center(true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void TranslationHighlightPersistsDuringDragAndClearsOnCancellation()
    {
        using var device = CreateDevice();
        using var renderer = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new AxisGizmo();
        var projection = Matrix4x4.CreateScale(0.005f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);

        uint ShaftColor()
        {
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, gizmo.GetPublicState(), projection));
            return BitConverter.ToUInt32(pixels, (200 * 401 + 300) * 4);
        }

        Assert.AreEqual(0xFFFF0000u, ShaftColor());
        var hit = gizmo.DoPicking(new Ray(new Vector3(144, 0, -100), Vector3.UnitZ));
        Assert.IsNotNull(hit);
        gizmo.GizmoUpdateHoverEffect(hit);
        Assert.AreEqual(0xFFFF9999u, ShaftColor());

        gizmo.ActivateGizmo(hit);
        gizmo.GizmoUpdateHoverEffect(null);
        Assert.AreEqual(0xFFFF9999u, ShaftColor());

        gizmo.ResetInteraction();
        Assert.AreEqual(0xFFFF0000u, ShaftColor());
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ObliqueTranslationKeepsTheGrabPointUnderThePointer(bool rolled)
    {
        var gizmo = new AxisGizmo();
        var direction = rolled ? new Vector3(0.6f, 0.8f, 0) : new Vector3(0.6f, 0, 0.8f);
        var origin = new Vector3(128 * 1.13f, 0, 0) - direction * 200;
        var view = Matrix4x4.CreateLookAt(origin, origin + direction, rolled ? Vector3.UnitX : Vector3.UnitY);
        var projection = Matrix4x4.CreateOrthographic(400, 400, 1, 1000);
        var ray = new Ray(origin, direction);
        var hit = gizmo.DoPicking(ray);
        Assert.IsNotNull(hit);
        gizmo.ActivateGizmo(hit);

        gizmo.MouseMoved(view * projection, ray);
        Assert.AreEqual(0.0f, gizmo.Location.X, 0.001f);

        gizmo.MouseMoved(view * projection, new Ray(origin + Vector3.UnitX * 25, direction));
        Assert.AreEqual(25.0f, gizmo.Location.X, 0.001f);
    }

    [TestMethod]
    public void PerspectiveScalingReturnsToTheOriginalSizeAtTheGrabPoint()
    {
        var gizmo = new AxisGizmo();
        var direction = new Vector3(0.6f, 0, 0.8f);
        var target = new Vector3(64, 0, 0);
        var origin = target - direction * 200;
        var view = Matrix4x4.CreateLookAt(origin, target, Vector3.UnitY);
        var projection = Matrix4x4.CreatePerspectiveFieldOfView(1.0f, 1.5f, 1, 1000);
        var ray = new Ray(origin, direction);
        var hit = gizmo.DoPicking(ray);
        Assert.IsNotNull(hit);
        gizmo.ActivateGizmo(hit);

        gizmo.MouseMoved(view * projection, new Ray(origin, Vector3.Normalize(target + Vector3.UnitX * 25 - origin)));
        Assert.IsTrue(gizmo.WidthFactor > 1.0f);

        gizmo.MouseMoved(view * projection, ray);
        Assert.AreEqual(1.0f, gizmo.WidthFactor, 0.00001f);
    }

    [TestMethod]
    [DataRow(GizmoMode.RotateX, 0xFF0000)]
    [DataRow(GizmoMode.RotateY, 0x00FF00)]
    [DataRow(GizmoMode.RotateZ, 0x0000FF)]
    public void RotationSectorAndSpokeFollowThePointerOnBothSidesOfEachRing(GizmoMode mode, int channel)
    {
        using var device = CreateDevice();
        using var renderer = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new AxisGizmo { EnableYaw = true };
        var (normal, up) = mode switch
        {
            GizmoMode.RotateX => (Vector3.UnitX, Vector3.UnitY),
            GizmoMode.RotateY => (Vector3.UnitY, Vector3.UnitZ),
            _ => (Vector3.UnitZ, Vector3.UnitY)
        };
        var right = Vector3.Cross(up, normal);
        var view = Matrix4x4.CreateLookAt(Vector3.Zero, -normal, up);
        var hit = gizmo.DoPicking(new Ray(-right * 128 - normal * 200, normal));
        Assert.IsNotNull(hit);
        gizmo.ActivateGizmo(hit);
        Assert.AreEqual(mode, gizmo.GetPublicState().ActiveMode);

        foreach (int side in new[] { -1, 1 })
        {
            float scale = side < 0 ? 0.0025f : 0.005f;
            int distance = side < 0 ? 72 : 145;
            var projection = view * Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(0, 0, 0.5f);
            gizmo.MouseMoved(projection, new Ray(up * (side * 160) - normal * 200, normal));
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, gizmo.GetPublicState(), projection));

            uint Pixel(int x, int y) => BitConverter.ToUInt32(pixels, ((200 - y) * 401 + 200 + x) * 4);

            Assert.AreEqual(0xFFFFFFFFu, Pixel(0, side * distance));
            Assert.AreEqual(0u, Pixel(-1, side * distance));
            Assert.AreEqual(0u, Pixel(1, side * distance));
            Assert.AreEqual(0u, Pixel(0, -side * distance));
            Assert.IsTrue((Pixel(-30, side * 35) & channel) > 0);
            Assert.AreEqual(0u, Pixel(-30, -side * 35));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void TiltedRingUsesItsLocalAxesAndKeepsTheLastAngleAtThePivot()
    {
        var gizmo = new AxisGizmo { Tilt = MathF.PI / 2.0f };
        var rotation = Matrix4x4.CreateRotationX(gizmo.Tilt);
        var normal = Vector3.TransformNormal(Vector3.UnitZ, rotation);

        Ray PointAt(Vector3 local) => new(Vector3.Transform(local, rotation) - normal * 200, normal);

        var hit = gizmo.DoPicking(PointAt(-Vector3.UnitX * 128));
        Assert.IsNotNull(hit);
        gizmo.ActivateGizmo(hit);
        Assert.AreEqual(GizmoMode.RotateZ, gizmo.GetPublicState().ActiveMode);
        Assert.AreEqual(128.0f, gizmo.GetPublicState().RotationLastMouseRadius, 0.0001f);

        gizmo.MouseMoved(Matrix4x4.Identity, PointAt(Vector3.UnitY * 128));
        Assert.AreEqual(-MathF.PI / 2.0f, gizmo.Roll, 0.0001f);

        gizmo.MouseMoved(Matrix4x4.Identity, PointAt(Vector3.Zero));
        Assert.AreEqual(-MathF.PI / 2.0f, gizmo.Roll, 0.0001f);

        gizmo.MouseMoved(Matrix4x4.Identity, PointAt(-Vector3.UnitX * 128));
        Assert.AreEqual(0.0f, gizmo.Roll, 0.0001f);
    }

    [TestMethod]
    [DataRow(60.0f, false, DisplayName = "On the side")]
    [DataRow(128.0f, true, DisplayName = "Past the tip of the arrow, with a line to the side")]
    public void TheHandleOfASideIsDrawnWhereItIsPicked_AndLightsUp(float side, bool isOffTheSide)
    {
        using var device = CreateDevice();
        using var renderer = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new AxisGizmo { Box = new Vector3(side * 2.0f) };
        var projection = Matrix4x4.CreateScale(0.005f) * Matrix4x4.CreateTranslation(0, 0, 0.5f);

        // The side that looks along -X, where there is no arrow.
        int handle = (int)MathF.Round(gizmo.GetPublicState().Box!.Value.GetHandle(1).X);

        uint Pixel(int x, int y)
        {
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, gizmo.GetPublicState(), projection));
            return BitConverter.ToUInt32(pixels, ((200 - y) * 401 + 200 + x) * 4);
        }

        Assert.AreEqual(isOffTheSide, handle != -side);
        Assert.AreEqual(0xFFFF0000u, Pixel(handle, 3));
        Assert.AreEqual(isOffTheSide ? 0xFFFF0000u : 0u, Pixel(handle + 8, 0), "The line goes from the side to the handle.");
        Assert.AreEqual(0u, Pixel(handle - 8, 0));

        var hit = gizmo.DoPicking(new Ray(new Vector3(handle, 3, -200), Vector3.UnitZ));
        Assert.IsNotNull(hit);
        gizmo.GizmoUpdateHoverEffect(hit);
        Assert.AreEqual(0xFFFF9999u, Pixel(handle, 3));
        AssertNoValidationErrors(device);
    }

    private sealed class AxisGizmo : BaseGizmo
    {
        public Vector3? Box { get; init; }
        public Vector3 Location { get; private set; }
        public bool Vertical { get; init; }
        public GizmoOrientation Direction { get; init; }
        public bool EnableYaw { get; init; }
        public float Tilt { get; init; }
        public float Roll { get; private set; }
        public float WidthFactor { get; private set; } = 1.0f;

        protected override Vector3 Position => Location;
        protected override Vector3 Scale => new(WidthFactor, 1, 1);
        protected override Vector3? BoxSize => Box;
        protected override float RotationX => Tilt;
        protected override float RotationY => 0.0f;
        protected override float RotationZ => Roll;
        protected override float Size => Vertical ? 768.0f : 128.0f;
        protected override float CenterCubeSize => 8.0f;
        protected override float TranslationConeSize => Vertical ? 220.0f : 20.0f;
        protected override float ScaleCubeSize => 8.0f;
        protected override float LineThickness => 4.0f;
        protected override GizmoOrientation Orientation => Direction;
        protected override bool SupportTranslateX => true;
        protected override bool SupportTranslateY => Vertical;
        protected override bool SupportTranslateZ => false;
        protected override bool SupportScale => true;
        protected override bool SupportRotationX => true;
        protected override bool SupportRotationY => EnableYaw;
        protected override bool SupportRotationZ => true;

        protected override void GizmoMove(Vector3 newPos) => Location = newPos;
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoScaleX(float newScale) => WidthFactor = newScale;
        protected override void GizmoScaleY(float newScale) { }
        protected override void GizmoScaleZ(float newScale) { }
        protected override void GizmoRotateX(float newAngle) { }
        protected override void GizmoRotateY(float newAngle) { }
        protected override void GizmoRotateZ(float newAngle) => Roll = newAngle;
    }
}
