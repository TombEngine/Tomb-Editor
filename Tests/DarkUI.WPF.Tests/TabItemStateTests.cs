using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill and the outline of the tab item templates (rework plan, "R6 template pattern"): the hover fill is the tab family overlay, it is
/// suppressed on the selected tab (review 1, S7), and the outline follows the outline tokens.
/// </summary>
[TestClass]
public class TabItemStateTests
{
    [DataTestMethod]
    [DataRow(null)]
    [DataRow("SidebarTabControlStyle")]
    public void Hover_ShowsTheTabOverlay_OnAnUnselectedTab_AndNotOnTheSelectedOne(string? styleKey)
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ControlChrome[] chromes = Build(styleKey);

            Assert.IsNull(chromes[1].OverlayBrush, "at rest");

            ElementKit.ForceState(Item(chromes[1]), PrimitiveState.Hover);
            ElementKit.ForceState(Item(chromes[0]), PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromRgb(0x39, 0x3C, 0x3E), ((SolidColorBrush)chromes[1].OverlayBrush!).Color, "unselected");
            Assert.IsNull(chromes[0].OverlayBrush, "selected");
        });
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("SidebarTabControlStyle")]
    [DataRow("EmbeddedTabControlStyle")]
    public void Outline_FollowsTheOutlineTokens_WhenTheThemeDefinesThem(string? styleKey)
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;
            string[] keys = ["Brush_Outline_Hover", "Brush_Outline_Active"];

            resources[keys[0]] = new SolidColorBrush(Colors.Yellow);
            resources[keys[1]] = new SolidColorBrush(Colors.Orange);

            try
            {
                ControlChrome[] chromes = Build(styleKey);

                Assert.IsNull(chromes[1].OutlineBrush, "at rest");

                ElementKit.ForceState(Item(chromes[1]), PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Yellow, ((SolidColorBrush)chromes[1].OutlineBrush!).Color, "hovered");
                Assert.AreEqual(Colors.Orange, ((SolidColorBrush)chromes[0].OutlineBrush!).Color, "selected");
            }
            finally
            {
                foreach (string key in keys)
                    resources.Remove(key);
            }
        });
    }

    [TestMethod]
    public void TheEmbeddedTab_HasNoHoverFill_BecauseItWouldCutTheRuleOfTheStrip()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ControlChrome[] chromes = Build("EmbeddedTabControlStyle");

            ElementKit.ForceState(Item(chromes[1]), PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.IsNull(chromes[1].OverlayBrush);
        });
    }

    private static TabItem Item(ControlChrome chrome)
        => (TabItem)chrome.TemplatedParent;

    private static ControlChrome[] Build(string? styleKey)
    {
        var tab = new TabControl { Width = 160, Height = 80 };

        if (styleKey is not null)
            tab.Style = ElementKit.FindStyle(styleKey);

        for (int i = 0; i < 3; i++)
            tab.Items.Add(new TabItem { Header = ElementKit.CreateContent(ContentKind.Rectangle), Content = ElementKit.CreateContent(ContentKind.Rectangle) });

        tab.SelectedIndex = 0;

        var size = new Size(tab.Width, tab.Height);

        tab.Measure(size);
        tab.Arrange(new Rect(size));
        tab.UpdateLayout();
        ElementKit.Settle();

        return [.. tab.Items.Cast<TabItem>().Select(static item => (ControlChrome)ElementKit.FindPart(item, "Chrome")!)];
    }
}
