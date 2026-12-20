using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using TestSupport;
using TombLib.Graphics;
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
    [DataRow(true)]
    [DataRow(false)]
    public void ChangingTheBoneOrHidingTheGizmoEndsTheActiveTranslation(bool changeBone)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var mesh = new WadMesh();
            var first = new WadMeshBoneNode(mesh, new WadBone { Name = "Root", Mesh = mesh });
            var second = new WadMeshBoneNode(mesh, new WadBone { Name = "Child", Mesh = mesh });
            using var panel = new PanelRenderingSkeleton();
            panel.InitializeRendering(scope.Tool);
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
                var size = panel.ClientSize;
                float offset = scope.Tool.Configuration.GizmoSkeleton_Size * 1.13f;
                var projected = Vector4.Transform(new Vector4(offset, 0, 0, 1), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
                int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
                int y = size.Height / 2;
                SendMessage(panel.Handle, 0x0200, 0, (y << 16) | x);
                SendMessage(panel.Handle, 0x0201, 1, (y << 16) | x);
                Assert.AreSame(first, panel.SelectedNode);
                Assert.IsTrue(panel.Capture);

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

                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 40));
                SendMessage(panel.Handle, 0x0202, 0, (y << 16) | (x + 40));
                Assert.AreEqual(translation, first.Bone.Translation);
                Assert.AreEqual(Vector3.Zero, second.Bone.Translation);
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
