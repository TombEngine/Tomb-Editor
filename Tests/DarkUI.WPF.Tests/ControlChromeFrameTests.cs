using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The frame options of <see cref="ControlChrome"/> that the check box and the radio button use: the ellipse shape, the fill below the
/// border, and a border that is dimmed on its own.
/// </summary>
[TestClass]
public class ControlChromeFrameTests
{
    private static readonly SolidColorBrush s_fill = new(Color.FromRgb(0x20, 0x80, 0x20));
    private static readonly SolidColorBrush s_frame = new(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private static readonly SolidColorBrush s_overlay = new(Color.FromArgb(0x80, 0xFF, 0x00, 0x00));

    [TestMethod]
    public void AnEllipse_LeavesTheCornersOfTheBoundsEmpty_AndFillsTheCentre()
    {
        DarkUiTestHost.Run(() =>
        {
            var bitmap = SquareRender.Draw(new ControlChrome { Shape = ChromeShape.Ellipse, Background = s_fill, BorderBrush = s_frame, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(100) });

            Assert.AreEqual(0, SquareRender.PixelAt(bitmap, 0, 0).A, "corner");
            Assert.AreEqual(0, SquareRender.PixelAt(bitmap, SquareRender.Side - 1, SquareRender.Side - 1).A, "opposite corner");
            Assert.AreEqual(s_fill.Color, SquareRender.PixelAt(bitmap, SquareRender.Side / 2, SquareRender.Side / 2), "centre");
            Assert.IsTrue(SquareRender.PixelAt(bitmap, SquareRender.Side / 2, 0).A > 0xC0, "the border lies on the top of the ellipse");
        });
    }

    [TestMethod]
    public void TheOverlayAndTheOutline_FollowTheEllipse()
    {
        DarkUiTestHost.Run(() =>
        {
            var bitmap = SquareRender.Draw(new ControlChrome
            {
                Shape = ChromeShape.Ellipse,
                BorderThickness = new Thickness(1),
                OverlayBrush = s_overlay,
                OutlineBrush = Brushes.Yellow,
                OutlineThickness = new Thickness(1)
            });

            Assert.AreEqual(0, SquareRender.PixelAt(bitmap, 1, 1).A, "the overlay does not reach the corner");
            Assert.AreEqual(0, SquareRender.PixelAt(bitmap, SquareRender.Side - 2, 1).A, "the overlay does not reach the corner");
            Assert.AreNotEqual(0, SquareRender.PixelAt(bitmap, SquareRender.Side / 2, SquareRender.Side / 2).A, "the overlay fills the centre");
            Assert.IsTrue(SquareRender.PixelAt(bitmap, SquareRender.Side / 2, 0).A > 0xC0, "the outline lies on the top of the ellipse");
            Assert.AreEqual(0, SquareRender.PixelAt(bitmap, 0, 0).A, "the outline does not reach the corner");
        });
    }

    [TestMethod]
    public void TheBackground_LiesUnderTheBorder_OnlyWhenAsked()
    {
        DarkUiTestHost.Run(() =>
        {
            var translucentFrame = new SolidColorBrush(Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF));
            Color Edge(bool under) => SquareRender.PixelAt(
                SquareRender.Draw(new ControlChrome { Background = s_fill, BorderBrush = translucentFrame, BorderThickness = new Thickness(1), BackgroundUnderBorder = under }), 0, 5);

            Assert.AreEqual(0x80, Edge(false).A, "inside the border only: the border lies over nothing");
            Assert.AreEqual(0xFF, Edge(true).A, "under the border as well: the border lies over the fill");
            Assert.IsTrue(Edge(true).G > s_fill.Color.G, "the border is blended over the fill");
        });
    }

    [TestMethod]
    public void ABorderOpacity_DimsTheBorderAndLeavesTheBackgroundWhole()
    {
        DarkUiTestHost.Run(() =>
        {
            var dimmed = SquareRender.Draw(new ControlChrome { Background = s_fill, BorderBrush = s_frame, BorderThickness = new Thickness(1), BackgroundUnderBorder = true, BorderOpacity = 0.5 });
            var whole = SquareRender.Draw(new ControlChrome { Background = s_fill, BorderBrush = s_frame, BorderThickness = new Thickness(1), BackgroundUnderBorder = true });

            Assert.AreEqual(SquareRender.PixelAt(whole, 12, 12), SquareRender.PixelAt(dimmed, 12, 12), "the background is the same");
            Assert.AreEqual(s_frame.Color, SquareRender.PixelAt(whole, 0, 5), "the whole border");
            Assert.IsTrue(SquareRender.PixelAt(dimmed, 0, 5).R is > 0x20 and < 0xFF, "the dimmed border is a mix of the border and the fill");
        });
    }

    [TestMethod]
    public void TheDefaults_DrawLikeBorder()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome { Background = s_fill, BorderBrush = s_frame, BorderThickness = new Thickness(2) };
            var border = new Border { Background = s_fill, BorderBrush = s_frame, BorderThickness = new Thickness(2) };

            CollectionAssert.AreEqual(ImageFiles.ReadPixels(SquareRender.Draw(border)), ImageFiles.ReadPixels(SquareRender.Draw(chrome)));
        });
    }
}
