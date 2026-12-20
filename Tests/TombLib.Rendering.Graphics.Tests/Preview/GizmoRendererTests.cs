using System.Numerics;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;

namespace TombLib.Rendering.Graphics.Tests.Preview;

[TestClass]
public sealed class GizmoRendererTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void TranslationHighlightPersistsDuringDragAndClearsOnCancellation()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        using var device = new VkDevice(WindowSystem.Headless);
        Assert.IsTrue(device.ValidationEnabled);
        using var renderer = new GizmoRenderer(device);
        using var surface = new OffscreenSurface(device, 401, 401, antialias: false);
        var gizmo = new TranslationGizmo();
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
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    private sealed class TranslationGizmo : BaseGizmo
    {
        protected override Vector3 Position => Vector3.Zero;
        protected override Vector3 Scale => Vector3.One;
        protected override float RotationX => 0.0f;
        protected override float RotationY => 0.0f;
        protected override float RotationZ => 0.0f;
        protected override float Size => 128.0f;
        protected override float CenterCubeSize => 8.0f;
        protected override float TranslationConeSize => 20.0f;
        protected override float ScaleCubeSize => 8.0f;
        protected override float LineThickness => 4.0f;
        protected override GizmoOrientation Orientation => GizmoOrientation.Normal;
        protected override bool SupportTranslateX => true;
        protected override bool SupportTranslateY => false;
        protected override bool SupportTranslateZ => false;
        protected override bool SupportScale => false;
        protected override bool SupportRotationX => false;
        protected override bool SupportRotationY => false;
        protected override bool SupportRotationZ => false;

        protected override void GizmoMove(Vector3 newPos) { }
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoScaleX(float newScale) { }
        protected override void GizmoScaleY(float newScale) { }
        protected override void GizmoScaleZ(float newScale) { }
        protected override void GizmoRotateX(float newAngle) { }
        protected override void GizmoRotateY(float newAngle) { }
        protected override void GizmoRotateZ(float newAngle) { }
    }
}
