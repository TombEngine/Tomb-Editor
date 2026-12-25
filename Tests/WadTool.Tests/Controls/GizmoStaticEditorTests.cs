#nullable enable

using System.Numerics;
using System.Reflection;
using TestSupport;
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

                    GizmoPointer.Drag(gizmo, s_handles[axis], direction, 300.0f);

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

            GizmoPointer.Drag(gizmo, GizmoMode.ScaleY, Vector3.UnitY, 300.0f);
            Assert.IsTrue(panel.StaticScale.Y > 1.1f && ScaleFactors.IsUniform(panel.StaticScale));

            panel.StaticScale = new Vector3(1.0f, 2.0f, 4.0f);
            GizmoPointer.Drag(gizmo, GizmoMode.ScaleY, Vector3.UnitY, -300.0f);
            Assert.IsTrue(panel.StaticScale.Y < 1.9f);
            Assert.AreEqual(panel.StaticScale.X * 2.0f, panel.StaticScale.Y, 0.0001f);
            Assert.AreEqual(panel.StaticScale.X * 4.0f, panel.StaticScale.Z, 0.0001f);
        });

    [TestMethod]
    public void TheArrowsFollowTheStaticOnlyWhenTheyAreTold_AndTheScaleHandlesAlways()
        => Run(static (panel, gizmo) =>
        {
            panel.StaticRotation = new Vector3(0.0f, MathF.PI / 2.0f, 0.0f);

            Assert.IsTrue(gizmo.GetPublicState().ArrowAxes.IsWorld);
            Assert.IsFalse(gizmo.GetPublicState().ScaleAxes.IsWorld);

            var before = panel.StaticPosition;
            GizmoPointer.Drag(gizmo, GizmoMode.TranslateX, Vector3.UnitX, 100.0f);
            Assert.AreEqual(0.0f, Vector3.Distance(new Vector3(100.0f, 0.0f, 0.0f), panel.StaticPosition - before), 0.05f);

            panel.Configuration.Gizmo_ArrowsFollowObject = true;
            before = panel.StaticPosition;
            GizmoPointer.Drag(gizmo, GizmoMode.TranslateX, -Vector3.UnitZ, 100.0f);
            Assert.AreEqual(0.0f, Vector3.Distance(new Vector3(0.0f, 0.0f, -100.0f), panel.StaticPosition - before), 0.05f);
        });

    [TestMethod]
    public void TheTextTellsTheChangeOfADrag_AndIsAsBeforeWithoutOne()
        => Run(static (panel, gizmo) =>
        {
            typeof(PanelRenderingStaticEditor).GetField("_gizmo", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, gizmo);
            panel.StaticScale = new Vector3(2.0f);

            Assert.AreEqual($"Position: {panel.StaticPosition}\nRotation: {Vector3.Zero}\nScale: 2", panel.GetTransformText());

            string text = string.Empty;
            GizmoPointer.Drag(gizmo, GizmoMode.TranslateY, Vector3.UnitY, 64.0f, () => text = panel.GetTransformText());
            StringAssert.Contains(text, "(moved by 64 along Y)\nRotation: ");

            GizmoPointer.TurnAroundY(gizmo, -20.0f, () => text = panel.GetTransformText());
            StringAssert.Contains(text, "(turned by -20 degrees around Y)\nScale: 2");
            Assert.AreEqual(-20.0f, panel.StaticRotation.Y * 180.0f / MathF.PI, 0.01f);

            panel.StaticRotation = Vector3.Zero;
            GizmoPointer.Drag(gizmo, GizmoMode.ScaleY, Vector3.UnitY, 300.0f, () => text = panel.GetTransformText());
            StringAssert.EndsWith(text, $"Scale: {panel.StaticScale.X} (scaled by {panel.StaticScale.X / 2.0f:0.###})");

            panel.KeepProportions = false;
            GizmoPointer.Drag(gizmo, GizmoMode.ScaleY, Vector3.UnitY, 300.0f, () => text = panel.GetTransformText());
            StringAssert.EndsWith(text, " along Y)");
            Assert.IsFalse(panel.GetTransformText().Contains('('));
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

    private static void Run(Action<PanelRenderingStaticEditor, GizmoStaticEditor> body)
        => StaUiThread.Run(() =>
        {
            using var panel = new PanelRenderingStaticEditor { StaticPosition = new Vector3(100.0f, 200.0f, -300.0f) };
            panel.Configuration = new Configuration();

            body(panel, new GizmoStaticEditor(panel));
        });
}
