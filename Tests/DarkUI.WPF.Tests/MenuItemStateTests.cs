using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill and the outline of the MenuItem templates (rework plan, "R6 template pattern"): the menu bar items take the menu bar hover
/// token, the items of a menu take the menu hover token, a checked item fills its box, and the outline follows the outline tokens. An open submenu
/// cannot be forced without a window, so the open header trigger is covered by the pressed pixels of the Menu golden only.
/// </summary>
[TestClass]
public class MenuItemStateTests
{
    [TestMethod]
    public void AMenuBarHeader_FillsWithTheMenuBarHover_WhenHighlighted()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (MenuItem item, ControlChrome chrome) = BuildMenuBar();

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(item, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)chrome.OverlayBrush!).Color);
        });
    }

    [TestMethod]
    public void AMenuItem_FillsWithTheMenuHover_AndItsCheckBoxWithTheCheckedOverlay()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var menu = new ContextMenu();
            var item = new MenuItem { Header = ElementKit.CreateContent(ContentKind.Rectangle), IsCheckable = true, IsChecked = true };

            menu.Items.Add(item);
            menu.BeginInit();
            menu.EndInit();

            var size = new Size(160, 80);

            menu.Measure(size);
            menu.Arrange(new Rect(size));
            menu.UpdateLayout();

            var chrome = (ControlChrome)ElementKit.FindPart(item, "Chrome")!;
            var checkBox = (ControlChrome)ElementKit.FindPart(item, "checkBorder")!;

            Assert.IsNull(chrome.OverlayBrush, "at rest");
            Assert.AreEqual(Color.FromArgb(0x40, 0x4B, 0x6E, 0xAF), ((SolidColorBrush)checkBox.OverlayBrush!).Color, "checked box");

            ElementKit.ForceState(item, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)chrome.OverlayBrush!).Color, "highlighted");
        });
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AHighlightedMenuItem_DrawsItsTextWithTheMenuSelectionForeground_OnEveryTheme_WithReadableContrast(bool submenuHeader)
    {
        // Review 3, S3: the text of a highlighted item took the implicit TextBlock colour, so Light drew #3B3B3B on the blue hover fill (1.8:1).
        // The row now takes Color_Menu_Text_Highlight (menu.selectionForeground), which is the pair of the menu hover fill on every theme.
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var menu = new ContextMenu();
                var item = new MenuItem { Header = "Item" };

                if (submenuHeader)
                    item.Items.Add(new MenuItem { Header = "Child" });

                menu.Items.Add(item);
                menu.BeginInit();
                menu.EndInit();

                var size = new Size(160, 80);

                menu.Measure(size);
                menu.Arrange(new Rect(size));
                menu.UpdateLayout();

                var text = ElementKit.FindFirst<TextBlock>(item, static block => block.Text == "Item");

                Assert.IsNotNull(text, $"{theme}: the header text was not found.");

                ElementKit.ForceState(item, PrimitiveState.Hover);
                ElementKit.Settle();

                Color expected = ((SolidColorBrush)Application.Current.Resources["Brush_Menu_Text_Highlight"]).Color;
                Color foreground = ((SolidColorBrush)text.Foreground).Color;
                Color overlay = ((SolidColorBrush)Application.Current.Resources["Brush_Menu_Overlay_Hover"]).Color;
                Color background = ((SolidColorBrush)Application.Current.Resources["Brush_Background"]).Color;

                Assert.AreEqual(expected, foreground, $"{theme}: the text of a highlighted item.");

                Color face = Over(overlay, background);
                double ratio = Contrast(foreground, face);

                Assert.IsTrue(ratio >= 4.5, $"{theme}: {foreground} on the hover fill {face} is {ratio:0.00}:1.");
            });
        }
    }

    [TestMethod]
    public void TheOutline_FollowsTheOutlineTokens_OfAMenuBarHeader()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;
            string[] keys = ["Brush_Outline_Hover"];

            resources[keys[0]] = new SolidColorBrush(Colors.Yellow);

            try
            {
                (MenuItem item, ControlChrome chrome) = BuildMenuBar();

                Assert.IsNull(chrome.OutlineBrush, "at rest");

                ElementKit.ForceState(item, PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Yellow, ((SolidColorBrush)chrome.OutlineBrush!).Color, "highlighted");
            }
            finally
            {
                foreach (string key in keys)
                    resources.Remove(key);
            }
        });
    }

    private static Color Over(Color top, Color below)
    {
        double alpha = top.A / 255.0;

        return Color.FromRgb(
            (byte)Math.Round((top.R * alpha) + (below.R * (1.0 - alpha))),
            (byte)Math.Round((top.G * alpha) + (below.G * (1.0 - alpha))),
            (byte)Math.Round((top.B * alpha) + (below.B * (1.0 - alpha))));
    }

    // The WCAG 2 contrast ratio of two opaque colours.
    private static double Contrast(Color first, Color second)
    {
        double a = Luminance(first);
        double b = Luminance(second);

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
    {
        static double Channel(byte value)
        {
            double normalized = value / 255.0;

            return normalized <= 0.03928 ? normalized / 12.92 : Math.Pow((normalized + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }

    private static (MenuItem Item, ControlChrome Chrome) BuildMenuBar()
    {
        var bar = new Menu { Width = 160, Height = 30 };
        var head = new MenuItem { Header = ElementKit.CreateContent(ContentKind.Rectangle) };

        head.Items.Add(new MenuItem { Header = ElementKit.CreateContent(ContentKind.Rectangle) });
        bar.Items.Add(head);

        var size = new Size(bar.Width, bar.Height);

        bar.Measure(size);
        bar.Arrange(new Rect(size));
        bar.UpdateLayout();
        ElementKit.Settle();

        return (head, (ControlChrome)ElementKit.FindPart(head, "Chrome")!);
    }
}
