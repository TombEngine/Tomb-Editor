using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Controls;

[TestClass]
[DoNotParallelize]
public sealed class PanelRenderingAnimationEditorTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void OrbitResumesAtTheReleasePointAfterAMultiButtonDrag()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var moveable = CreateMoveable();
            var wad = new Wad2();
            wad.Add(moveable.Id, moveable);
            var editor = new AnimationEditor(scope.Tool, wad, moveable.Id);
            editor.CurrentAnim = editor.Animations[0];
            using var panel = new PanelRenderingAnimationEditor();
            panel.InitializeRendering(editor, null);
            var window = new Window
            {
                Content = panel,
                Width = 400,
                Height = 400,
                Left = -10000,
                ShowActivated = false,
                ShowInTaskbar = false
            };

            try
            {
                window.Show();
                window.UpdateLayout();
                nint start = (100 << 16) | 100;
                nint release = start + 80;
                float initial = panel.Camera.RotationY;
                SendMessage(panel.Handle, 0x0204, 2, start);
                SendMessage(panel.Handle, 0x0207, 18, start);
                SendMessage(panel.Handle, 0x0200, 18, release);
                SendMessage(panel.Handle, 0x0208, 2, release);
                Assert.IsTrue(panel.Capture);
                SendMessage(panel.Handle, 0x0200, 2, release);
                Assert.AreEqual(initial, panel.Camera.RotationY);

                SendMessage(panel.Handle, 0x0200, 2, release + 12);
                Assert.AreNotEqual(initial, panel.Camera.RotationY);
                SendMessage(panel.Handle, 0x0205, 0, release + 12);
                Assert.IsFalse(panel.Capture);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void RotationRingRequiresASelectedBoneAndPublishesTheUpdatedPoseDuringDrag()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var tool = scope.Tool;
            tool.Configuration.AnimationEditor_ShowGizmo = true;
            var moveable = CreateMoveable();
            var wad = new Wad2();
            wad.Moveables.Add(moveable.Id, moveable);
            scope.Destination = wad;
            var editor = new AnimationEditor(tool, wad, moveable.Id);
            editor.CurrentAnim = editor.Animations[0];
            using var panel = new PanelRenderingAnimationEditor();
            panel.InitializeRendering(editor, null);
            panel.Camera = new ArcBallCamera(Vector3.Zero, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
            var window = new Window
            {
                Content = panel,
                Width = 400,
                Height = 400,
                Left = -10000,
                ShowActivated = false,
                ShowInTaskbar = false
            };

            try
            {
                window.Show();
                int picks = 0;
                tool.EditorEventRaised += message =>
                {
                    if (message is WadToolClass.AnimationEditorGizmoPickedEvent)
                        picks++;
                };

                var size = panel.ClientSize;
                float offset = tool.Configuration.GizmoAnimationEditor_Size / MathF.Sqrt(2.0f);
                var projected = Vector4.Transform(new Vector4(offset, offset, 0, 1), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
                int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
                int y = (int)Math.Round((1.0f - projected.Y / projected.W) * size.Height * 0.5f);

                void Click()
                {
                    nint point = (y << 16) | x;
                    SendMessage(panel.Handle, 0x0201, 1, point);
                    SendMessage(panel.Handle, 0x0202, 0, point);
                }

                Click();
                Assert.AreEqual(0, picks);
                Assert.AreSame(panel.Model.Meshes[0], panel.SelectedMesh);

                panel.Update();
                Assert.IsNull(panel.RenderingError);
                var originalPose = panel.Model.AnimationTransforms[0];
                panel.Model.AnimationTransforms[0] = Matrix4x4.CreateTranslation(4096, 0, 0);
                panel.Invalidate();
                Click();
                Assert.AreEqual(1, picks);
                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Click();
                Assert.AreEqual(1, picks);
                Assert.IsNull(panel.SelectedMesh);

                panel.Model.AnimationTransforms[0] = originalPose;
                panel.SelectedMesh = panel.Model.Meshes[0];
                panel.Update();
                picks = 0;
                panel.Camera.MoveCameraLinear(new Vector3(4096, 0, 0));
                panel.Invalidate();
                Click();
                Assert.AreEqual(1, picks);
                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Click();
                Assert.AreEqual(1, picks);
                Assert.IsNull(panel.SelectedMesh);

                panel.Camera.MoveCameraLinear(new Vector3(-4096, 0, 0));
                panel.Update();
                Click();
                Assert.AreSame(panel.Model.Meshes[0], panel.SelectedMesh);
                tool.Configuration.AnimationEditor_ShowGizmo = false;
                Click();
                Assert.AreEqual(1, picks);

                tool.Configuration.AnimationEditor_ShowGizmo = true;
                var rotation = editor.CurrentKeyFrame.Quaternions[0];
                SendMessage(panel.Handle, 0x0201, 1, (y << 16) | x);
                Assert.AreEqual(2, picks);
                panel.DisablePicking = true;
                panel.DisablePicking = false;
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 25));
                SendMessage(panel.Handle, 0x0202, 0, (y << 16) | (x + 25));
                Assert.AreEqual(rotation, editor.CurrentKeyFrame.Quaternions[0]);

                Quaternion? displayed = null;
                panel.PointerDragged += (_, _) => displayed = editor.CurrentKeyFrame.Quaternions[0];
                SendMessage(panel.Handle, 0x0201, 1, (y << 16) | x);
                Assert.AreEqual(3, picks);
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 25));
                var firstRotation = editor.CurrentKeyFrame.Quaternions[0];
                Assert.AreNotEqual(rotation, firstRotation);
                Assert.AreEqual(firstRotation, displayed);

                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 35));
                var lastRotation = editor.CurrentKeyFrame.Quaternions[0];
                Assert.AreNotEqual(firstRotation, lastRotation);
                Assert.AreEqual(lastRotation, displayed);

                // WM_CANCELMODE ends the drag even if the next message still carries MK_LBUTTON.
                SendMessage(panel.Handle, 0x001F, 0, 0);
                displayed = null;
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 45));
                SendMessage(panel.Handle, 0x0202, 0, (y << 16) | (x + 45));
                Assert.IsNull(displayed);
                Assert.AreEqual(lastRotation, editor.CurrentKeyFrame.Quaternions[0]);

                panel.Update();
                float arrow = tool.Configuration.GizmoAnimationEditor_Size * 1.13f;
                var tip = Vector4.Transform(new Vector4(arrow, 0, 0, 1), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
                int arrowX = (int)Math.Round((1.0f + tip.X / tip.W) * size.Width * 0.5f);
                int row = (size.Height / 2) << 16;
                SendMessage(panel.Handle, 0x0201, 1, row | arrowX);
                SendMessage(panel.Handle, 0x0200, 1, row | (arrowX + 30));
                var moved = editor.CurrentKeyFrame.Translations[0];
                Assert.AreNotEqual(Vector3.Zero, moved);

                // Repeated input before the next draw must not apply the same translation twice.
                SendMessage(panel.Handle, 0x0200, 1, row | (arrowX + 30));
                Assert.AreEqual(moved.X, editor.CurrentKeyFrame.Translations[0].X, 0.001f);

                // Changing the timeline during a drag must not transfer the gesture to another frame.
                var original = editor.CurrentKeyFrame;
                var next = original.Clone();
                editor.CurrentAnim.DirectXAnimation.KeyFrames.Add(next);
                editor.CurrentFrameIndex = 1;
                SendMessage(panel.Handle, 0x0200, 1, row | (arrowX + 60));
                Assert.AreEqual(moved, original.Translations[0]);
                Assert.AreEqual(moved, next.Translations[0]);
                Assert.IsFalse(panel.Capture);
                SendMessage(panel.Handle, 0x0202, 0, row | (arrowX + 60));
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(false)]
    [DataRow(true)]
    public void RigidBonePickingFollowsTheDisplayedFrameUntilTheNextDraw(bool collapsedSkin)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Tool.Configuration.AnimationEditor_ShowGizmo = false;
            var moveable = CreateMoveable();
            var wad = new Wad2();

            if (collapsedSkin)
            {
                wad.GameVersion = TRVersion.Game.TombEngine;
                scope.Tool.Configuration.AnimationEditor_ShowSkin = true;
                moveable.Bones[0].Mesh.Hidden = true;
                moveable.Skin = new WadMesh
                {
                    VertexPositions = [Vector3.Zero],
                    Polys = [new WadPolygon { Shape = WadPolygonShape.Triangle }]
                };
            }

            wad.Moveables.Add(moveable.Id, moveable);
            scope.Destination = wad;
            var editor = new AnimationEditor(scope.Tool, wad, moveable.Id);
            editor.CurrentAnim = editor.Animations[0];
            using var panel = new PanelRenderingAnimationEditor();
            panel.InitializeRendering(editor, null);
            panel.Camera = new ArcBallCamera(Vector3.Zero, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
            var window = new Window
            {
                Content = panel,
                Width = 400,
                Height = 400,
                Left = -10000,
                ShowActivated = false,
                ShowInTaskbar = false
            };

            try
            {
                window.Show();
                panel.Update();
                Assert.IsNull(panel.RenderingError);
                var size = panel.ClientSize;
                nint center = ((size.Height / 2) << 16) | (size.Width / 2);

                void Click()
                {
                    SendMessage(panel.Handle, 0x0201, 1, center);
                    SendMessage(panel.Handle, 0x0202, 0, center);
                }

                panel.Model.AnimationTransforms[0] = Matrix4x4.CreateTranslation(4096, 0, 0);
                panel.Invalidate();
                Click();
                Assert.AreSame(panel.Model.Meshes[0], panel.SelectedMesh);

                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Click();
                Assert.IsNull(panel.SelectedMesh);

                panel.Camera = new ArcBallCamera(new Vector3(4096, 0, 0), 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
                Click();
                Assert.IsNull(panel.SelectedMesh);

                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Click();
                Assert.AreSame(panel.Model.Meshes[0], panel.SelectedMesh);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static WadMoveable CreateMoveable()
    {
        var mesh = new WadMesh
        {
            VertexPositions = [new(-500, -500, 0), new(0, 500, 0), new(500, -500, 0)],
            Polys =
            [
                new WadPolygon
                {
                    Shape = WadPolygonShape.Triangle,
                    Index1 = 1,
                    Index2 = 2,
                    Texture = new TextureArea { DoubleSided = true, Texture = new WadTexture(ImageC.Red) }
                }
            ]
        };
        var moveable = new WadMoveable(new WadMoveableId(35));
        moveable.Bones.Add(new WadBone { Name = "Root", Mesh = mesh });
        var animation = new WadAnimation();
        var frame = new WadKeyFrame { BoundingBox = mesh.CalculateBoundingBox() };
        frame.Angles.Add(new WadKeyFrameRotation());
        animation.KeyFrames.Add(frame);
        moveable.Animations.Add(animation);
        return moveable;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);
}
