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
