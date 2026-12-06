using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <see cref="Badge"/> (R8 plan, C5): the count badge is a pill in the badge colours, the chip (<c>ChipBadge</c>) is a framed label with a small radius, and the text of both takes the
/// foreground of the badge.
/// </summary>
[TestClass]
public class BadgeTests
{
    [TestMethod]
    public void TheCountBadge_IsAPillInTheBadgeColours_WithTheCaptionFont()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Badge badge = Show(new Badge { Content = "12" });
                ControlChrome chrome = ElementKit.FindRequired<ControlChrome>(badge);

                Assert.AreEqual(new CornerRadius(8), chrome.CornerRadius, theme.ToString());
                Assert.AreEqual(new Thickness(6, 0, 6, 0), chrome.Padding, theme.ToString());
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Badge_Background")), ElementKit.ColorOf(chrome.Background), theme + " face");
                Assert.AreEqual(11.0, badge.FontSize, theme.ToString());
                Assert.AreEqual(new Thickness(0), chrome.BorderThickness, theme.ToString());
                Assert.IsFalse(badge.Focusable);
            });
        }
    }

    [TestMethod]
    public void TheText_TakesTheBadgeForeground_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Badge badge = Show(new Badge { Content = "12" });
                var text = ElementKit.FindRequired<TextBlock>(badge);
                Color expected = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Badge_Text"));

                Assert.AreEqual(expected, ElementKit.ColorOf(badge.Foreground), theme + " badge");
                Assert.AreEqual(expected, ElementKit.ColorOf(text.Foreground), theme + " text");
            });
        }
    }

    [TestMethod]
    public void TheTextOfABadgeAndOfAChip_TakesTheFontSizeOfTheBadge_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                // The implicit text style sets 11, and a style value beats an inherited size: the badge hands its own size to the text of its content.
                Badge count = Show(new Badge { Content = "12", FontSize = 10.0 });
                Badge chip = Show(new Badge { Style = ElementKit.FindStyle("ChipBadge"), Content = "backup", FontSize = 10.0 });

                Assert.AreEqual(10.0, ElementKit.FindRequired<TextBlock>(count).FontSize, theme + " count");
                Assert.AreEqual(10.0, ElementKit.FindRequired<TextBlock>(chip).FontSize, theme + " chip");

                // The size of a style on the badge works the way the chips of the shell set it.
                Badge styled = Show(new Badge { Style = ElementKit.FindStyle("ChipBadge"), Content = "1.2", FontSize = (double)Application.Current.FindResource("Metric_SmallFontSize") });

                Assert.AreEqual(10.0, ElementKit.FindRequired<TextBlock>(styled).FontSize, theme + " small chip");
            });
        }
    }
    [TestMethod]
    public void TheChip_HasNoFace_AFrameAndASmallRadius()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Badge chip = Show(new Badge { Style = ElementKit.FindStyle("ChipBadge"), Content = "backup" });
                ControlChrome chrome = ElementKit.FindRequired<ControlChrome>(chip);
                var text = ElementKit.FindRequired<TextBlock>(chip);

                Assert.AreEqual(new CornerRadius(3), chrome.CornerRadius, theme.ToString());
                Assert.AreEqual(new Thickness(5, 0, 5, 0), chrome.Padding, theme.ToString());
                Assert.AreEqual(new Thickness(1), chrome.BorderThickness, theme.ToString());
                Assert.AreEqual(0, ElementKit.ColorOf(chrome.Background).A, theme + " no face");
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Border")), ElementKit.ColorOf(chrome.BorderBrush), theme + " frame");
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text")), ElementKit.ColorOf(text.Foreground), theme + " text");
            });
        }
    }

    [TestMethod]
    public void TheBadgeText_ReachesFourPointFiveToOne_OnTheBadgeFace_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color text = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Badge_Text"));
                Color face = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Badge_Background"));
                double ratio = WcagContrast.Ratio(text, face);

                if (ratio < 4.5)
                    low.Add($"{theme}: {ratio.ToString("0.00", CultureInfo.InvariantCulture)}");
            });
        }

        Assert.AreEqual(0, low.Count, string.Join(", ", low));
    }

    [TestMethod]
    public void TheBadgeAndTheChip_SitAtTheLeftAndCentreOfTheirSlot_SoTheyDoNotStretch()
    {
        DarkUiTestHost.Run(() =>
        {
            Badge badge = Show(new Badge { Content = "12" }, 200, 60);

            Assert.IsTrue(badge.ActualWidth < 60, "A badge fits its content, it does not fill the slot.");
            Assert.AreEqual(HorizontalAlignment.Left, badge.HorizontalAlignment);
            Assert.AreEqual(VerticalAlignment.Center, badge.VerticalAlignment);
        });
    }

    [TestMethod]
    public void TheCornerRadiusMetrics_OfTheBadgeTheChipAndTheTile_HaveTheirValues()
    {
        DarkUiTestHost.Run(() =>
        {
            Assert.AreEqual(new CornerRadius(8), (CornerRadius)Application.Current.FindResource("Metric_CornerRadius_Badge"));
            Assert.AreEqual(new CornerRadius(3), (CornerRadius)Application.Current.FindResource("Metric_CornerRadius_Chip"));
            Assert.AreEqual(new CornerRadius(3), (CornerRadius)Application.Current.FindResource("Metric_CornerRadius_Tile"));
        });
    }

    private static Badge Show(Badge badge, double width = 120, double height = 40)
    {
        badge.BeginInit();
        badge.EndInit();

        var host = new Border { Width = width, Height = height, Child = badge };

        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();

        return badge;
    }
}
