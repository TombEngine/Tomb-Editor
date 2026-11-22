#nullable enable

using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;
using System.Windows;

namespace TombEditor.Tests.Docking;

[TestClass]
public class DockFlyoutSizingTests
{
    [TestMethod]
    public void NoSizeYet_OpensAtThePreferredSize()
        => Assert.AreEqual(286, DockFlyoutSizing.Resolve(current: 0, minimum: 150, preferred: 286));

    [TestMethod]
    public void PreferredSizeBelowTheMinimum_UsesTheMinimum()
        => Assert.AreEqual(300, DockFlyoutSizing.Resolve(current: 0, minimum: 300, preferred: 200));

    [TestMethod]
    public void SizeTheUserDragged_IsKept()
        => Assert.AreEqual(400, DockFlyoutSizing.Resolve(current: 400, minimum: 150, preferred: 286));

    [TestMethod]
    public void SavedSizeBelowTheMinimum_IsRaisedToIt()
        => Assert.AreEqual(150, DockFlyoutSizing.Resolve(current: 100, minimum: 150, preferred: 286));

    [TestMethod]
    public void Apply_SetsMinimumAndStartingSizeOfBothAxes()
    {
        var anchorable = new LayoutAnchorable();

        DockFlyoutSizing.Apply(anchorable, new Size(180, 120), new Size(260, 320));

        Assert.AreEqual(180, anchorable.AutoHideMinWidth);
        Assert.AreEqual(120, anchorable.AutoHideMinHeight);
        Assert.AreEqual(260, anchorable.AutoHideWidth);
        Assert.AreEqual(320, anchorable.AutoHideHeight);
    }

    [TestMethod]
    public void Apply_KeepsADraggedWidthAndStartsTheOtherAxis()
    {
        var anchorable = new LayoutAnchorable { AutoHideWidth = 500 };

        DockFlyoutSizing.Apply(anchorable, new Size(180, 120), new Size(260, 320));

        Assert.AreEqual(500, anchorable.AutoHideWidth);
        Assert.AreEqual(320, anchorable.AutoHideHeight);
    }
}
