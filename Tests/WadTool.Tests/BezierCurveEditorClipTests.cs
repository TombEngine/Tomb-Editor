using DarkUI.WPF;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombLib.Types;
using WadTool.Controls;

namespace WadTool.Tests;

/// <summary>The curve editor draws nothing beyond its border, also when a handle is at the edge.</summary>
[TestClass]
[DoNotParallelize]
public class BezierCurveEditorClipTests
{
    private const int Space = 20;
    private const int Side = 100;

    public static IEnumerable<object[]> Curves =>
    [
        ["Linear", BezierCurve2.Linear],
        ["EaseIn", BezierCurve2.EaseIn],
        ["EaseOut", BezierCurve2.EaseOut],
        ["EaseInOut", BezierCurve2.EaseInOut]
    ];

    [TestMethod]
    [DynamicData(nameof(Curves))]
    public void NothingIsDrawnOutsideTheBorder(string name, BezierCurve2 curve)
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            var editor = new BezierCurveEditor { Value = curve.Clone(), Width = Side, Height = Side, Margin = new Thickness(Space) };
            var host = new Border { Background = Brushes.Magenta, Child = editor };

            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            host.Arrange(new Rect(host.DesiredSize));
            host.UpdateLayout();

            int size = Side + (Space * 2);
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);

            bitmap.Render(host);

            var pixels = new int[size * size];

            bitmap.CopyPixels(pixels, size * sizeof(int), 0);

            int outside = Enumerable.Range(0, pixels.Length).Count(i => !IsInside(i % size) || !IsInside(i / size) ? pixels[i] != unchecked((int)0xFFFF00FF) : false);

            Assert.AreEqual(0, outside, $"Pixels of the curve {name} beyond the border.");
            Assert.AreNotEqual(unchecked((int)0xFFFF00FF), pixels[((size / 2) * size) + (size / 2)], "The editor itself was not drawn.");
        });
    }

    private static bool IsInside(int position)
        => position is >= Space and < Space + Side;
}
