using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.StatusBars;

namespace TombLib.Workbench.Tests.StatusBars;

/// <summary>
/// The panel of the status bars and the row of the items: what gives way when the bar gets short, and that nothing moves while the user drags.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class StatusBarPanelTests
{
    [TestMethod]
    public void TheMiddleGivesWayFirst_ThenTheItems_ThenTheLastTextAtTheLeft() => WpfTestHost.Run(static () =>
    {
        var bar = new Bar();

        bar.Lay(1000.0);
        Assert.AreEqual("200 100 | 450 100 | 750 200 | 950 50", bar.Describe());

        bar.Lay(700.0);
        Assert.AreEqual("200 100 | 316 100 | 450 200 | 650 50", bar.Describe(), "The text moves aside before it gives way.");

        bar.Lay(650.0);
        Assert.AreEqual("200 100 | - | 400 200 | 600 50", bar.Describe());

        bar.Lay(500.0);
        Assert.AreEqual("200 100 | - | 300 150 | 450 50", bar.Describe(), "The items get what the texts leave.");

        bar.Lay(370.0);
        Assert.AreEqual("200 64 | - | 264 56 | 320 50", bar.Describe(), "The items keep the room of their button.");
    });

    [TestMethod]
    public void AnUrgentTextInTheMiddleStaysBeforeTheItems() => WpfTestHost.Run(static () =>
    {
        var bar = new Bar();
        StatusBarPanel.SetIsUrgent(bar.Middle, true);

        bar.Lay(700.0);
        Assert.AreEqual("200 100 | 316 100 | 450 200 | 650 50", bar.Describe());

        bar.Lay(600.0);
        Assert.AreEqual("200 100 | 316 100 | 432 118 | 550 50", bar.Describe(), "The items get what it leaves.");

        bar.Lay(530.0);
        Assert.AreEqual("200 100 | - | 424 56 | 480 50", bar.Describe(), "The button of the items and the texts at the left still have their room, and the items stay behind it.");

        // Nobody keeps room for a text that is not there.
        bar.Middle.Visibility = Visibility.Collapsed;
        bar.Lay(600.0);
        Assert.AreEqual("200 100 | - | 350 200 | 550 50", bar.Describe());
    });

    [TestMethod]
    public void ATextThatGetsShorterKeepsItsRoom_WhileTheUserDragsAndAMomentLonger() => WpfTestHost.Run(static () =>
    {
        var bar = new Bar();
        bool isDragging = true;

        bar.Panel.Calm.IsUserDragging = () => isDragging;
        bar.Lay(700.0);

        bar.Second.Width = 40.0;
        bar.Lay(700.0);
        Assert.AreEqual("200 40 | 316 100 | 450 200 | 650 50", bar.Describe(), "What stands beside it does not move.");

        Wait(700);
        bar.Lay(700.0);
        Assert.AreEqual((true, 316.0), (bar.Panel.Calm.IsWaiting, bar.Left(bar.Middle)));

        isDragging = false;
        Wait(700);
        bar.Lay(700.0);
        Assert.AreEqual((false, 300.0), (bar.Panel.Calm.IsWaiting, bar.Left(bar.Middle)), "The middle of the bar is free now.");

        bar.Second.Width = 120.0;
        bar.Lay(700.0);
        Assert.AreEqual("200 120 | - | 450 200 | 650 50", bar.Describe(), "A longer text gets its room at once.");
    });

    [TestMethod]
    public void ABarWithOnlyTheTextsOfTheProgramHasNoTimer() => WpfTestHost.Run(static () =>
    {
        var bar = new Bar();

        bar.Middle.Visibility = Visibility.Collapsed;
        bar.Items.Visibility = Visibility.Collapsed;
        bar.Lay(740.0);
        bar.Second.Width = 40.0;
        bar.Lay(740.0);

        Assert.IsFalse(bar.Panel.Calm.IsWaiting);
    });

    [TestMethod]
    public void TheRowHidesWhatDoesNotFitBehindItsButton() => WpfTestHost.Run(static () =>
    {
        var row = new OverflowRow();
        var button = new Border { Width = 24.0 };
        Border[] items = [new() { Width = 96.0 }, new() { Width = 46.0 }, new() { Width = 96.0 }];
        int changes = 0;

        row.Children.Add(button);
        Array.ForEach(items, item => row.Children.Add(item));
        row.HiddenChanged += () => changes++;

        // Each item has a gap of 4 at its left.
        Lay(250.0);
        Assert.AreEqual((0, 0, Visibility.Hidden), (changes, row.HiddenItems.Count, button.Visibility));
        Assert.AreEqual(250.0, row.DesiredSize.Width);

        Lay(249.0);
        CollectionAssert.AreEqual(new[] { items[0] }, row.HiddenItems.ToArray());
        Assert.AreEqual((1, Visibility.Visible, Visibility.Hidden, Visibility.Visible), (changes, button.Visibility, items[0].Visibility, items[1].Visibility));
        Assert.AreEqual(174.0, row.DesiredSize.Width);

        Lay(30.0);
        CollectionAssert.AreEqual(items, row.HiddenItems.ToArray());
        Lay(30.0);
        Assert.AreEqual(2, changes);

        Lay(250.0);
        Assert.AreEqual((3, 0), (changes, row.HiddenItems.Count));
        Assert.IsTrue(items.All(static item => item.Visibility is Visibility.Visible));

        void Lay(double width)
        {
            row.Measure(new Size(width, 20.0));
            row.Arrange(new Rect(0.0, 0.0, width, 20.0));
        }
    });

    [TestMethod]
    public void ATextShowsItselfWhole_OrShorter_OrNotAtAll() => WpfTestHost.Run(static () =>
    {
        var block = new TextBlock();
        var text = new FittingText { Child = block, Text = "Autosaved 21:17", ShortText = "Autosaved" };

        Assert.AreEqual("Autosaved 21:17", Shown(500.0));

        double whole = text.DesiredSize.Width;

        Assert.AreEqual("Autosaved 21:17", Shown(whole));
        Assert.AreEqual("Autosaved", Shown(whole - 1.0));
        Assert.AreEqual(string.Empty, Shown(text.DesiredSize.Width - 1.0));
        Assert.AreEqual(0.0, text.DesiredSize.Width);
        Assert.AreEqual("Autosaved 21:17", Shown(500.0));

        text.Text = "Failed";
        text.ShortText = string.Empty;
        Assert.AreEqual(string.Empty, Shown(5.0));

        string Shown(double room)
        {
            text.Measure(new Size(room, 20.0));

            return block.Text;
        }
    });

    private static void Wait(int milliseconds)
    {
        var watch = Stopwatch.StartNew();

        while (watch.ElapsedMilliseconds < milliseconds)
        {
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
            Thread.Sleep(5);
        }
    }

    // Two texts of 200 and 100 at the left, one of 100 in the middle, items of 200 and a text of 50 at the right.
    private sealed class Bar
    {
        public Bar()
        {
            Middle = new FittingBlock(100.0);
            Items = new ShrinkingBlock(200.0);

            StatusBarPanel.SetPlace(Middle, StatusBarPlace.Center);
            StatusBarPanel.SetPlace(End, StatusBarPlace.Right);
            StatusBarPanel.SetPlace(Items, StatusBarPlace.Items);

            foreach (UIElement part in new[] { First, Second, Middle, End, Items })
                Panel.Children.Add(part);
        }

        public StatusBarPanel Panel { get; } = new();

        public Border First { get; } = new() { Width = 200.0 };

        public Border Second { get; } = new() { Width = 100.0 };

        public FrameworkElement Middle { get; }

        public FrameworkElement Items { get; }

        public Border End { get; } = new() { Width = 50.0 };

        public void Lay(double width)
        {
            Panel.InvalidateMeasure();
            Panel.Measure(new Size(width, 20.0));
            Panel.Arrange(new Rect(0.0, 0.0, width, 20.0));
            Panel.UpdateLayout();
        }

        public double Left(FrameworkElement part)
            => LayoutInformation.GetLayoutSlot(part).Left;

        // The place and the width of the second text, the middle, the items and the end; a line for a part without room.
        public string Describe()
            => string.Join(" | ", new[] { Second, Middle, Items, End }.Select(part => LayoutInformation.GetLayoutSlot(part)).Select(static slot => slot.Width > 0.0 ? $"{slot.Left:0} {slot.Width:0}" : "-"));
    }

    // Has its width or nothing.
    private sealed class FittingBlock(double width) : FrameworkElement
    {
        protected override Size MeasureOverride(Size availableSize)
            => new(availableSize.Width >= width ? width : 0.0, 10.0);
    }

    // Has its width or what is left.
    private sealed class ShrinkingBlock(double width) : FrameworkElement
    {
        protected override Size MeasureOverride(Size availableSize)
            => new(Math.Min(availableSize.Width, width), 10.0);
    }
}
