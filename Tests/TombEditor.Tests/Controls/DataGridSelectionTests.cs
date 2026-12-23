using System.Collections;
using System.Windows.Controls;
using System.Windows.Data;
using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombLib.WPF;

namespace TombEditor.Tests.Controls;

/// <summary>The view model of a grid gets every selected row.</summary>
[TestClass]
[DoNotParallelize]
public class DataGridSelectionTests
{
    [TestMethod]
    [DataRow(BindingMode.Default)]
    [DataRow(BindingMode.TwoWay)]
    [DataRow(BindingMode.OneWayToSource)]
    public void EverySelectedRowReachesTheViewModel(BindingMode mode)
        => StaUiThread.Run(() =>
        {
            var source = new Selection();
            var grid = new DataGrid { ItemsSource = new[] { "A", "B", "C" }, AutoGenerateColumns = false };

            BindingOperations.SetBinding(grid, DataGridSelection.SelectedItemsListProperty, new Binding(nameof(Selection.Rows)) { Mode = mode });

            using (new ShownView(grid, source))
            {
                _ = grid.SelectedItems.Add("A");
                _ = grid.SelectedItems.Add("C");
                ShownView.Pump();

                CollectionAssert.AreEqual(new[] { "A", "C" }, source.Rows);

                grid.UnselectAll();

                Assert.AreEqual(0, source.Rows?.Count);
            }
        });

    [TestMethod]
    public void AFurtherSelectedRowLeavesTheListWhereItIs()
        => StaUiThread.Run(() =>
        {
            string[] rows = [.. Enumerable.Range(0, 100).Select(static index => "Row " + index)];
            var grid = new DataGrid { ItemsSource = rows, AutoGenerateColumns = false };

            grid.Columns.Add(new DataGridTextColumn { Binding = new Binding() });
            DataGridSelection.SetIsKeptInView(grid, true);

            using (new ShownView(grid, height: 200.0))
            {
                ScrollViewer scroller = ShownView.Find<ScrollViewer>(grid).First();

                grid.SelectedItem = rows[90];
                ShownView.Pump();
                Assert.IsTrue(scroller.VerticalOffset > 50.0, "A single row comes into view.");

                scroller.ScrollToTop();
                ShownView.Pump();
                _ = grid.SelectedItems.Add(rows[1]);
                ShownView.Pump();
                Assert.AreEqual(0.0, scroller.VerticalOffset);
            }
        });

    private sealed class Selection
    {
        public IList? Rows { get; set; }
    }
}
