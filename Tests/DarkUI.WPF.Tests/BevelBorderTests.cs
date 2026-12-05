using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="BevelBorder"/> measures and renders exactly like <see cref="Border"/> when it has no bevel, and draws the same pixels as the
/// two stacked borders of the old Classic button template when it has one (modernization plan, section 3.2).
/// </summary>
[TestClass]
public class BevelBorderTests
{
    private const int Side = 24;

    private static readonly Thickness[] s_thicknesses = [new(0), new(1), new(2), new(3), new(1, 2, 3, 0), new(0, 1, 0, 2)];
    private static readonly Thickness[] s_paddings = [new(0), new(4, 2, 1, 3)];

    private static readonly Brush s_background = new SolidColorBrush(Color.FromRgb(0x98, 0x98, 0x98));
    private static readonly Brush s_borderBrush = new SolidColorBrush(Color.FromRgb(0x20, 0x60, 0xA0));
    private static readonly Brush s_light = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
    private static readonly Brush s_dark = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00));

    [TestMethod]
    public void WithoutBrushes_MeasureEqualsBorder()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (Thickness thickness in s_thicknesses)
            {
                foreach (Thickness padding in s_paddings)
                {
                    var border = new Border { BorderThickness = thickness, Padding = padding, Child = new FixedElement() };
                    var bevel = new BevelBorder { BorderThickness = thickness, Padding = padding, Child = new FixedElement() };

                    border.Measure(new Size(200, 200));
                    bevel.Measure(new Size(200, 200));

                    Assert.AreEqual(border.DesiredSize, bevel.DesiredSize, $"thickness {thickness}, padding {padding}");
                }
            }
        });
    }

    [TestMethod]
    public void WithNullOrTransparentBrushes_RendersByteIdenticalToBorder()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (Thickness thickness in s_thicknesses)
            {
                byte[] expected = ImageFiles.ReadPixels(Render(new Border { BorderThickness = thickness, Background = s_background, BorderBrush = s_borderBrush }));

                foreach ((Brush? light, Brush? dark) in new (Brush?, Brush?)[] { (null, null), (Brushes.Transparent, Brushes.Transparent), (null, Brushes.Transparent) })
                {
                    foreach (bool inverted in new[] { false, true })
                    {
                        var bevel = new BevelBorder
                        {
                            BorderThickness = thickness,
                            Background = s_background,
                            BorderBrush = s_borderBrush,
                            LightEdgeBrush = light,
                            DarkEdgeBrush = dark,
                            IsInverted = inverted
                        };

                        CollectionAssert.AreEqual(expected, ImageFiles.ReadPixels(Render(bevel)), $"thickness {thickness}, inverted {inverted}");
                    }
                }
            }
        });
    }

    [TestMethod]
    public void WithBrushes_DrawsTheStackedBordersOfTheOldClassicTemplate()
    {
        DarkUiTestHost.Run(() =>
        {
            foreach (bool inverted in new[] { false, true })
            {
                Brush light = inverted ? s_dark : s_light;
                Brush dark = inverted ? s_light : s_dark;

                var stacked = new Grid();

                stacked.Children.Add(new Border { Background = s_background, BorderBrush = light, BorderThickness = new Thickness(1, 1, 0, 0) });
                stacked.Children.Add(new Border { BorderBrush = dark, BorderThickness = new Thickness(0, 0, 1, 1) });

                var bevel = new BevelBorder
                {
                    Background = s_background,
                    BorderBrush = s_borderBrush,
                    BorderThickness = new Thickness(1),
                    LightEdgeBrush = s_light,
                    DarkEdgeBrush = s_dark,
                    IsInverted = inverted
                };

                CollectionAssert.AreEqual(ImageFiles.ReadPixels(Render(stacked)), ImageFiles.ReadPixels(Render(bevel)), $"inverted {inverted}");
            }
        });
    }

    [TestMethod]
    public void WithBrushes_IgnoresBorderBrush_AndTheDarkEdgeWinsTheCorners()
    {
        DarkUiTestHost.Run(() =>
        {
            var bevel = new BevelBorder
            {
                Background = s_background,
                BorderBrush = s_borderBrush,
                BorderThickness = new Thickness(1),
                LightEdgeBrush = s_light,
                DarkEdgeBrush = s_dark
            };

            byte[] pixels = ImageFiles.ReadPixels(Render(bevel));

            Assert.AreEqual(0xFF, Pixel(pixels, 0, 0).R, "top-left corner is light");
            Assert.AreEqual(0xFF, Pixel(pixels, 10, 0).R, "top edge is light");
            Assert.AreEqual(0x00, Pixel(pixels, Side - 1, 0).R, "top-right corner is dark");
            Assert.AreEqual(0x00, Pixel(pixels, 0, Side - 1).R, "bottom-left corner is dark");
            Assert.AreEqual(0x00, Pixel(pixels, Side - 1, Side - 1).R, "bottom-right corner is dark");
            Assert.AreEqual(0x98, Pixel(pixels, 10, 10).R, "the inside is the background");
        });
    }

    [TestMethod]
    public void WithRoundedCorners_FallsBackToTheBorder()
    {
        DarkUiTestHost.Run(() =>
        {
            var radius = new CornerRadius(4);
            byte[] expected = ImageFiles.ReadPixels(Render(new Border { BorderThickness = new Thickness(1), Background = s_background, BorderBrush = s_borderBrush, CornerRadius = radius }));
            var bevel = new BevelBorder
            {
                BorderThickness = new Thickness(1),
                Background = s_background,
                BorderBrush = s_borderBrush,
                CornerRadius = radius,
                LightEdgeBrush = s_light,
                DarkEdgeBrush = s_dark
            };

            CollectionAssert.AreEqual(expected, ImageFiles.ReadPixels(Render(bevel)));
        });
    }

    private static (byte R, byte G, byte B, byte A) Pixel(byte[] pixels, int x, int y)
    {
        int index = ((y * Side) + x) * 4;

        return (pixels[index + 2], pixels[index + 1], pixels[index], pixels[index + 3]);
    }

    private static BitmapSource Render(FrameworkElement element)
    {
        var host = new Border { Width = Side, Height = Side, Child = element, SnapsToDevicePixels = true, UseLayoutRounding = true };
        var size = new Size(Side, Side);

        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap(Side, Side, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(host);

        return bitmap;
    }

    private sealed class FixedElement : FrameworkElement
    {
        protected override Size MeasureOverride(Size availableSize)
            => new(30, 20);
    }
}
