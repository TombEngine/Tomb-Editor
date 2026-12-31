using System.Windows;
using TestSupport;
using TombEditor.Controls;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Features.DockableViews.SectorOptionsPanel;
using TombEditor.Features.FlybyTimeline.UI;
using TombEditor.Features.Map2D;
using TombEditor.Tests.Surfaces;
using TombLib.WPF.CustomControls;

namespace TombEditor.Tests;

/// <summary>
/// A surface that draws itself takes the focus for its keys only, so it has no focus frame, which would lie on its outer pixels.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FocusFrameTests
{
    [TestMethod]
    public void NoDrawnSurfaceHasAFocusFrame() => StaUiThread.Run(() =>
    {
        using var rig = SurfaceRig.Create();
        FrameworkElement[] surfaces = [new Panel2DMap(), new Panel2DGrid(), new PaletteGrid(), new WpfTextureMapView(), new FlybyTimelineControl(), new AnimationTrackBar()];

        foreach (FrameworkElement surface in surfaces)
        {
            Assert.IsTrue(surface.Focusable, surface.GetType().Name);
            Assert.IsNull(surface.FocusVisualStyle, surface.GetType().Name);
            (surface as IDisposable)?.Dispose();
        }
    });
}
