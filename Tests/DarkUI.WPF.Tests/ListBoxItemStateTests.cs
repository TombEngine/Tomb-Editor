using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill and the outline of the ListBoxItem template (rework plan, "R6 template pattern"): the hover fill is new, and it is
/// suppressed on a selected item (review 1, S7); the outline is transparent until a theme defines the outline tokens, and the keyboard
/// focused item takes the list focus outline (review 2, S2).
/// </summary>
[TestClass]
public class ListBoxItemStateTests
{
    [TestMethod]
    public void Hover_ShowsTheStateFill_OnAnUnselectedItem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ListBoxItem item, ControlChrome chrome) = Build(selected: false);

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(item, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)chrome.OverlayBrush!).Color);
        });
    }

    [TestMethod]
    public void Hover_IsSuppressed_OnASelectedItem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ListBoxItem item, ControlChrome chrome) = Build(selected: true);

            ElementKit.ForceState(item, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.IsNull(chrome.OverlayBrush);
        });
    }

    [TestMethod]
    public void Outline_FollowsTheOutlineTokens_WhenTheThemeDefinesThem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;
            string[] keys = ["Brush_Outline_Hover", "Brush_Outline_Focus", "Brush_Outline_Active"];

            resources[keys[0]] = new SolidColorBrush(Colors.Yellow);
            resources[keys[1]] = new SolidColorBrush(Colors.Cyan);
            resources[keys[2]] = new SolidColorBrush(Colors.Orange);

            try
            {
                (ListBoxItem item, ControlChrome chrome) = Build(selected: false);

                Assert.IsNull(chrome.OutlineBrush, "at rest");

                ElementKit.ForceState(item, PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Yellow, ((SolidColorBrush)chrome.OutlineBrush!).Color, "hovered");

                ElementKit.ForceState(item, PrimitiveState.Focused);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Cyan, ((SolidColorBrush)chrome.OutlineBrush!).Color, "keyboard focused wins over hovered");

                item.IsSelected = true;
                ElementKit.Settle();

                Assert.AreEqual(Colors.Orange, ((SolidColorBrush)chrome.OutlineBrush!).Color, "selected wins over focused");
            }
            finally
            {
                foreach (string key in keys)
                    resources.Remove(key);
            }
        });
    }

    [TestMethod]
    public void Outline_IsTransparentOnTheBuiltInThemes()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                (ListBoxItem item, ControlChrome chrome) = Build(selected: true);

                ElementKit.ForceState(item, PrimitiveState.Hover);
                ElementKit.ForceState(item, PrimitiveState.Focused);
                ElementKit.Settle();

                Assert.AreEqual(0, ((SolidColorBrush)chrome.OutlineBrush!).Color.A, theme.ToString());
            });
        }
    }

    private static (ListBoxItem Item, ControlChrome Chrome) Build(bool selected)
    {
        var list = new ListBox { Width = 120, Height = 60 };
        var first = new ListBoxItem { Content = ElementKit.CreateContent(ContentKind.Rectangle) };

        list.Items.Add(first);
        list.Items.Add(new ListBoxItem { Content = ElementKit.CreateContent(ContentKind.Rectangle) });

        if (selected)
            first.IsSelected = true;

        var size = new Size(list.Width, list.Height);

        list.Measure(size);
        list.Arrange(new Rect(size));
        list.UpdateLayout();
        ElementKit.Settle();

        ListBoxItem item = ElementKit.FindFirst<ListBoxItem>(list)!;

        return (item, (ControlChrome)ElementKit.FindPart(item, "Chrome")!);
    }
}
