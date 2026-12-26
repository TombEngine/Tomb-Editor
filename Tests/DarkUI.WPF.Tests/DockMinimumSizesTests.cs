using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using AvalonDock.Serializer.Xml;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The one rule for the smallest sizes of the dock panels (<see cref="DockMinimumSizes"/>): a panel is never smaller than the size that its view states, wherever it is, and when a window
/// has no room for that, the panels share the room and scroll.
/// </summary>
[TestClass]
public class DockMinimumSizesTests
{
    private const double Tolerance = 1.0;

    [TestMethod]
    public void PanesThatAreSavedSmaller_OpenAtTheSizeTheirViewsState()
        => Show(600, 800, () => Column(Pane("a", 200, 180, height: "10*"), Pane("b", 150, 120, height: "10*"), Pane("c", 0, 0, height: "900*")), dock =>
        {
            dock.AssertWhole("a");
            dock.AssertWhole("b");
            Assert.AreEqual(200.0, dock.View("a").MinWidth);
        });

    [TestMethod]
    public void AColumnThatIsNarrowerThanItsWidestView_OpensAsWideAsTheView()
        => Show(900, 600, () => Row(Column(Pane("a", 260, 80)), Column(Pane("b", 0, 0))), dock =>
        {
            dock.Panel(0).DockWidth = new GridLength(40);
            dock.Update();
            dock.AssertWhole("a");
        });

    [TestMethod]
    public void APaneWithTabs_IsAsLargeAsTheLargestOfThem()
        => Show(600, 700, () => Column(Tabs("10*", Pane("wide", 300, 60), Pane("high", 100, 220)), Pane("rest", 0, 0, height: "900*")), dock =>
        {
            dock.Select("wide");
            Assert.IsTrue(dock.View("wide").ActualHeight >= 220 - Tolerance, "The pane has the height of the tab that is not shown.");
            dock.AssertWhole("wide");
            dock.Select("high");
            dock.AssertWhole("high");
        });

    [TestMethod]
    public void ARestoredLayoutWithSmallerPanes_OpensAtTheSizeTheViewsState()
        => Show(600, 800, () => Column(Pane("a", 200, 180), Pane("b", 0, 0)), dock =>
        {
            dock.Load(dock.Save().Replace("<LayoutAnchorablePane ", "<LayoutAnchorablePane DockHeight=\"30\" ", StringComparison.Ordinal));
            dock.AssertWhole("a");
        });

    [TestMethod]
    public void APanelThatMovesToAnotherSide_KeepsItsSmallestSize()
        => Show(900, 700, () => Row(Column(Pane("a", 240, 180), Pane("b", 0, 0)), Pane("c", 0, 0)), dock =>
        {
            LayoutAnchorable moved = dock.Find("a");

            moved.Parent.RemoveChild(moved);
            dock.Manager.Layout.RootPanel.Children.Add(new LayoutAnchorablePane(moved) { DockWidth = new GridLength(30) });
            dock.Update();
            dock.AssertWhole("a");
        });

    [TestMethod]
    public void AFloatingWindow_IsNotSmallerThanItsPanel()
        => Show(900, 700, () => Row(Pane("a", 320, 240), Pane("b", 0, 0)), dock =>
        {
            LayoutAnchorable floated = dock.Find("a");

            (floated.FloatingLeft, floated.FloatingTop, floated.FloatingWidth, floated.FloatingHeight) = (-5000, -5000, 120, 90);
            floated.Float();
            dock.Update();

            LayoutAnchorableFloatingWindowControl window = dock.Manager.FloatingWindows.OfType<LayoutAnchorableFloatingWindowControl>().Single();

            FloatingToolWindow.Update(window);
            FloatingToolWindow.Update(window);

            Assert.IsTrue(window.MinWidth >= 320.0 && window.MinHeight >= 240.0, $"The window states {window.MinWidth} x {window.MinHeight}.");
            Assert.IsTrue(window.MinWidth <= 320.0 + 20.0 && window.MinHeight <= 240.0 + 45.0, "Only the frame of the window comes on top.");
            dock.AssertWhole("a");

            window.Width = 50;
            window.Height = 50;
            FloatingToolWindow.Update(window);
            dock.AssertWhole("a");
        });

    [TestMethod]
    public void PanelsThatDoNotFitTogether_ShareTheRoomAndScroll()
        => Show(500, 420, () => Column(Pane("a", 200, 200), Pane("b", 200, 200), Pane("c", 200, 200)), dock =>
        {
            Rect manager = new(dock.Manager.RenderSize);

            foreach (string id in (string[])["a", "b", "c"])
            {
                DockPanelScrollHost host = dock.Host(id);
                Rect bounds = host.TransformToAncestor(dock.Manager).TransformBounds(new Rect(host.RenderSize));

                Assert.IsTrue(manager.Contains(bounds), $"{id} lies inside the window: {bounds} in {manager}.");
                Assert.IsTrue(host.ActualHeight >= 45.0, $"{id} keeps a strip that shows a control: {host.ActualHeight}.");
                Assert.AreEqual(Visibility.Visible, host.ComputedVerticalScrollBarVisibility, id);
                Assert.AreEqual(200.0, dock.View(id).ActualHeight, Tolerance, $"The view of {id} has its smallest size.");
                Assert.AreEqual(200.0 - host.ViewportHeight, host.ScrollableHeight, Tolerance, $"The end of {id} can be scrolled into view.");
            }
        });

    [TestMethod]
    public void AWindowThatShrinksAndGrows_ComesBackToTheSameLayout()
        => Show(700, 900, () => Column(Pane("a", 200, 100, height: "300*"), Pane("b", 200, 150, height: "230"), Pane("c", 200, 150, height: "250")), dock =>
        {
            double[] before = dock.Heights("a", "b", "c");

            foreach (double height in (double[])[640, 420, 300, 200, 520, 610, 900])
                dock.Resize(700, height);

            CollectionAssert.AreEqual(before, dock.Heights("a", "b", "c"));
        });

    [TestMethod]
    public void TheSameWindowSize_GivesTheSameLayout_WhicheverSizeCameBefore()
        => Show(700, 900, () => Column(Pane("a", 200, 100, height: "300*"), Pane("b", 200, 150, height: "230"), Pane("c", 200, 150, height: "250")), dock =>
        {
            dock.Resize(700, 560);

            double[] fromAbove = dock.Heights("a", "b", "c");

            dock.Resize(700, 200);
            dock.Resize(700, 560);
            CollectionAssert.AreEqual(fromAbove, dock.Heights("a", "b", "c"));
        });

    [TestMethod]
    public void ASplitterNextToAPaneAtItsMinimum_MovesByTheDistanceOfThePointer()
        => Show(700, 800, () => Column(Pane("a", 200, 200, height: "1*"), Pane("b", 200, 100, height: "100*")), dock =>
        {
            double before = dock.Heights("a")[0];

            dock.DragSplitter(60);
            Assert.AreEqual(before + 60.0, dock.Heights("a")[0], Tolerance);
        });

    [TestMethod]
    public void AHostWithEnoughRoom_ShowsNoBar_AndLeavesTheViewItsSize()
        => Show(600, 600, () => Row(Pane("a", 200, 180), Pane("b", 0, 0)), dock =>
        {
            foreach (string id in (string[])["a", "b"])
            {
                DockPanelScrollHost host = dock.Host(id);

                Assert.AreEqual(ScrollBarVisibility.Disabled, host.VerticalScrollBarVisibility);
                Assert.AreEqual(ScrollBarVisibility.Disabled, host.HorizontalScrollBarVisibility);
                Assert.AreEqual(host.ActualHeight, dock.View(id).ActualHeight, Tolerance);
                Assert.AreEqual(host.ActualWidth, dock.View(id).ActualWidth, Tolerance);
            }
        });

    [TestMethod]
    public void AListInAPanelThatScrolls_StaysVirtualized()
        => Show(500, 300, () => Column(Pane("list", 200, 200, content: new ListBox { ItemsSource = Enumerable.Range(0, 5000).ToList() }), Pane("b", 200, 200)), dock =>
        {
            Assert.AreEqual(Visibility.Visible, dock.Host("list").ComputedVerticalScrollBarVisibility);

            int containers = ElementKit.Descendants(dock.View("list")).OfType<ListBoxItem>().Count();

            Assert.IsTrue(containers is > 0 and < 60, $"{containers} rows were made.");
        });

    [TestMethod]
    public void APanelWithOneRow_NeedsNoMoreThanItsViewStates()
        => DarkUiTestHost.Run(() =>
        {
            var row = new LayoutAnchorable { Content = new Border { MinWidth = 90, MinHeight = 24 } };
            var silent = new LayoutAnchorable { Content = new Border() };

            Assert.AreEqual(new Size(90, 24 + DockMinimumSizes.CaptionHeight), DockMinimumSizes.GetPanelMinimum(row));
            Assert.AreEqual(DockMinimumSizes.Floor, DockMinimumSizes.GetPanelMinimum(silent));
        });

    [TestMethod]
    public void TheFlyoutOfAPanel_IsNotSmallerThanItsPanel()
        => DarkUiTestHost.Run(() =>
        {
            var small = new LayoutAnchorable { Content = new Border { MinWidth = 90, MinHeight = 40 } };
            var large = new LayoutAnchorable { Content = new Border { MinWidth = 340, MinHeight = 260 } };
            DockFlyoutSizing.Defaults defaults = DockFlyoutSizing.Defaults.Standard;

            Assert.AreEqual(new DockFlyoutSizing.Override(defaults.SideMinimum, defaults.BottomMinimum), DockMinimumSizes.GetFlyoutMinimum(small, defaults));
            Assert.AreEqual(new DockFlyoutSizing.Override(340, 260 + DockMinimumSizes.CaptionHeight), DockMinimumSizes.GetFlyoutMinimum(large, defaults));
        });

    private static LayoutAnchorablePane Pane(string id, double minWidth, double minHeight, string height = "1*", FrameworkElement? content = null)
    {
        FrameworkElement view = content ?? new Border();

        view.MinWidth = minWidth;
        view.MinHeight = minHeight;

        return new LayoutAnchorablePane(new LayoutAnchorable { ContentId = id, Title = id, Content = view }) { DockHeight = Length(height) };
    }

    private static LayoutAnchorablePane Tabs(string height, params LayoutAnchorablePane[] panes)
    {
        var pane = new LayoutAnchorablePane { DockHeight = Length(height) };

        foreach (LayoutAnchorablePane single in panes)
        {
            LayoutAnchorable panel = single.Children[0];

            _ = single.Children.Remove(panel);
            pane.Children.Add(panel);
        }

        return pane;
    }

    private static GridLength Length(string text)
        => (GridLength)new GridLengthConverter().ConvertFromInvariantString(text)!;

    private static LayoutPanel Column(params ILayoutPanelElement[] children)
        => Group(Orientation.Vertical, children);

    private static LayoutPanel Row(params ILayoutPanelElement[] children)
        => Group(Orientation.Horizontal, children);

    private static LayoutPanel Group(Orientation orientation, ILayoutPanelElement[] children)
    {
        var panel = new LayoutPanel { Orientation = orientation };

        foreach (ILayoutPanelElement child in children)
            panel.Children.Add(child);

        return panel;
    }

    private static void Show(double width, double height, Func<LayoutPanel> root, Action<ShownDock> check)
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            using var dock = new ShownDock(root(), width, height);

            check(dock);
        });

    private sealed class ShownDock : IDisposable
    {
        private readonly Window _window;

        public ShownDock(LayoutPanel root, double width, double height)
        {
            Manager = new DockingManager { Theme = new DarkUIDockTheme(), GridSplitterWidth = 4, GridSplitterHeight = 4, Layout = new LayoutRoot { RootPanel = root } };
            _ = DockMinimumSizes.Attach(Manager);

            _window = new Window
            {
                Content = Manager,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                Width = width,
                Height = height,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            _window.Show();
            Update();
            Update();
        }

        public DockingManager Manager { get; }

        public LayoutPanel Panel(int index)
            => (LayoutPanel)Manager.Layout.RootPanel.Children[index];

        public LayoutAnchorable Find(string id)
            => Manager.Layout.Descendents().OfType<LayoutAnchorable>().Single(panel => panel.ContentId == id);

        public FrameworkElement View(string id)
            => (FrameworkElement)Find(id).Content;

        public DockPanelScrollHost Host(string id)
        {
            for (DependencyObject? node = View(id); node is not null; node = System.Windows.Media.VisualTreeHelper.GetParent(node))
            {
                if (node is DockPanelScrollHost host)
                    return host;
            }

            throw new AssertFailedException($"The panel {id} has no scroll host.");
        }

        public double[] Heights(params string[] ids)
            => [.. ids.Select(id => Math.Round(Host(id).ActualHeight))];

        public void Select(string id)
        {
            Find(id).IsSelected = true;
            Update();
        }

        public void Update()
            => FloatingToolWindow.Update(_window);

        public void Resize(double width, double height)
        {
            _window.Width = width;
            _window.Height = height;
            Update();
        }

        // What AvalonDock does when the user lets the splitter go: it reads the place of the ghost line, which only a drag with the mouse makes, so the drag is played through its events.
        public void DragSplitter(double distance)
        {
            LayoutGridResizerControl splitter = ElementKit.Descendants(Manager).OfType<LayoutGridResizerControl>().First(candidate => candidate.IsVisible && candidate.ActualHeight > 0);

            splitter.RaiseEvent(new DragStartedEventArgs(0, 0) { Source = splitter });
            splitter.RaiseEvent(new DragDeltaEventArgs(0, distance) { Source = splitter });
            splitter.RaiseEvent(new DragCompletedEventArgs(0, distance, false) { Source = splitter });
            Update();
        }

        public void AssertWhole(string id)
        {
            FrameworkElement view = View(id);
            DockPanelScrollHost host = Host(id);

            Assert.IsTrue(host.ActualWidth >= view.MinWidth - Tolerance && host.ActualHeight >= view.MinHeight - Tolerance,
                $"{id} has {host.ActualWidth} x {host.ActualHeight}; its view states {view.MinWidth} x {view.MinHeight}.");
            Assert.AreEqual(ScrollBarVisibility.Disabled, host.VerticalScrollBarVisibility, $"{id} does not scroll");
            Assert.AreEqual(ScrollBarVisibility.Disabled, host.HorizontalScrollBarVisibility, $"{id} does not scroll");
        }

        public string Save()
        {
            using var writer = new StringWriter();

            new XmlLayoutSerializer(Manager).Serialize(writer);

            return writer.ToString();
        }

        public void Load(string text)
        {
            var serializer = new XmlLayoutSerializer(Manager);
            Dictionary<string, object> views = Manager.Layout.Descendents().OfType<LayoutAnchorable>().ToDictionary(static panel => panel.ContentId, static panel => panel.Content);

            serializer.LayoutSerializationCallback += (_, e) => e.Content = views[e.Model.ContentId];

            using var reader = new StringReader(text);

            serializer.Deserialize(reader);
            Update();
            Update();
        }

        public void Dispose()
        {
            foreach (Window window in Manager.FloatingWindows.ToArray())
                window.Close();

            _window.Close();
        }
    }
}
