using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using TestSupport;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The text of a selected row of the list families (review 3, S3, second half): <c>ListBoxItem</c>, <c>TreeViewItem</c> and <c>DataGridRow</c> draw it
/// with <c>Brush_Selection_Text</c> while the selection is active and with <c>Brush_Text</c> while it is not, on every built-in theme. Classic has a
/// black selection and a black text colour, so the row used to show black on black.
/// </summary>
[TestClass]
public class SelectedTextColourTests
{
    private const string Sample = "Ag";

    public enum ListFamily
    {
        ListBox,
        TreeView,
        DataGrid
    }

    private sealed record Item(string First);

    [DataTestMethod]
    [DataRow(ListFamily.ListBox)]
    [DataRow(ListFamily.TreeView)]
    [DataRow(ListFamily.DataGrid)]
    public void ASelectedRow_DrawsItsTextWithTheSelectionTextWhileActive_AndWithTheTextColourWhileInactive(ListFamily family)
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color text = Read("Brush_Text");
                Color selectionText = Read("Brush_Selection_Text");

                (TextBlock selected, TextBlock other) = Build(family, active: true);

                Assert.AreEqual(selectionText, ((SolidColorBrush)selected.Foreground).Color, $"{theme} {family}: the text of the active selected row.");
                Assert.AreEqual(text, ((SolidColorBrush)other.Foreground).Color, $"{theme} {family}: the text of a row that is not selected.");

                (selected, other) = Build(family, active: false);

                Assert.AreEqual(text, ((SolidColorBrush)selected.Foreground).Color, $"{theme} {family}: the text of the inactive selected row.");
                Assert.AreEqual(text, ((SolidColorBrush)other.Foreground).Color, $"{theme} {family}: the text of a row that is not selected, selection inactive.");
            });
        }
    }

    [TestMethod]
    public void TheSelectionText_IsReadableOnTheSelection_OnEveryBuiltInTheme()
    {
        // The pairs that a selected row draws: the selection text on the selection while active, the text colour on the inactive selection.
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color selection = Read("Brush_Selection");
                Color selectionText = Read("Brush_Selection_Text");
                Color inactive = Read("Brush_Selection_Inactive");
                Color text = Read("Brush_Text");

                double active = WcagContrast.Ratio(selectionText, selection);
                double lostFocus = WcagContrast.Ratio(text, inactive);

                ContrastReport.Record(nameof(SelectedTextColourTests), "Selection text on selection", theme.ToString(), $"{selectionText} on {selection}", active, ContrastReport.BodyText);
                ContrastReport.Record(nameof(SelectedTextColourTests), "Text on inactive selection", theme.ToString(), $"{text} on {inactive}", lostFocus, ContrastReport.BodyText);

                Assert.IsTrue(active >= ContrastReport.BodyText, $"{theme}: {selectionText} on the selection {selection} is {active:0.00}:1.");
                Assert.IsTrue(lostFocus >= ContrastReport.BodyText, $"{theme}: {text} on the inactive selection {inactive} is {lostFocus:0.00}:1.");
            });
        }
    }

    private static Color Read(string key)
        => ((SolidColorBrush)Application.Current.FindResource(key)).Color;

    private static (TextBlock Selected, TextBlock Other) Build(ListFamily family, bool active)
        => family switch
        {
            ListFamily.ListBox => BuildListBox(active),
            ListFamily.TreeView => BuildTreeView(active),
            _ => BuildDataGrid(active)
        };

    private static (TextBlock Selected, TextBlock Other) BuildListBox(bool active)
    {
        var list = new ListBox { Width = 120, Height = 80 };

        var first = new ListBoxItem { Content = Sample };
        var second = new ListBoxItem { Content = Sample };

        list.Items.Add(first);
        list.Items.Add(second);
        first.IsSelected = true;

        if (active)
            ElementKit.ForceSelectionActive(list);

        Layout(list);

        return (FindText(first), FindText(second));
    }

    private static (TextBlock Selected, TextBlock Other) BuildTreeView(bool active)
    {
        var tree = new AlternatingTreeView { Width = 120, Height = 80, Style = ElementKit.FindStyle(typeof(TreeView)) };
        var parent = new AlternatingTreeViewItem { Header = Sample, IsExpanded = true };
        var child = new AlternatingTreeViewItem { Header = Sample };

        parent.Items.Add(child);
        tree.Items.Add(parent);
        parent.IsSelected = true;

        if (active)
            ElementKit.ForceSelectionActive(tree);

        Layout(tree);

        // The child row is inside the parent item, so its text must not take the foreground of the selected parent.
        return (FindText(ElementKit.FindRequiredPart(parent, "PART_Header")), FindText(child));
    }

    private static (TextBlock Selected, TextBlock Other) BuildDataGrid(bool active)
    {
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, Width = 120, Height = 100 };

        grid.Columns.Add(new DataGridTextColumn { Header = string.Empty, Binding = new Binding(nameof(Item.First)), Width = 50 });
        grid.ItemsSource = new[] { new Item(Sample), new Item(Sample) };

        grid.BeginInit();
        grid.EndInit();
        Layout(grid);

        DataGridRow[] rows = [.. ElementKit.Descendants(grid).OfType<DataGridRow>()];

        rows[0].IsSelected = true;

        if (active)
            ElementKit.ForceSelectionActive(grid);

        ElementKit.Settle();

        return (FindText(rows[0]), FindText(rows[1]));
    }

    private static TextBlock FindText(DependencyObject root)
        => ElementKit.FindRequired<TextBlock>(root, static block => string.Equals(block.Text, Sample, StringComparison.Ordinal));

    private static void Layout(FrameworkElement element)
    {
        var size = new Size(element.Width, element.Height);

        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        ElementKit.Settle();
    }
}
