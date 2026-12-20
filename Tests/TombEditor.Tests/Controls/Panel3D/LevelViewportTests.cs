using System.Numerics;
using System.Windows;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Tests.Surfaces;
using LevelPanel = TombEditor.Controls.Panel3D.Panel3D;

namespace TombEditor.Tests.Controls.Panel3D;

[TestClass]
public sealed class LevelViewportTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void PickingFollowsTheRenderedCameraWhenTheViewportWidens()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var panel = new LevelPanel();
            panel.InitializeRendering();
            var window = new Window
            {
                Content = panel,
                Width = 320,
                Height = 320,
                Left = -10000,
                ShowActivated = false,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None
            };

            try
            {
                window.Show();
                var narrow = SampleCamera(panel);
                bool original = rig.Editor.Configuration.Rendering3D_Antialias;
                rig.Editor.Configuration.Rendering3D_Antialias = !original;
                Assert.AreEqual(narrow, SampleCamera(panel), 0.0001f);
                rig.Editor.Configuration.Rendering3D_Antialias = original;
                window.Width = 640;
                var wide = SampleCamera(panel);
                Assert.IsTrue(wide < narrow, "A wider viewport must widen the picking cone.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static float SampleCamera(LevelPanel panel)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => frame.Continue = false;
        timer.Start();
        panel.Invalidate();
        Dispatcher.PushFrame(frame);
        timer.Stop();

        Assert.IsNull(panel.RenderingError, panel.RenderingError?.ToString());
        var size = panel.ClientSize;
        var forward = Vector3.Normalize(panel.Camera.GetTarget() - panel.Camera.GetPosition());
        var center = panel.GetRay(size.Width * 0.5f, size.Height * 0.5f);
        Assert.IsTrue(Vector3.Dot(forward, center.Direction) > 0.999f);

        var edge = panel.GetRay(size.Width, size.Height * 0.5f);
        return Vector3.Dot(forward, edge.Direction);
    }
}
