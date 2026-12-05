using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill and the outline of the DataGridRow template (rework plan, "R6 template pattern"): the hover fill is the list overlay, it is
/// suppressed on a selected row (review 1, S7), and the outline follows the outline tokens.
/// </summary>
[TestClass]
public class DataGridRowStateTests
{
    private sealed record Item(string First);

    [TestMethod]
    public void Hover_ShowsTheListOverlay_OnAnUnselectedRow_AndNotOnASelectedOne()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (DataGridRow[] rows, ControlChrome[] chromes) = Build();

            Assert.IsNull(chromes[1].OverlayBrush, "at rest");

            ElementKit.ForceState(rows[1], PrimitiveState.Hover);
            ElementKit.ForceState(rows[0], PrimitiveState.Hover);
            rows[0].IsSelected = true;
            ElementKit.Settle();

            Assert.AreEqual(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), ((SolidColorBrush)chromes[1].OverlayBrush!).Color, "unselected");
            Assert.IsNull(chromes[0].OverlayBrush, "selected");
        });
    }

    [TestMethod]
    public void Outline_FollowsTheOutlineTokens_WhenTheThemeDefinesThem()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;
            string[] keys = ["Brush_Outline_Hover", "Brush_Outline_Active"];

            resources[keys[0]] = new SolidColorBrush(Colors.Yellow);
            resources[keys[1]] = new SolidColorBrush(Colors.Orange);

            try
            {
                (DataGridRow[] rows, ControlChrome[] chromes) = Build();

                Assert.IsNull(chromes[1].OutlineBrush, "at rest");

                ElementKit.ForceState(rows[1], PrimitiveState.Hover);
                rows[0].IsSelected = true;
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

    private static (DataGridRow[] Rows, ControlChrome[] Chromes) Build()
    {
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, Width = 120, Height = 100 };

        grid.Columns.Add(new DataGridTextColumn { Header = string.Empty, Binding = new Binding(nameof(Item.First)), Width = 50 });
        grid.ItemsSource = new[] { new Item("a"), new Item("b"), new Item("c") };

        grid.BeginInit();
        grid.EndInit();

        var size = new Size(grid.Width, grid.Height);

        grid.Measure(size);
        grid.Arrange(new Rect(size));
        grid.UpdateLayout();
        ElementKit.Settle();

        DataGridRow[] rows = [.. ElementKit.Descendants(grid).OfType<DataGridRow>()];

        return (rows, [.. rows.Select(static row => (ControlChrome)ElementKit.FindPart(row, "Chrome")!)]);
    }
}
