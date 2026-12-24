using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Notifications;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Controls;

[TestClass]
[DoNotParallelize]
public sealed class PanelRenderingMeshTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void SphereHandlesFollowGeometryChangesIndependentlyOfTheEditableRadius()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = new Wad2();
            var context = new MeshEditorContext(scope.OpenEditor(), new NotificationService());
            using var panel = new PanelRenderingMesh();
            context.Attach(panel, new PanelTextureMap());
            panel.InitializeRendering(context.PushMeshChanged, scope.Configuration, TRVersion.Game.TombEngine);
            panel.Mesh = new WadMesh { VertexPositions = [new(-512.0f), new(512.0f)] };
            panel.EditingMode = MeshEditingMode.Sphere;
            var gizmo = new SphereGizmo(scope.Configuration, panel);
            float size = gizmo.GetPublicState().Size;

            gizmo.Resize(4096.0f);
            Assert.AreEqual(size, gizmo.GetPublicState().Size);

            panel.Mesh.VertexPositions[1] = new Vector3(1536.0f);
            panel.InvalidateMesh();
            Assert.AreEqual(size * 2.0f, gizmo.GetPublicState().Size, 0.001f);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SphereDragUndoRestoresTheStateBeforeTheFirstMovement()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = new Wad2();
            var context = new MeshEditorContext(scope.OpenEditor(), new NotificationService());
            using var panel = new PanelRenderingMesh();
            context.Attach(panel, new PanelTextureMap());
            panel.InitializeRendering(context.PushMeshChanged, scope.Configuration, TRVersion.Game.TombEngine);
            var original = new BoundingSphere(Vector3.Zero, 32.0f);
            panel.Mesh = new WadMesh { VertexPositions = [Vector3.Zero, Vector3.One], BoundingSphere = original };
            panel.EditingMode = MeshEditingMode.Sphere;
            var gizmo = new SphereGizmo(scope.Configuration, panel);

            gizmo.Move(Vector3.UnitX);
            gizmo.Move(Vector3.UnitX * 5.0f);
            context.Undo.Undo();
            Assert.AreEqual(original, panel.Mesh.BoundingSphere);

            gizmo.Move(original.Center);
            context.Undo.Redo();
            Assert.AreEqual(new BoundingSphere(Vector3.UnitX * 5.0f, 32.0f), panel.Mesh.BoundingSphere);

            gizmo.Resize(40.0f);
            gizmo.Resize(50.0f);
            context.Undo.Undo();
            Assert.AreEqual(new BoundingSphere(Vector3.UnitX * 5.0f, 32.0f), panel.Mesh.BoundingSphere);
        });
    }

    private sealed class SphereGizmo(Configuration configuration, PanelRenderingMesh panel) : GizmoMeshEditor(configuration, panel)
    {
        public void Move(Vector3 position) => GizmoMove(position);
        public void Resize(float radius) => GizmoScaleX(radius);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SphereDragStartsAtTheDisplayedHandleAndUndoesToTheLatestValues()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = new Wad2();
            var context = new MeshEditorContext(scope.OpenEditor(), new NotificationService());
            using var panel = new PanelRenderingMesh();
            context.Attach(panel, new PanelTextureMap());
            panel.InitializeRendering(context.PushMeshChanged, scope.Configuration, TRVersion.Game.TombEngine);
            panel.Mesh = new WadMesh
            {
                VertexPositions = [Vector3.Zero, Vector3.One],
                BoundingSphere = new BoundingSphere(Vector3.Zero, 32.0f)
            };
            panel.EditingMode = MeshEditingMode.Sphere;
            panel.DrawExtraInfo = true;
            panel.Camera = new ArcBallCamera(Vector3.Zero, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
            var window = CreateWindow(panel);

            try
            {
                window.Show();
                panel.Update();
                Assert.IsNull(panel.RenderingError);
                var size = panel.ClientSize;
                float tip = new SphereGizmo(scope.Configuration, panel).GetPublicState().Size * 1.13f;
                var projected = Vector4.Transform(new Vector4(tip, 0, 0, 1), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
                int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
                int row = (size.Height / 2) << 16;

                void Drag()
                {
                    SendMessage(panel.Handle, 0x0201, 1, row | x);
                    SendMessage(panel.Handle, 0x0200, 1, row | (x + 25));
                    SendMessage(panel.Handle, 0x0202, 0, row | (x + 25));
                }

                var edited = new BoundingSphere(new Vector3(4096, 0, 0), 64.0f);
                panel.Mesh.BoundingSphere = edited;
                panel.Invalidate();
                Drag();
                Assert.AreNotEqual(edited.Center, panel.Mesh.BoundingSphere.Center);
                Assert.AreEqual(edited.Radius, panel.Mesh.BoundingSphere.Radius);

                context.Undo.Undo();
                Assert.AreEqual(edited, panel.Mesh.BoundingSphere);

                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Drag();
                Assert.AreEqual(edited, panel.Mesh.BoundingSphere);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void FacePickingUsesTheVisibleCameraUntilTheNextDraw()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = new Wad2();
            var context = new MeshEditorContext(scope.OpenEditor(), new NotificationService());
            using var panel = new PanelRenderingMesh();
            context.Attach(panel, new PanelTextureMap());
            panel.InitializeRendering(context.PushMeshChanged, scope.Configuration, TRVersion.Game.TombEngine);
            panel.Mesh = new WadMesh
            {
                VertexPositions = [new(-200, -200, 0), new(0, 200, 0), new(200, -200, 0)],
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
            panel.EditingMode = MeshEditingMode.FaceAttributes;
            panel.Camera = new ArcBallCamera(Vector3.Zero, 0, 0, -1.57f, 1.57f, 1024, 10, 100000, 1);
            var window = CreateWindow(panel);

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

                panel.Camera.MoveCameraLinear(new Vector3(4096, 0, 0));
                panel.Invalidate();
                Click();
                Assert.AreEqual(0, panel.CurrentElement);

                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Click();
                Assert.AreEqual(-1, panel.CurrentElement);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void MeshHoverPreservesTextFocusUntilExplicitClick()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = new Wad2();
            var context = new MeshEditorContext(scope.OpenEditor(), new NotificationService());
            using var panel = new PanelRenderingMesh();
            context.Attach(panel, new PanelTextureMap());
            panel.InitializeRendering(context.PushMeshChanged, scope.Configuration, TRVersion.Game.TombEngine);
            var input = new TextBox { VerticalAlignment = VerticalAlignment.Bottom };
            var grid = new Grid { Children = { panel, input } };
            var window = CreateWindow(grid);
            window.ShowActivated = true;

            try
            {
                window.Show();
                window.Activate();
                input.Focus();
                Assert.IsTrue(input.IsKeyboardFocused);

                const int position = (10 << 16) | 10;
                SendMessage(panel.Handle, 0x0200, 0, position);
                Assert.IsTrue(input.IsKeyboardFocused);

                SendMessage(panel.Handle, 0x0204, 2, position);
                SendMessage(panel.Handle, 0x0205, 0, position);
                Assert.IsTrue(panel.Focused);
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static Window CreateWindow(UIElement panel) => new()
    {
        Content = panel,
        Width = 400,
        Height = 400,
        Left = -10000,
        ShowActivated = false,
        ShowInTaskbar = false
    };

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint buttons, nint position);
}
