using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A disabled list, tree or grid shows no alternating stripes (round 3, F39), and a disabled grid row dims its content like a list row.
/// </summary>
[TestClass]
public class DisabledListStripeTests
{
    private sealed record Item(string First);

    [TestMethod]
    public void AListBox_ShowsTheStripe_WhenEnabled_AndNotWhenDisabled()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ListBox list = Layout(new ListBox { Width = 120, Height = 80 }, new ListBoxItem { Content = "a" }, new ListBoxItem { Content = "b" });

            Color stripe = StripeColor();

            Assert.AreEqual(stripe, ElementKit.ColorOf(ChromeOf(list, 1).Background), "enabled");

            list.IsEnabled = false;
            ElementKit.Settle();

            Assert.AreNotEqual(stripe, StripeOrDefault(ChromeOf(list, 1).Background), "disabled");

            list.IsEnabled = true;
            ElementKit.Settle();

            Assert.AreEqual(stripe, ElementKit.ColorOf(ChromeOf(list, 1).Background), "enabled again");
        });
    }

    [TestMethod]
    public void ATreeView_ShowsTheStripe_WhenEnabled_AndNotWhenDisabled()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            TreeView tree = new() { Width = 120, Height = 80 };

            tree.Items.Add(new AlternatingTreeViewItem { Header = "a" });
            tree.Items.Add(new AlternatingTreeViewItem { Header = "b" });
            Layout(tree);

            Color stripe = StripeColor();
            ControlChrome second = ElementKit.FindRequiredPart<ControlChrome>(tree.ItemContainerGenerator.ContainerFromIndex(1) as FrameworkElement ?? throw new AssertFailedException("no container"), "Chrome");

            Assert.AreEqual(stripe, ElementKit.ColorOf(second.Background), "enabled");

            tree.IsEnabled = false;
            ElementKit.Settle();

            Assert.AreNotEqual(stripe, StripeOrDefault(second.Background), "disabled");
            tree.IsEnabled = true;
            ElementKit.Settle();

            Assert.AreEqual(stripe, ElementKit.ColorOf(second.Background), "enabled again");
        });
    }

    [TestMethod]
    public void ADataGrid_ShowsTheStripe_WhenEnabled_AndADisabledRowDimsItsContent()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, Width = 120, Height = 100 };

            grid.Columns.Add(new DataGridTextColumn { Header = string.Empty, Binding = new Binding(nameof(Item.First)), Width = 50 });
            grid.ItemsSource = new[] { new Item("a"), new Item("b"), new Item("c") };
            Layout(grid);

            Color stripe = StripeColor();
            DataGridRow[] rows = [.. ElementKit.Descendants(grid).OfType<DataGridRow>()];
            ControlChrome second = ElementKit.FindRequiredPart<ControlChrome>(rows[1], "Chrome");
            FrameworkElement content = ElementKit.FindRequiredPart(rows[1], "rowContent");

            Assert.AreEqual(stripe, ElementKit.ColorOf(second.Background), "enabled");
            Assert.AreEqual(1.0, content.Opacity, "enabled row is not dimmed");

            grid.IsEnabled = false;
            ElementKit.Settle();

            Assert.AreNotEqual(stripe, StripeOrDefault(second.Background), "disabled");
            Assert.IsTrue(content.Opacity < 1.0, "a disabled row dims its content");

            grid.IsEnabled = true;
            ElementKit.Settle();

            Assert.AreEqual(stripe, ElementKit.ColorOf(second.Background), "enabled again");
            Assert.AreEqual(1.0, content.Opacity, "and the row is not dimmed");
        });
    }

    private static T Layout<T>(T element, params object[] items)
        where T : FrameworkElement
    {
        if (element is ItemsControl itemsControl)
        {
            foreach (object item in items)
                itemsControl.Items.Add(item);
        }

        element.BeginInit();
        element.EndInit();

        var size = new Size(double.IsNaN(element.Width) ? 120.0 : element.Width, double.IsNaN(element.Height) ? 40.0 : element.Height);

        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        ElementKit.Settle();

        return element;
    }

    private static ControlChrome ChromeOf(ListBox list, int index)
        => ElementKit.FindRequiredPart<ControlChrome>((FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(index), "Chrome");

    private static Color StripeColor()
        => ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_List_Background_Alternate"));

    private static Color StripeOrDefault(Brush? brush)
        => brush is SolidColorBrush solid ? solid.Color : Colors.Transparent;
}
