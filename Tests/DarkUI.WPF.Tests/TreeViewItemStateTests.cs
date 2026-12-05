using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill and the outline of the TreeViewItem template (rework plan, "R6 template pattern"): the hover is read from the row itself, because the
/// hover of the item is also true over its child rows; it is suppressed on a selected row (review 1, S7); the outline follows the outline tokens.
/// </summary>
[TestClass]
public class TreeViewItemStateTests
{
    [TestMethod]
    public void Hover_ShowsTheStateFill_OnAnUnselectedRow()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (_, ControlChrome chrome) = Build(selected: false);

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(chrome, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)chrome.OverlayBrush!).Color);
        });
    }

    [TestMethod]
    public void Hover_IsSuppressed_OnASelectedRow()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (_, ControlChrome chrome) = Build(selected: true);

            ElementKit.ForceState(chrome, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.IsNull(chrome.OverlayBrush);
        });
    }

    [TestMethod]
    public void HoveringAChildRow_DoesNotFillTheParentRow()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (TreeViewItem item, ControlChrome chrome) = Build(selected: false);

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
                (TreeViewItem item, ControlChrome chrome) = Build(selected: false);

                Assert.IsNull(chrome.OutlineBrush, "at rest");

                ElementKit.ForceState(chrome, PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Yellow, ((SolidColorBrush)chrome.OutlineBrush!).Color, "hovered");

                // A focused tree item selects itself, so the selection is taken back to isolate the focus outline.
                ElementKit.ForceState(item, PrimitiveState.Focused);
                item.IsSelected = false;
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

    private static (TreeViewItem Item, ControlChrome Chrome) Build(bool selected)
    {
        var tree = new AlternatingTreeView { Width = 120, Height = 80, Style = ElementKit.FindStyle(typeof(TreeView)) };
        var first = new AlternatingTreeViewItem { Header = ElementKit.CreateContent(ContentKind.Rectangle), IsExpanded = true };

        first.Items.Add(new AlternatingTreeViewItem { Header = ElementKit.CreateContent(ContentKind.Rectangle) });
        tree.Items.Add(first);

        if (selected)
            first.IsSelected = true;

        var size = new Size(tree.Width, tree.Height);

        tree.Measure(size);
        tree.Arrange(new Rect(size));
        tree.UpdateLayout();
        ElementKit.Settle();

        return (first, (ControlChrome)ElementKit.FindPart(first, "Chrome")!);
    }
}
