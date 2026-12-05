using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill, the outline and the transition of <see cref="ControlChrome"/> (rework plan, "R6 template pattern"): the fill follows the
/// same rounded shape as the background, the outline is drawn above the content and takes no space, and the fade is driven by the control.
/// </summary>
[TestClass]
public class ControlChromeLayerTests
{
    private static readonly Brush s_gray = new SolidColorBrush(Color.FromRgb(0x98, 0x98, 0x98));
    private static readonly Brush s_blue = new SolidColorBrush(Color.FromRgb(0x20, 0x40, 0xC0));
    private static readonly Brush s_red = new SolidColorBrush(Color.FromRgb(0xC0, 0x20, 0x20));
    private static readonly Brush s_green = new SolidColorBrush(Color.FromRgb(0x20, 0xA0, 0x40));
    private static readonly Brush s_halfWhite = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));

    [TestMethod]
    public void WithAnOutlineAndAnOverlay_MeasureEqualsBorder()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (Thickness border in new Thickness[] { new(0), new(1), new(2, 1, 0, 3) })
            {
                foreach (bool withContent in new[] { false, true })
                {
                    var plain = new Border { BorderThickness = border, Padding = new Thickness(0) };
                    var chrome = new ControlChrome
                    {
                        BorderThickness = border,
                        OverlayBrush = s_halfWhite,
                        OutlineBrush = s_red,
                        OutlineThickness = new Thickness(3)
                    };

                    if (withContent)
                    {
                        plain.Child = new Border { Width = 30, Height = 20 };
                        chrome.Child = new Border { Width = 30, Height = 20 };
                    }

                    plain.Measure(new Size(200, 200));
                    chrome.Measure(new Size(200, 200));

                    Assert.AreEqual(plain.DesiredSize, chrome.DesiredSize, $"border {border}, content {withContent}");
                }
            }
        });
    }

    [TestMethod]
    public void TheOverlay_DrawsWhatTheOldStateLayerDrew_WhileTheCornersAreSquare()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (Thickness border in new Thickness[] { new(0), new(1), new(2, 1, 0, 3) })
            {
                var old = new Grid();

                old.Children.Add(new Border { Background = s_gray, BorderBrush = s_blue, BorderThickness = border });
                old.Children.Add(new Border { Background = s_halfWhite, Margin = border });

                var chrome = new ControlChrome { Background = s_gray, BorderBrush = s_blue, BorderThickness = border, OverlayBrush = s_halfWhite };

                CollectionAssert.AreEqual(ImageFiles.ReadPixels(SquareRender.Draw(old)), ImageFiles.ReadPixels(SquareRender.Draw(chrome)), $"border {border}");
            }
        });
    }

    [TestMethod]
    public void TheOverlay_FollowsTheRoundedBackground_WithoutCornerCrescents()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach ((double thickness, double radius) in new[] { (1.0, 4.0), (1.0, 6.0), (2.0, 4.0) })
            {
                // An opaque overlay must leave nothing of the background visible inside the border, whatever the corner radius and thickness.
                var chrome = new ControlChrome
                {
                    Background = s_green,
                    BorderBrush = s_blue,
                    BorderThickness = new Thickness(thickness),
                    CornerRadius = new CornerRadius(radius),
                    OverlayBrush = s_red
                };

                var reference = new Border
                {
                    Background = s_red,
                    BorderBrush = s_blue,
                    BorderThickness = new Thickness(thickness),
                    CornerRadius = new CornerRadius(radius)
                };

                byte[] actual = ImageFiles.ReadPixels(SquareRender.Draw(chrome));
                byte[] expected = ImageFiles.ReadPixels(SquareRender.Draw(reference));
                int different = 0;

                for (int i = 0; i < actual.Length; i += 4)
                {
                    // The anti-aliased seam of two stacked shapes may leave a trace of the background; a crescent would leave a solid one.
                    if (Math.Abs(actual[i + 1] - expected[i + 1]) > 80)
                        different++;
                }

                Assert.AreEqual(0, different, $"thickness {thickness}, radius {radius}: pixels where the background shows through the overlay");
            }
        });
    }

    [TestMethod]
    public void TheOutline_IsDrawnAboveTheContent_AndTakesNoSpace()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome
            {
                Background = s_gray,
                OutlineBrush = s_red,
                OutlineThickness = new Thickness(1),
                Child = new Border { Background = s_green }
            };

            AssertPixel(SquareRender.Draw(chrome), 0, 0, ((SolidColorBrush)s_red).Color, "the corner is the outline");
            AssertPixel(SquareRender.Draw(chrome), 11, 0, ((SolidColorBrush)s_red).Color, "the top edge is the outline, above the content");
            AssertPixel(SquareRender.Draw(chrome), 11, 1, ((SolidColorBrush)s_green).Color, "inside the outline is the content, which reaches the edge");
            AssertPixel(SquareRender.Draw(chrome), 23, 11, ((SolidColorBrush)s_red).Color, "the right edge is the outline");

            chrome.OutlineBrush = Brushes.Transparent;

            AssertPixel(SquareRender.Draw(chrome), 11, 0, ((SolidColorBrush)s_green).Color, "without an outline the content shows");
        });
    }

    [TestMethod]
    public void TheOutline_ComesAfterTheContent_AlsoWhenTheContentIsSetLater()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome { OutlineBrush = s_red };

            chrome.Child = new Border { Background = s_green };

            Assert.AreEqual(2, VisualTreeHelper.GetChildrenCount(chrome));
            Assert.AreEqual(typeof(Border), VisualTreeHelper.GetChild(chrome, 0).GetType());
            Assert.AreNotEqual(typeof(Border), VisualTreeHelper.GetChild(chrome, 1).GetType());
            AssertPixel(SquareRender.Draw(chrome), 11, 0, ((SolidColorBrush)s_red).Color, "the outline is above the content");
        });
    }

    [TestMethod]
    public void WithoutAVisibleOutline_NoVisualChildIsAdded()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome { Child = new Border(), OutlineBrush = Brushes.Transparent };

            Assert.AreEqual(1, VisualTreeHelper.GetChildrenCount(chrome));

            chrome.OutlineBrush = null;

            Assert.AreEqual(1, VisualTreeHelper.GetChildrenCount(chrome));
        });
    }

    [TestMethod]
    public void TheSolidOutline_DrawsTheSamePixelsAsABorder_AtSquareCorners()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (Thickness thickness in new Thickness[] { new(1), new(2), new(1, 2, 3, 0) })
            {
                var chrome = new ControlChrome { Background = s_gray, OutlineBrush = s_red, OutlineThickness = thickness };
                var grid = new Grid();

                grid.Children.Add(new Border { Background = s_gray });
                grid.Children.Add(new Border { BorderBrush = s_red, BorderThickness = thickness });

                CollectionAssert.AreEqual(ImageFiles.ReadPixels(SquareRender.Draw(grid)), ImageFiles.ReadPixels(SquareRender.Draw(chrome)), $"outline {thickness}");
            }
        });
    }

    [TestMethod]
    public void TheOutline_FollowsTheCornerRadius()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome { Background = s_gray, CornerRadius = new CornerRadius(6), OutlineBrush = s_red };
            var bitmap = SquareRender.Draw(chrome);

            Assert.AreNotEqual(((SolidColorBrush)s_red).Color, SquareRender.PixelAt(bitmap, 0, 0), "the square corner is not outlined");
            AssertPixel(bitmap, 11, 0, ((SolidColorBrush)s_red).Color, "the straight edge is outlined");
        });
    }

    [TestMethod]
    public void TheOutlineStyles_DrawDifferentLines_AndTheDottedLineHasGaps()
    {
        DarkUiTestHost.Run(() =>
        {
            byte[] Draw(OutlineStyle style)
                => ImageFiles.ReadPixels(SquareRender.Draw(new ControlChrome { Background = s_gray, OutlineBrush = s_red, OutlineStyle = style }));

            byte[] solid = Draw(OutlineStyle.Solid);
            byte[] dashed = Draw(OutlineStyle.Dashed);
            byte[] dotted = Draw(OutlineStyle.Dotted);

            CollectionAssert.AreNotEqual(solid, dashed);
            CollectionAssert.AreNotEqual(solid, dotted);
            CollectionAssert.AreNotEqual(dashed, dotted);

            int dottedOnTop = 0;
            int solidOnTop = 0;

            for (int x = 0; x < SquareRender.Side; x++)
            {
                if (dotted[x * 4 + 2] > 0xB0 && dotted[x * 4 + 1] < 0x40)
                    dottedOnTop++;

                if (solid[x * 4 + 2] > 0xB0 && solid[x * 4 + 1] < 0x40)
                    solidOnTop++;
            }

            Assert.AreEqual(SquareRender.Side, solidOnTop, "the solid line covers the whole top edge");
            Assert.IsTrue(dottedOnTop > 0 && dottedOnTop < SquareRender.Side, $"the dotted line has dots and gaps ({dottedOnTop} of {SquareRender.Side} pixels)");
        });
    }

    [TestMethod]
    public void TheOutlineOpacity_DimsTheOutline()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome { Background = s_gray, OutlineBrush = s_red, OutlineOpacity = 0.5 };
            Color pixel = SquareRender.PixelAt(SquareRender.Draw(chrome), 11, 0);

            Assert.IsTrue(pixel.R is > 0x98 and < 0xC0, $"the outline is blended with the background: {pixel}");
        });
    }

    [TestMethod]
    public void TheWholeArea_IsHitTestable_AndTheOutlineLayerIsNot()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = new ControlChrome { OutlineBrush = s_red, Width = 40, Height = 20, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            var host = new Border { Child = chrome };

            host.Measure(new Size(100, 100));
            host.Arrange(new Rect(0, 0, 100, 100));
            host.UpdateLayout();

            foreach (Point point in new Point[] { new(20, 10), new(0.5, 0.5), new(39.5, 19.5) })
            {
                Assert.AreSame(chrome, HitInput(host, point), $"at {point}");
            }

            Assert.AreNotSame(chrome, HitInput(host, new Point(60, 10)), "outside");
        });
    }

    [TestMethod]
    public void WithZeroDuration_ABrushChangeIsImmediate()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = Arranged(new ControlChrome { Background = s_gray });

            chrome.OverlayBrush = s_red;

            Assert.AreEqual(1.0, chrome.TransitionProgress);
            AssertPixel(SquareRender.Draw(chrome), 11, 11, ((SolidColorBrush)s_red).Color, "the new brush is drawn");
        });
    }

    [TestMethod]
    public void WithADuration_TheBrushFadesFromThePreviousOne_AndTheControlEndsTheFade()
    {
        DarkUiTestHost.Run(() =>
        {
            var chrome = Arranged(new ControlChrome { Background = s_gray, OverlayBrush = s_red, TransitionDuration = TimeSpan.FromMilliseconds(60) });

            chrome.OverlayBrush = s_blue;

            Assert.AreEqual(0.0, chrome.TransitionProgress, "the fade starts at the previous brush");

            // One frame of the fade: the previous brush at half, then the new brush at half, over the background.
            chrome.TransitionProgress = 0.5;

            Color red = ((SolidColorBrush)s_red).Color;
            Color blue = ((SolidColorBrush)s_blue).Color;
            Color gray = ((SolidColorBrush)s_gray).Color;
            Color pixel = SquareRender.PixelAt(SquareRender.Draw(chrome), 11, 11);

            double Mix(double a, double b) => (a * 0.5) + (b * 0.5);

            Assert.AreEqual(Mix(blue.R, Mix(red.R, gray.R)), pixel.R, 2.0, "red");
            Assert.AreEqual(Mix(blue.B, Mix(red.B, gray.B)), pixel.B, 2.0, "blue");

            var watch = Stopwatch.StartNew();

            while (chrome.TransitionProgress < 1.0 && watch.ElapsedMilliseconds < 3000)
            {
                ElementKit.Settle();
                Thread.Sleep(5);
            }

            Assert.AreEqual(1.0, chrome.TransitionProgress, "the fade ended");
            AssertPixel(SquareRender.Draw(chrome), 11, 11, blue, "the new brush is drawn");
        });
    }

    [TestMethod]
    public void BevelStyleNone_DrawsTheBorderBrush_AndSunkenSwapsTheEdges()
    {
        DarkUiTestHost.Run(() =>
        {
            var white = Brushes.White;
            var black = Brushes.Black;

            ControlChrome Make(BevelStyle style)
                => new() { Background = s_gray, BorderBrush = s_blue, BorderThickness = new Thickness(1), LightEdgeBrush = white, DarkEdgeBrush = black, BevelStyle = style };

            AssertPixel(SquareRender.Draw(Make(BevelStyle.None)), 11, 0, ((SolidColorBrush)s_blue).Color, "none: the border brush");
            AssertPixel(SquareRender.Draw(Make(BevelStyle.Raised)), 11, 0, Colors.White, "raised: light on top");
            AssertPixel(SquareRender.Draw(Make(BevelStyle.Sunken)), 11, 0, Colors.Black, "sunken: dark on top");
        });
    }

    [TestMethod]
    public void TheBevelStyle_CanBeSetOnATemplatedControl()
    {
        DarkUiTestHost.Run(() =>
        {
            var button = new Button();

            Assert.AreEqual(BevelStyle.Raised, ControlChrome.GetBevelStyle(button));

            ControlChrome.SetBevelStyle(button, BevelStyle.None);

            Assert.AreEqual(BevelStyle.None, ControlChrome.GetBevelStyle(button));
        });
    }

    // The hit test that input makes: it skips what is not hit test visible, as the outline layer is. (InputHitTest itself needs a visible element.)
    private static DependencyObject? HitInput(Visual root, Point point)
    {
        DependencyObject? hit = null;

        VisualTreeHelper.HitTest(
            root,
            static candidate => candidate is UIElement { IsHitTestVisible: false } ? HitTestFilterBehavior.ContinueSkipSelfAndChildren : HitTestFilterBehavior.Continue,
            result =>
            {
                hit = result.VisualHit;

                return HitTestResultBehavior.Stop;
            },
            new PointHitTestParameters(point));

        return hit;
    }

    private static ControlChrome Arranged(ControlChrome chrome)
    {
        var size = new Size(SquareRender.Side, SquareRender.Side);

        chrome.Measure(size);
        chrome.Arrange(new Rect(size));

        return chrome;
    }

    private static void AssertPixel(BitmapSource bitmap, int x, int y, Color expected, string message)
        => Assert.AreEqual(expected, SquareRender.PixelAt(bitmap, x, y), message);
}
