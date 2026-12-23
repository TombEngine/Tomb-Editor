using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TestSupport;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.DockableViews.AnimationEditor;

namespace WadTool.Tests;

/// <summary>Checks that the tool bars of the editor windows separate their groups with DarkUI separators one pixel wide, as the borders they replace were.</summary>
[TestClass]
[DoNotParallelize]
public class ToolBarSeparatorTests
{
    [TestMethod]
    public void MeshEditorToolBarSeparatorsAreSeparators()
        => StaUiThread.Run(() => AssertSeparators(new MeshEditorWindow(), expectedCount: 5, expectedWidth: 7.0));

    [TestMethod]
    public void AnimationEditorToolBarSeparatorsAreSeparators()
        => StaUiThread.Run(() => AssertSeparators(new AnimationEditorWindow(), expectedCount: 2, expectedWidth: 7.0));

    [TestMethod]
    public void TimelineTransportSeparatorIsASeparator()
        => StaUiThread.Run(() => AssertSeparators(new TimelinePanel(), expectedCount: 1, expectedWidth: 7.0));

    private static void AssertSeparators(FrameworkElement view, int expectedCount, double expectedWidth)
    {
        var style = view.FindResource("TbSep");
        var separators = LogicalTree.Descendants(view).OfType<Separator>().Where(separator => ReferenceEquals(separator.Style, style)).ToList();

        Assert.AreEqual(expectedCount, separators.Count);

        foreach (var separator in separators)
        {
            separator.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            // One pixel of line between a margin of three on each side. At a fractional display scale the layout rounds the parts to whole device pixels, which moves the width by less than one.
            double scale = VisualTreeHelper.GetDpi(separator).DpiScaleX;

            Assert.AreEqual(expectedWidth, separator.DesiredSize.Width, scale == 1.0 ? 0.0 : 1.0 / scale);
        }
    }
}
