using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A grouped drop-down list scrolls by pixel, as the list box does, so that one wheel notch does not move a whole group (round 3, F42).
/// </summary>
[TestClass]
public class GroupedComboBoxScrollTests
{
    private sealed record Item(string First);

    [TestMethod]
    public void AGroupedComboBox_ScrollsByPixel_AndAPlainOneByItem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ComboBox plain = new() { ItemsSource = new[] { "a", "b" } };
            Item[] items = [new Item("a"), new Item("b")];
            ComboBox grouped = new() { ItemsSource = items };

            grouped.GroupStyle.Add(new GroupStyle());

            CollectionViewSource.GetDefaultView(items).GroupDescriptions.Add(new PropertyGroupDescription(nameof(Item.First)));
            var panel = new StackPanel();

            panel.Children.Add(plain);
            panel.Children.Add(grouped);

            var window = new Window
            {
                Content = panel,
                Width = 200,
                Height = 200,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            try
            {
                // The groups reach the list only when the drop-down is built, so the drop-down is opened.
                window.Show();
                plain.IsDropDownOpen = true;
                grouped.IsDropDownOpen = true;
                ElementKit.Settle();

                Assert.IsTrue(grouped.IsGrouping, "the groups are in");
                Assert.IsTrue(ScrollViewer.GetCanContentScroll(plain), "plain");
                Assert.IsFalse(ScrollViewer.GetCanContentScroll(grouped), "grouped");

                // The scroll viewer inside the drop-down list is the one that scrolls: it takes the setting of the combo box.
                Assert.IsTrue(PopupViewer(plain).CanContentScroll, "the list of a plain combo box scrolls by item");
                Assert.IsFalse(PopupViewer(grouped).CanContentScroll, "the list of a grouped combo box scrolls by pixel");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static ScrollViewer PopupViewer(ComboBox box)
    {
        var popup = ElementKit.FindRequired<System.Windows.Controls.Primitives.Popup>(box);

        return ElementKit.FindRequired<ScrollViewer>(popup.Child);
    }
}
