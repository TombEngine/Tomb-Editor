#nullable enable

using System.Numerics;
using TestSupport;
using TombLib;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using WadTool.Controls;
using WadTool.Operations;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>The scale handles of the static editor.</summary>
[TestClass]
[DoNotParallelize]
public sealed class GizmoStaticEditorTests
{
    private static readonly GizmoMode[] s_handles = [GizmoMode.ScaleX, GizmoMode.ScaleY, GizmoMode.ScaleZ];

    [TestMethod]
    public void AHandleStretchesTheTurnedStaticAlongItself_AndOnlyThere()
        => Run(static (panel, gizmo) =>
        {
            panel.KeepProportions = false;

            foreach (var rotation in new[] { Vector3.Zero, new Vector3(0, MathF.PI / 2.0f, 0), new Vector3(0.4f, 1.1f, -0.7f) })
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    panel.StaticRotation = rotation;
                    panel.StaticScale = Vector3.One;

                    var corner = Vector3.Zero;
                    corner[axis] = axis == 2 ? -100.0f : 100.0f;
                    var place = Vector3.Transform(corner, panel.GizmoTransform);
                    var direction = Vector3.Normalize(place - panel.StaticPosition);

                    Drag(gizmo, panel, s_handles[axis], direction);

                    var expected = Vector3.One;
                    expected[axis] = panel.StaticScale[axis];
                    Assert.IsTrue(panel.StaticScale[axis] > 1.1f, s_handles[axis] + " got " + panel.StaticScale);
                    Assert.AreEqual(expected, panel.StaticScale);

                    var moved = Vector3.Transform(corner, panel.GizmoTransform) - place;
                    Assert.AreEqual(1.0f, Vector3.Dot(Vector3.Normalize(moved), direction), 0.0001f, "The side at the handle goes where the handle goes.");
                }
            }
        });

    [TestMethod]
    public void WithProportionsEveryHandleScalesAll_AndAStaticCanGetSmaller()
        => Run(static (panel, gizmo) =>
        {
            Assert.IsTrue(panel.KeepProportions);

            Drag(gizmo, panel, GizmoMode.ScaleY, Vector3.UnitY);
            Assert.IsTrue(panel.StaticScale.Y > 1.1f && ScaleFactors.IsUniform(panel.StaticScale));

            panel.StaticScale = new Vector3(1.0f, 2.0f, 4.0f);
            Drag(gizmo, panel, GizmoMode.ScaleY, Vector3.UnitY, -1.0f);
            Assert.IsTrue(panel.StaticScale.Y < 1.9f);
            Assert.AreEqual(panel.StaticScale.X * 2.0f, panel.StaticScale.Y, 0.0001f);
            Assert.AreEqual(panel.StaticScale.X * 4.0f, panel.StaticScale.Z, 0.0001f);
        });

    [TestMethod]
    public void TheEditorAndTheResizeGiveTheSameMesh()
        => Run(static (panel, _) =>
        {
            var wad = WadFixture.Create();
            var wadStatic = wad.Statics[new WadStaticId(5)];
            panel.StaticPosition = Vector3.Zero;
            panel.StaticScale = new Vector3(2.0f, 0.5f, 3.0f);

            var edited = wadStatic.Mesh.Clone();
            panel.StaticTransform.Apply(edited);

            CollectionAssert.AreEqual(((WadStatic)WadModelResize.Resize(wad, wadStatic, panel.StaticScale, false)!).Mesh.ToByteArray(), edited.ToByteArray());
        });

    // Presses the handle from the side and moves the pointer along the direction.
    private static void Drag(GizmoStaticEditor gizmo, PanelRenderingStaticEditor panel, GizmoMode handle, Vector3 direction, float sign = 1.0f)
    {
        var side = Vector3.Normalize(Vector3.Cross(direction, MathF.Abs(direction.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));

        for (float distance = 1.0f; distance < 4096.0f; distance += 4.0f)
        {
            var point = panel.StaticPosition + (direction * distance);
            var ray = new Ray(point + (side * 5000.0f), -side);

            if (gizmo.DoPicking(ray) is not { } picked)
                continue;

            gizmo.ActivateGizmo(picked);

            if (gizmo.GetPublicState().ActiveMode != handle)
            {
                _ = gizmo.MouseUp();
                continue;
            }

            var view = Matrix4x4.CreateLookAt(ray.Position, point, direction);
            _ = gizmo.MouseMoved(view, new Ray(ray.Position + (direction * sign * 300.0f), -side));
            _ = gizmo.MouseUp();
            return;
        }

        Assert.Fail("The handle " + handle + " is not where it was looked for.");
    }

    private static void Run(Action<PanelRenderingStaticEditor, GizmoStaticEditor> body)
        => StaUiThread.Run(() =>
        {
            using var panel = new PanelRenderingStaticEditor { StaticPosition = new Vector3(100.0f, 200.0f, -300.0f) };
            panel.Configuration = new Configuration();

            body(panel, new GizmoStaticEditor(panel));
        });
}
