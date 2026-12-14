using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using DarkUI.WPF.Behaviors;
using DarkUI.WPF.Tests.Infrastructure;
using Microsoft.Xaml.Behaviors;

namespace DarkUI.WPF.Tests.Behaviors;

/// <summary>
/// <see cref="AutoScrollToEndBehavior"/>: a list, a text box and a scroll viewer over a collection keep their end in sight while content is added, once after a burst, and the behavior lets go of
/// the collection when it detaches.
/// </summary>
[TestClass]
public class AutoScrollToEndBehaviorTests
{
    private static Window Show(FrameworkElement content, double width = 300, double height = 200)
    {
        var window = new Window
        {
            Content = content,
            Width = width,
            Height = height,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        window.Show();

        return window;
    }

    private static ObservableCollection<string> Lines(int count)
        => new(Enumerable.Range(0, count).Select(static index => "line " + index));

    private static ScrollViewer ScrollerOf(ListBox list)
        => ElementKit.FindRequired<ScrollViewer>(list);

    [TestMethod]
    public void AListFollowsItsEndWhenItemsAreAdded()
    {
        DarkUiTestHost.Run(() =>
        {
            ObservableCollection<string> lines = Lines(100);
            var list = new ListBox { ItemsSource = lines };

            Interaction.GetBehaviors(list).Add(new AutoScrollToEndBehavior());

            Window window = Show(list, 300, 160);

            try
            {
                ElementKit.Settle();

                ScrollViewer scroller = ScrollerOf(list);

                Assert.AreEqual(0, scroller.VerticalOffset, "Nothing was added yet: the list starts at its top.");

                for (int index = 0; index < 50; index++)
                    lines.Add("new line " + index);

                ElementKit.Settle();

                Assert.IsTrue(scroller.ScrollableHeight > 0);
                Assert.AreEqual(scroller.ScrollableHeight, scroller.VerticalOffset, 0.5, "The last line is in sight.");
                Assert.IsTrue(list.Items[^1] is "new line 49");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ARemovalOrAClearScrollsNothing()
    {
        DarkUiTestHost.Run(() =>
        {
            ObservableCollection<string> lines = Lines(100);
            var list = new ListBox { ItemsSource = lines };

            Interaction.GetBehaviors(list).Add(new AutoScrollToEndBehavior());

            Window window = Show(list, 300, 160);

            try
            {
                ElementKit.Settle();

                ScrollViewer scroller = ScrollerOf(list);

                scroller.ScrollToVerticalOffset(20);
                ElementKit.Settle();

                lines.RemoveAt(99);
                ElementKit.Settle();

                Assert.AreEqual(20, scroller.VerticalOffset, 0.5, "A line that goes away does not move the list to its end.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ATextBoxFollowsItsEndWhenTextIsAdded()
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new TextBox { AcceptsReturn = true, IsReadOnly = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Text = string.Join("\n", Lines(100)) };

            Interaction.GetBehaviors(box).Add(new AutoScrollToEndBehavior());

            Window window = Show(box, 300, 160);

            try
            {
                ElementKit.Settle();

                box.AppendText("\nthe last line");
                ElementKit.Settle();

                Assert.IsTrue(box.VerticalOffset > 0);
                Assert.AreEqual(box.ExtentHeight - box.ViewportHeight, box.VerticalOffset, 1.0, "The last line is in sight.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AScrollViewerFollowsTheCollectionThatTheSourceNames()
    {
        DarkUiTestHost.Run(() =>
        {
            ObservableCollection<string> lines = Lines(100);
            var scroller = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new ItemsControl { ItemsSource = lines } };

            Interaction.GetBehaviors(scroller).Add(new AutoScrollToEndBehavior { Source = lines });

            Window window = Show(scroller, 300, 160);

            try
            {
                ElementKit.Settle();

                lines.Add("another line");
                ElementKit.Settle();

                Assert.IsTrue(scroller.ScrollableHeight > 0);
                Assert.AreEqual(scroller.ScrollableHeight, scroller.VerticalOffset, 0.5);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ABurstOfLinesQueuesOneScroll()
    {
        DarkUiTestHost.Run(() =>
        {
            ObservableCollection<string> lines = Lines(100);
            var list = new ListBox { ItemsSource = lines };

            Interaction.GetBehaviors(list).Add(new AutoScrollToEndBehavior());

            Window window = Show(list, 300, 160);

            try
            {
                ElementKit.Settle();

                int before = ((IEnumerable<string>)lines).Count();

                for (int index = 0; index < 500; index++)
                    lines.Add("burst " + index);

                ElementKit.Settle();

                Assert.AreEqual(before + 500, lines.Count);
                Assert.AreEqual(ScrollerOf(list).ScrollableHeight, ScrollerOf(list).VerticalOffset, 0.5);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void ADetachedBehaviorNoLongerFollows()
    {
        DarkUiTestHost.Run(() =>
        {
            ObservableCollection<string> lines = Lines(100);
            var list = new ListBox { ItemsSource = lines };
            var behavior = new AutoScrollToEndBehavior();

            Interaction.GetBehaviors(list).Add(behavior);

            Window window = Show(list, 300, 160);

            try
            {
                ElementKit.Settle();

                Interaction.GetBehaviors(list).Remove(behavior);

                lines.Add("after the detach");
                ElementKit.Settle();

                Assert.AreEqual(0, ScrollerOf(list).VerticalOffset, 0.5);
            }
            finally
            {
                window.Close();
            }
        });
    }
}
