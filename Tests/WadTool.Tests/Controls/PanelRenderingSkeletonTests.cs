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
public sealed class PanelRenderingSkeletonTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(true, false)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(false, true)]
    public void DragStartsAtTheVisibleBoneAndEndsWhenSelectionOrVisibilityChanges(bool changeBone, bool hasMesh)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var mesh = new WadMesh();

            if (hasMesh)
            {
                // Imported mesh positions can change after the stored bounds were computed.
                mesh.VertexPositions = [new(-50, -50, 0), new(50, -50, 0), new(0, 50, 0)];
                mesh.BoundingBox = new(new Vector3(300, -50, 0), new Vector3(400, 50, 0));
                mesh.Polys.Add(new WadPolygon
                {
                    Shape = WadPolygonShape.Triangle,
                    Index1 = 1,
                    Index2 = 2,
                    Texture = new TextureArea { DoubleSided = true, Texture = new WadTexture(ImageC.Red) }
                });
            }

            var first = new WadMeshBoneNode(mesh, new WadBone { Name = "Root", Mesh = mesh });
            var second = new WadMeshBoneNode(mesh, new WadBone { Name = "Child", Mesh = mesh });
            using var panel = new PanelRenderingSkeleton();
            panel.InitializeRendering(scope.Configuration, TRVersion.Game.TombEngine);
            first.GlobalTransform = Matrix4x4.CreateTranslation(-128, 0, 0);
            panel.Skeleton = [first, second];
            panel.SelectedNode = first;
            panel.Camera = new ArcBallCamera(Vector3.Zero, 0, 0, -1.57f, 1.57f, 2048, 10, 100000, 1);
            var window = new Window
            {
                Content = panel,
                Width = 400,
                Height = 400,
                Left = -10000,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                // Force the first surface draw through the synchronous resize path.
                ((FrameworkElement)panel).Width = 360;
                window.UpdateLayout();
                Assert.IsNull(panel.RenderingError);
                var size = panel.ClientSize;
                float offset = first.GlobalTransform.Translation.X + scope.Configuration.GizmoSkeleton_Size * 1.13f;
                var projected = Vector4.Transform(new Vector4(offset, 0, 0, 1), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
                int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
                int y = size.Height / 2;
                panel.Update();
                Assert.IsNull(panel.RenderingError);
                if (hasMesh)
                {
                    panel.SelectedNode = null;
                    second.GlobalTransform = Matrix4x4.CreateTranslation(4096, 0, 0);
                    panel.Invalidate();
                    int center = (y << 16) | (size.Width / 2);
                    SendMessage(panel.Handle, 0x0201, 1, center);
                    SendMessage(panel.Handle, 0x0202, 0, center);
                    Assert.AreSame(second, panel.SelectedNode);
                    panel.Update();
                    SendMessage(panel.Handle, 0x0201, 1, center);
                    SendMessage(panel.Handle, 0x0202, 0, center);
                    Assert.IsNull(panel.SelectedNode);
                    panel.SelectedNode = first;
                    panel.Update();
                }

                var displayed = first.GlobalTransform;
                first.GlobalTransform = Matrix4x4.CreateTranslation(4096, 0, 0);
                panel.Camera.MoveCameraLinear(new Vector3(4096, 0, 0));
                panel.Invalidate();
                SendMessage(panel.Handle, 0x0200, 0, (y << 16) | x);
                SendMessage(panel.Handle, 0x0201, 1, (y << 16) | x);
                Assert.AreSame(first, panel.SelectedNode);
                Assert.IsTrue(panel.Capture);

                first.GlobalTransform = displayed;

                // Reenter the viewport while the native window owns the drag.
                SendMessage(panel.Handle, 0x02A3, 0, 0);
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 20));
                Assert.IsTrue(panel.Capture);
                var translation = first.Bone.Translation;
                Assert.AreNotEqual(Vector3.Zero, translation);

                if (changeBone)
                {
                    panel.SelectedNode = second;
                }
                else
                {
                    panel.DrawGizmo = false;
                    panel.DrawGizmo = true;
                }

                Assert.IsFalse(panel.Capture);
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 40));
                SendMessage(panel.Handle, 0x0202, 0, (y << 16) | (x + 40));
                Assert.AreEqual(translation, first.Bone.Translation);
                Assert.AreEqual(Vector3.Zero, second.Bone.Translation);

                // Hiding an idle gizmo must leave a camera orbit captured.
                SendMessage(panel.Handle, 0x0204, 2, (y << 16) | x);
                Assert.IsTrue(panel.Capture);
                panel.DrawGizmo = false;
                Assert.IsTrue(panel.Capture);
                SendMessage(panel.Handle, 0x0205, 0, (y << 16) | x);
                Assert.IsFalse(panel.Capture);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);
}
