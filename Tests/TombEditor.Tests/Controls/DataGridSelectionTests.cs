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

    private sealed class Selection
    {
        public IList? Rows { get; set; }
    }
}
