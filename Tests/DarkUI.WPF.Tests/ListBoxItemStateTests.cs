using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state layer and the outline slot of the ListBoxItem template (rework plan, "R6 template pattern"): the hover tint is new, and it is
/// suppressed on a selected item (review 1, S7); the outline is transparent until a theme defines the outline tokens.
/// </summary>
[TestClass]
public class ListBoxItemStateTests
{
    [TestMethod]
    public void Hover_ShowsTheStateLayer_OnAnUnselectedItem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ListBoxItem item, FrameworkElement layer) = Build(selected: false);

            Assert.AreEqual(0.0, layer.Opacity, "at rest");

            ElementKit.ForceState(item, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(1.0, layer.Opacity, "hovered");
            Assert.AreEqual(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)((Border)layer).Background).Color);
        });
    }

    [TestMethod]
    public void Hover_IsSuppressed_OnASelectedItem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ListBoxItem item, FrameworkElement layer) = Build(selected: true);

            ElementKit.ForceState(item, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(0.0, layer.Opacity);
        });
    }

    [TestMethod]
    public void Outline_FollowsTheOutlineTokens_WhenTheThemeDefinesThem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var hover = new SolidColorBrush(Colors.Yellow);
            var active = new SolidColorBrush(Colors.Orange);
            var resources = Application.Current.Resources;

            resources["Brush_Outline_Hover"] = hover;
            resources["Brush_Outline_Active"] = active;

            try
            {
                (ListBoxItem item, FrameworkElement _) = Build(selected: false);
                var outline = (Border)ElementKit.FindPart(item, "Outline")!;

                Assert.AreEqual(Colors.Transparent, ((SolidColorBrush)outline.BorderBrush).Color, "at rest");

                ElementKit.ForceState(item, PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Yellow, ((SolidColorBrush)outline.BorderBrush).Color, "hovered");

                item.IsSelected = true;
                ElementKit.Settle();

                Assert.AreEqual(Colors.Orange, ((SolidColorBrush)outline.BorderBrush).Color, "selected wins over hovered");
            }
            finally
            {
                resources.Remove("Brush_Outline_Hover");
                resources.Remove("Brush_Outline_Active");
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
                (ListBoxItem item, FrameworkElement _) = Build(selected: true);
                var outline = (Border)ElementKit.FindPart(item, "Outline")!;

                Assert.AreEqual(0, ((SolidColorBrush)outline.BorderBrush).Color.A, theme.ToString());
            });
        }
    }

    private static (ListBoxItem Item, FrameworkElement Layer) Build(bool selected)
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

        return (item, ElementKit.FindPart(item, "StateLayer")!);
    }
}
