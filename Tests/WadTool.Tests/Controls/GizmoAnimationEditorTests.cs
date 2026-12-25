#nullable enable

using System.Numerics;
using System.Reflection;
using TombLib.Graphics;
using WadTool.Controls;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>The gizmo of the animation editor: the arrows of the root along the grid and along its own axes, and the words of a drag.</summary>
[TestClass]
[DoNotParallelize]
public sealed class GizmoAnimationEditorTests
{
    [TestMethod]
    public void TheArrowsOfATurnedRootMoveItAlongTheGridOrAlongItself()
        => Run(static (editor, panel, gizmo) =>
        {
            var keyFrame = editor.Editor.CurrentKeyFrame;
            var turn = Quaternion.CreateFromYawPitchRoll(0.9f, 0.4f, -0.3f);
            editor.Editor.UpdateTransform(0, turn, new Vector3(10.0f, 20.0f, 30.0f));
            panel.Model.BuildAnimationPose(keyFrame);
            editor.Editor.Edit.End();

            Assert.IsFalse(editor.ViewOptions.ArrowsFollowObject, "Along the grid as always, until the user wants the other.");
            CheckArrow(GizmoMode.TranslateX, Vector3.UnitX, "along X)");
            CheckArrow(GizmoMode.TranslateZ, -Vector3.UnitZ, "along Z)");

            editor.ViewOptions.ArrowsFollowObject = true;
            CheckArrow(GizmoMode.TranslateX, Vector3.Transform(Vector3.UnitX, turn), "along its own X)");
            CheckArrow(GizmoMode.TranslateY, Vector3.Transform(Vector3.UnitY, turn), "along its own Y)");
            CheckArrow(GizmoMode.TranslateZ, Vector3.Transform(-Vector3.UnitZ, turn), "along its own Z)");

            void CheckArrow(GizmoMode arrow, Vector3 direction, string words)
            {
                var before = keyFrame.Translations[0];
                var shown = panel.GizmoPosition;
                string text = string.Empty;

                GizmoPointer.Drag(gizmo, arrow, direction, 100.0f, () => text = panel.GetText(0));

                AssertNear(direction * 100.0f, keyFrame.Translations[0] - before, "The stored position");
                AssertNear(direction * 100.0f, panel.GizmoPosition - shown, "The shown position");
                Assert.AreEqual(0.0f, Vector3.Distance(Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitX, keyFrame.Quaternions[0])), 0.001f, "The rotation stays.");
                StringAssert.Contains(text, "(moved by " + (arrow == GizmoMode.TranslateZ ? "-100 " : "100 ") + words);
                editor.Editor.Edit.End();
            }
        });

    [TestMethod]
    public void TheTextTellsATurnWhileItIsDragged_AndNothingAfterwards()
        => Run(static (editor, panel, gizmo) =>
        {
            panel.Configuration.RenderingItem_ShowDebugInfo = false;
            Assert.AreEqual(string.Empty, panel.GetText(0));

            string text = string.Empty;
            GizmoPointer.TurnAroundY(gizmo, 35.0f, () => text = panel.GetText(0));

            StringAssert.Contains(text, "Rotation in degrees: ");
            StringAssert.Contains(text, "(turned by 35 degrees around Y)");
            Assert.AreEqual(string.Empty, panel.GetText(0));
        });

    private static void Run(Action<AnimationEditorWindowViewModel, PanelRenderingAnimationEditor, GizmoAnimationEditor> body)
        => AnimationEditorInWindow.Run((editor, view, _) =>
        {
            var panel = (PanelRenderingAnimationEditor)typeof(AnimationEditorWindow).GetField("_panel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

            // A view that draws nothing was not told its editor.
            typeof(PanelRenderingAnimationEditor).GetField("_editor", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, editor.Editor);
            panel.Configuration = editor.Configuration;

            var gizmo = new GizmoAnimationEditor(editor.Editor, panel);
            typeof(PanelRenderingAnimationEditor).GetField("_gizmo", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, gizmo);

            editor.Select(1);
            panel.SelectedMesh = panel.Model.Meshes[0];

            body(editor, panel, gizmo);
        });

    private static void AssertNear(Vector3 expected, Vector3 actual, string what)
        => Assert.AreEqual(0.0f, Vector3.Distance(expected, actual), 0.05f, what + " went by " + actual + " instead of " + expected);
}
