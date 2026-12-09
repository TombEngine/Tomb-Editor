using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The selected item of an open combo box (F104): its text takes the selection text color, which each theme pairs with the selection fill, so it reads on every theme.
/// Classic fills a selection with black, which left black text on black.
/// </summary>
[TestClass]
public class ComboBoxItemSelectionTests
{
    [TestMethod]
    public void TheTextOfTheSelectedItem_TakesTheSelectionTextColor_AndReadsOnItsFill_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                ComboBoxItem item = Show(new ComboBoxItem { Content = "Smooth in the script editor", IsSelected = true });
                var text = ElementKit.FindRequired<TextBlock>(item);
                var border = (Border)ElementKit.FindRequiredPart(item, "border");

                Color expected = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection_Text"));
                Color foreground = ElementKit.ColorOf(text.Foreground);
                Color fill = ElementKit.ColorOf(border.Background);

                Assert.AreEqual(expected, foreground, theme + " text");
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection")), fill, theme + " fill");

                double ratio = WcagContrast.Ratio(foreground, fill);

                if (ratio < 4.5)
                    low.Add($"{theme}: {ratio.ToString("0.00", CultureInfo.InvariantCulture)}");
            });
        }

        Assert.AreEqual(0, low.Count, string.Join(", ", low));
    }

    [TestMethod]
    public void TheTextOfAnItemThatIsNotSelected_KeepsTheTextColor_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                ComboBoxItem item = Show(new ComboBoxItem { Content = "Aliased" });
                var text = ElementKit.FindRequired<TextBlock>(item);
                Color expected = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text"));

                Assert.AreEqual(expected, ElementKit.ColorOf(text.Foreground), theme.ToString());
            });
        }
    }

    private static ComboBoxItem Show(ComboBoxItem item, double width = 240, double height = 24)
    {
        var host = new Border { Width = width, Height = height, Child = item };

        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();

        return item;
    }
}
