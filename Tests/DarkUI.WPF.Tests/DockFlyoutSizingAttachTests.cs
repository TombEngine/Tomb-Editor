using System.IO;
using System.Windows;
using System.Windows.Controls;
using AvalonDock;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The one rule that sizes the auto-hide flyout of every dock pane (<see cref="DockFlyoutSizing.Attach"/>): a collapsing pane opens at the size it had while
/// docked, a pane with no size opens at the default of its side, an unusable stored size is raised to the minimum, and a size that the user dragged is kept
/// through a save and a restore of the layout, until the pane is docked and collapsed again (its docked size wins then).
/// </summary>
[TestClass]
public class DockFlyoutSizingAttachTests
{
    private static LayoutAnchorable Pane(string id, double width = 0.0, double height = 0.0)
    {
        var content = new Border { Width = width > 0.0 ? width : 100.0, Height = height > 0.0 ? height : 100.0 };

        // The pane was drawn while docked: its content has the size of the pane.
        content.Measure(new Size(content.Width, content.Height));
        content.Arrange(new Rect(0.0, 0.0, content.Width, content.Height));

        return new LayoutAnchorable { ContentId = id, Title = id, Content = content };
    }

    private static LayoutRoot Layout(LayoutAnchorable side, LayoutAnchorable? bottom = null)
    {
        var root = new LayoutRoot { RootPanel = new LayoutPanel { Orientation = Orientation.Vertical } };
        var row = new LayoutPanel { Orientation = Orientation.Horizontal };

        row.Children.Add(new LayoutAnchorablePane(side));
        row.Children.Add(new LayoutDocumentPane(new LayoutDocument { Title = "document" }));
        root.RootPanel.Children.Add(row);

        if (bottom is not null)
            root.RootPanel.Children.Add(new LayoutAnchorablePane(bottom));

        return root;
    }

    private static LayoutAnchorable Find(DockingManager manager, string id)
        => manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(anchorable => anchorable.ContentId == id);

    // What a save and a restore do: the text of the layout goes back into the manager, which replaces its layout object.
    private static void RoundTrip(DockingManager manager)
    {
        using var stream = new MemoryStream();

        new XmlLayoutSerializer(manager).Serialize(stream);
        stream.Position = 0;

        var serializer = new XmlLayoutSerializer(manager);

        serializer.LayoutSerializationCallback += static (_, e) => e.Content = new Border();
        serializer.Deserialize(stream);
    }

    [TestMethod]
    public void ASideAndABottomPaneWithoutASize_OpenAtTheDefaultsOfTheirAxes()
    {
        DarkUiTestHost.Run(() =>
        {
            var manager = new DockingManager { Layout = Layout(Pane("side"), Pane("bottom")) };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(manager);

            LayoutAnchorable side = Find(manager, "side");
            LayoutAnchorable bottom = Find(manager, "bottom");

            Assert.AreEqual(300.0, side.AutoHideWidth);
            Assert.AreEqual(220.0, side.AutoHideMinWidth);
            Assert.AreEqual(220.0, bottom.AutoHideHeight);
            Assert.AreEqual(120.0, bottom.AutoHideMinHeight);
        });
    }

    [TestMethod]
    public void APaneAddedAfterTheAttach_IsSizedToo()
    {
        DarkUiTestHost.Run(() =>
        {
            var manager = new DockingManager { Layout = Layout(Pane("side")) };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(manager);

            LayoutAnchorable late = Pane("late");

            ((LayoutPanel)manager.Layout.RootPanel.Children[0]).Children.Add(new LayoutAnchorablePane(late));

            Assert.AreEqual(300.0, late.AutoHideWidth, "The pane was added after the attach.");
            Assert.AreEqual(220.0, late.AutoHideMinWidth);
        });
    }

    [TestMethod]
    public void ARestoredLayoutWithATinyStoredWidth_OpensAtTheMinimum()
    {
        DarkUiTestHost.Run(() =>
        {
            var manager = new DockingManager { Layout = Layout(Pane("side")) };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(manager);

            Find(manager, "side").AutoHideWidth = 90.0;

            // The user saved the layout with a 90 pixel flyout, and the next start restores it.
            RoundTrip(manager);

            Assert.AreEqual(220.0, Find(manager, "side").AutoHideWidth, "A stored 90 is raised to the minimum when the layout is restored.");
        });
    }

    [TestMethod]
    public void AWidthTheUserDragged_IsKept_AndSurvivesASaveAndARestore()
    {
        DarkUiTestHost.Run(() =>
        {
            var manager = new DockingManager { Layout = Layout(Pane("side")) };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(manager);

            Find(manager, "side").AutoHideWidth = 400.0;

            Assert.AreEqual(400.0, Find(manager, "side").AutoHideWidth, "Dragging the edge of the flyout writes the width; the rule leaves it.");

            RoundTrip(manager);

            Assert.AreEqual(400.0, Find(manager, "side").AutoHideWidth, "The dragged width comes back with the restored layout.");
        });
    }

    [TestMethod]
    public void ASidePaneThatIsAutoHidden_OpensAtTheWidthItHadWhileDocked()
    {
        DarkUiTestHost.Run(() =>
        {
            var manager = new DockingManager { Layout = Layout(Pane("side", width: 320.0)) };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(manager);

            Find(manager, "side").ToggleAutoHide();

            Assert.IsTrue(Find(manager, "side").IsAutoHidden);
            Assert.AreEqual(320.0, Find(manager, "side").AutoHideWidth);
        });
    }

    [TestMethod]
    public void ABottomPaneThatIsAutoHidden_OpensAtTheHeightItHadWhileDocked()
    {
        DarkUiTestHost.Run(() =>
        {
            var manager = new DockingManager { Layout = Layout(Pane("side"), Pane("bottom", height: 250.0)) };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(manager);

            Find(manager, "bottom").ToggleAutoHide();

            Assert.AreEqual(250.0, Find(manager, "bottom").AutoHideHeight);
        });
    }

    [TestMethod]
    public void APaneRestoredAlreadyHidden_OpensAtTheDefault_AndAnOverrideWins()
    {
        DarkUiTestHost.Run(() =>
        {
            var hidden = new LayoutAnchorable { ContentId = "hidden", Title = "hidden", Content = new Border() };
            var wide = new LayoutAnchorable { ContentId = "wide", Title = "wide", Content = new Border() };
            LayoutRoot root = Layout(Pane("side"));
            var group = new LayoutAnchorGroup();

            group.Children.Add(hidden);
            group.Children.Add(wide);
            root.LeftSide = new LayoutAnchorSide();
            root.LeftSide.Children.Add(group);

            var manager = new DockingManager { Layout = root };

            using DockFlyoutSizingAttachment attachment = DockFlyoutSizing.Attach(
                manager,
                overrides: anchorable => anchorable.ContentId == "wide" ? new DockFlyoutSizing.Override(PreferredWidth: 340.0) : null);

            Assert.IsTrue(hidden.IsAutoHidden);
            Assert.AreEqual(300.0, hidden.AutoHideWidth, "A pane that was never docked here has no docked size: the default of the side.");
            Assert.AreEqual(340.0, wide.AutoHideWidth, "The pane that asks for more gets it.");
        });
    }
}
