using DarkUI.WPF;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombLib.Types;
using WadTool.Controls;

namespace WadTool.Tests;

/// <summary>The curve editor draws nothing beyond its border, and each handle can be seen whole and dragged, also in a corner.</summary>
[TestClass]
[DoNotParallelize]
public class BezierCurveEditorTests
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

    [TestMethod]
    [DynamicData(nameof(Curves))]
    public void AHandleIsWholeInsideTheBorder(string name, BezierCurve2 curve)
        => WithEditor(curve, editor =>
        {
            foreach (Point handle in editor.GetScreenPoints()[1..3])
                Assert.IsTrue(handle.X is >= 8 and <= Side - 8 && handle.Y is >= 8 and <= Side - 8, $"A handle of the curve {name} is at {handle}.");
        });

    [TestMethod]
    public void AHandleInACornerCanBeGrabbedAndMovedAway()
        => WithEditor(BezierCurve2.EaseIn, editor =>
        {
            Drag(editor, editor.GetScreenPoints()[2], new Point(Side / 2, Side / 2));

            Assert.AreEqual(new Vector2(0.5f, 0.5f), editor.Value.EndHandle);
            Assert.AreEqual(BezierCurve2.EaseIn.StartHandle, editor.Value.StartHandle, "The other handle stays.");
        });

    [TestMethod]
    public void AHandleDraggedBeyondTheBorder_StopsExactlyInTheCorner_AndTheOtherOneStays()
        => WithEditor(BezierCurve2.EaseIn, editor =>
        {
            Assert.IsTrue(editor.BeginDrag(editor.GetScreenPoints()[1]));

            // The curve is exactly linear in the corner, and the next move must not take the handles for the ones of an untouched linear curve.
            editor.DragTo(new Point(-50, Side + 50));
            Assert.AreEqual(Vector2.Zero, editor.Value.StartHandle);
            editor.DragTo(new Point(-60, Side + 60));
            Assert.AreEqual(Vector2.Zero, editor.Value.StartHandle);
            Assert.AreEqual(Vector2.One, editor.Value.EndHandle);
            editor.EndDrag();
        });

    [TestMethod]
    public void AHandleOfALinearCurve_LeavesTheOtherOneWhereItIsShown()
        => WithEditor(BezierCurve2.Linear, editor =>
        {
            Drag(editor, editor.GetScreenPoints()[1], new Point(Side / 2, Side / 2));

            Assert.AreEqual(new Vector2(0.5f, 0.5f), editor.Value.StartHandle);
            Assert.AreEqual(new Vector2(2.0f / 3.0f), editor.Value.EndHandle);
        });

    private static void Drag(BezierCurveEditor editor, Point from, Point to)
    {
        Assert.IsTrue(editor.BeginDrag(from), "No handle is there.");
        editor.DragTo(to);
        editor.EndDrag();
    }

    private static void WithEditor(BezierCurve2 curve, Action<BezierCurveEditor> test)
        => StaUiThread.Run(() =>
        {
            var editor = new BezierCurveEditor { Value = curve.Clone() };

            editor.Measure(new Size(Side, Side));
            editor.Arrange(new Rect(0, 0, Side, Side));
            test(editor);
        });

    private static bool IsInside(int position)
        => position is >= Space and < Space + Side;
}
