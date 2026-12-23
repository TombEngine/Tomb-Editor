using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Controls;

[TestClass]
[DoNotParallelize]
public sealed class PanelRenderingStaticEditorTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(true, false, false)]
    [DataRow(false, false, false)]
    [DataRow(true, true, false)]
    [DataRow(false, true, false)]
    [DataRow(true, false, true)]
    public void TranslationEndsWhenTheTargetChangesOrTheGizmoIsHidden(bool moveLight, bool replaceStatic, bool hideLights)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            var first = new WadLight();
            var second = new WadLight();
            using var panel = new PanelRenderingStaticEditor();
            panel.InitializeRendering(scope.Configuration, TRVersion.Game.TombEngine);
            panel.Static = new WadStatic(new WadStaticId(1)) { Mesh = new WadMesh(), Lights = [first, second] };
            panel.DrawGizmo = !moveLight;
            panel.DrawLights = moveLight;
            panel.SelectedLight = moveLight ? first : null;
            panel.Camera = new ArcBallCamera(Vector3.Zero, 0, 0, -1.57f, 1.57f, 512, 10, 100000, 1);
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
                float offset = scope.Configuration.GizmoStatic_Size * panel.GizmoScale * 1.13f;
                var projected = Vector4.Transform(new Vector4(offset, 0, 0, 1), panel.Camera.GetViewProjectionMatrix(size.Width, size.Height));
                int x = (int)Math.Round((1.0f + projected.X / projected.W) * size.Width * 0.5f);
                int y = size.Height / 2;
                panel.Update();
                Assert.IsNull(panel.RenderingError);
                if (moveLight)
                    first.Position = new Vector3(2048, 0, 0);
                else
                    panel.StaticPosition = new Vector3(2048, 0, 0);

                panel.Camera.MoveCameraLinear(new Vector3(4096, 0, 0));
                panel.Invalidate();
                SendMessage(panel.Handle, 0x0200, 0, (y << 16) | x);
                SendMessage(panel.Handle, 0x0201, 1, (y << 16) | x);
                // Leaving the viewport clears hover without releasing the captured handle.
                SendMessage(panel.Handle, 0x02A3, 0, 0);
                first.Position = Vector3.Zero;
                panel.StaticPosition = Vector3.Zero;
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 20));
                var translation = moveLight ? first.Position : panel.StaticPosition;
                Assert.AreNotEqual(Vector3.Zero, translation);

                if (hideLights)
                {
                    panel.DrawLights = false;
                    panel.DrawLights = true;
                }
                else if (replaceStatic)
                {
                    panel.Static = new WadStatic(new WadStaticId(2)) { Mesh = new WadMesh() };
                    Assert.IsNull(panel.SelectedLight);
                }
                else if (moveLight)
                {
                    panel.SelectedLight = second;
                }
                else
                {
                    panel.DrawGizmo = false;
                    panel.DrawGizmo = true;
                }

                Assert.IsFalse(panel.Capture);
                SendMessage(panel.Handle, 0x0200, 1, (y << 16) | (x + 40));
                SendMessage(panel.Handle, 0x0202, 0, (y << 16) | (x + 40));
                Assert.AreEqual(translation, moveLight ? first.Position : panel.StaticPosition);
                Assert.AreEqual(Vector3.Zero, second.Position);

                if (hideLights)
                {
                    panel.DrawLights = false;
                    panel.SelectedLight = null;
                    int center = (y << 16) | (size.Width / 2);
                    SendMessage(panel.Handle, 0x0201, 1, center);
                    SendMessage(panel.Handle, 0x0202, 0, center);
                    Assert.IsNull(panel.SelectedLight);
                }
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void LightPlacementWaitsForAGridHitAndUpdatesVertexColors()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            using var panel = new PanelRenderingStaticEditor();
            panel.InitializeRendering(scope.Configuration, TRVersion.Game.TombEngine);
            var mesh = new WadMesh
            {
                LightingType = WadMeshLightingType.VertexColors,
                VertexPositions = [new Vector3(128, -256, 0)],
                VertexNormals = [Vector3.UnitY]
            };
            panel.Static = new WadStatic(new WadStaticId(1)) { Mesh = mesh, AmbientLight = 0 };
            panel.DrawLights = true;
            panel.Action = PanelRenderingStaticEditor.StaticEditorAction.PlaceLight;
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
                int point = ((size.Height / 2) << 16) | (size.Width / 2);

                void Click()
                {
                    SendMessage(panel.Handle, 0x0201, 1, point);
                    SendMessage(panel.Handle, 0x0202, 0, point);
                }

                panel.Camera = new ArcBallCamera(new Vector3(128, 512, 0), -0.5f, 0, -1.57f, 1.57f, 512, 10, 100000, 1);
                panel.Update();
                Click();
                Assert.AreEqual(0, panel.Static.Lights.Count);
                Assert.AreEqual(PanelRenderingStaticEditor.StaticEditorAction.PlaceLight, panel.Action);

                panel.Camera = new ArcBallCamera(new Vector3(128, 0, 0), 0.5f, 0, -1.57f, 1.57f, 512, 10, 100000, 1);
                Click();
                Assert.AreEqual(0, panel.Static.Lights.Count);
                Assert.AreEqual(PanelRenderingStaticEditor.StaticEditorAction.PlaceLight, panel.Action);

                panel.Update();
                Assert.IsNull(panel.RenderingError);
                Click();
                Assert.AreEqual(PanelRenderingStaticEditor.StaticEditorAction.Normal, panel.Action);
                Assert.AreEqual(1, panel.Static.Lights.Count);
                Assert.AreEqual(128.0f, panel.Static.Lights[0].Position.X, 2.0f);
                Assert.AreEqual(0.375f, mesh.VertexColors.Single().X, 0.005f);

                Click();
                Assert.IsNull(panel.SelectedLight);

                panel.Update();
                var light = panel.Static.Lights.Single();
                light.Position += Vector3.UnitX * 2048.0f;
                panel.Invalidate();
                Click();
                Assert.AreSame(light, panel.SelectedLight);

                panel.Update();
                Click();
                Assert.IsNull(panel.SelectedLight);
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
