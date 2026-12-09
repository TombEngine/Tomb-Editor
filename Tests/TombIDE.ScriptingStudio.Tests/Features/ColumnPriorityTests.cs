using DarkUI.WPF.Extensions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Tests.Infrastructure;

namespace TombIDE.ScriptingStudio.Tests.Features;

/// <summary>
/// The rule that hides the low-priority columns of a grid when its width does not fit them (plan T18, phase 7): the order, the identity that stays, and the margin that
/// keeps a grid near a threshold from flickering.
/// </summary>
[TestClass]
public class ColumnPriorityTests
{
	[TestMethod]
	public void TheFitter_KeepsTheLowestPrioritiesFirst_NeverHidesTheIdentity_AndHasAHysteresis()
	{
		int[] priorities = [0, 1, 2];
		double[] widths = [180.0, 100.0, 100.0];

		CollectionAssert.AreEqual(new[] { true, true, true }, ColumnPriorityFitter.Fit(priorities, widths, 900.0).ToArray());
		CollectionAssert.AreEqual(new[] { true, true, false }, ColumnPriorityFitter.Fit(priorities, widths, 300.0).ToArray(), "The highest priority number goes first.");
		CollectionAssert.AreEqual(new[] { true, false, false }, ColumnPriorityFitter.Fit(priorities, widths, 10.0).ToArray(), "The identity stays at any width.");

		// Near the threshold (280 for two columns) the decision does not flicker: a column goes at once, but comes back only with the margin.
		bool[] state = [.. ColumnPriorityFitter.Fit(priorities, widths, 290.0)];

		CollectionAssert.AreEqual(new[] { true, true, false }, state);

		var seen = new List<string>();

		foreach (double available in new[] { 279.0, 285.0, 279.0, 290.0, 279.0, 310.0, 285.0, 279.0 })
		{
			state = [.. ColumnPriorityFitter.Fit(priorities, widths, available, state)];

			seen.Add(string.Concat(state.Select(static visible => visible ? '1' : '0')));
		}

		// 279 hides the second column; 285 and 290 are inside the margin and do not bring it back; 310 does (the margin is 24); then it goes again only below the threshold.
		CollectionAssert.AreEqual(new[] { "100", "100", "100", "100", "100", "110", "110", "100" }, seen);
	}

	private sealed record Item(string Name, string Hex, string Sounds);

	private static DataGrid CreateGrid()
	{
		var grid = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, ItemsSource = new[] { new Item("MACRO", "$0001", "1, 2, 3") } };

		DataGridColumnPriority.SetIsEnabled(grid, true);

		(string Header, string Path, int Priority)[] columns = [("Macro", nameof(Item.Name), 0), ("Hexadecimal Value", nameof(Item.Hex), 1), ("Sounds", nameof(Item.Sounds), 2)];

		foreach ((string header, string path, int priority) in columns)
		{
			var column = new DataGridTextColumn { Header = header, Binding = new Binding(path) };

			DataGridColumnPriority.SetPriority(column, priority);
			DataGridColumnPriority.SetPreferredWidth(column, 150.0);
			grid.Columns.Add(column);
		}

		return grid;
	}

	[TestMethod]
	public void AColumnThatLeftTheGrid_IsNotReadForTheDetailsOfARow() => WpfTestHost.RunAsync(() =>
	{
		DataGrid grid = CreateGrid();
		var window = new Window { Content = grid, Width = 300, Height = 300 };

		window.Show();

		try
		{
			window.UpdateLayout();
			DataGridColumnPriority.Update(grid);

			Assert.IsTrue(DataGridColumnPriority.GetHiddenColumns(grid).Count > 0);

			// A category change replaces the columns; the list of the hidden ones is brought up to date a moment later, and a row that asks for the details in between must not fault.
			grid.Columns.Clear();

			Assert.AreEqual(0, DataGridColumnPriority.GetHiddenValues(grid, grid.Items[0]).Count);
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	[TestMethod]
	public void AGridWhoseColumnsAreAllRemoved_HasNothingHiddenAndNoDetails() => WpfTestHost.RunAsync(() =>
	{
		DataGrid grid = CreateGrid();
		var window = new Window { Content = grid, Width = 300, Height = 300 };

		window.Show();

		try
		{
			window.UpdateLayout();
			DataGridColumnPriority.Update(grid);

			Assert.IsTrue(DataGridColumnPriority.GetHiddenColumns(grid).Count > 0);
			Assert.AreEqual(DataGridRowDetailsVisibilityMode.VisibleWhenSelected, grid.RowDetailsVisibilityMode);

			grid.Columns.Clear();
			DataGridColumnPriority.Update(grid);

			Assert.AreEqual(0, DataGridColumnPriority.GetHiddenColumns(grid).Count);
			Assert.AreEqual(DataGridRowDetailsVisibilityMode.Collapsed, grid.RowDetailsVisibilityMode);
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	[TestMethod]
	public void ANarrowGrid_HidesTheHighestPrioritiesFirst_ListsTheirValuesInTheDetails_AndAWideOneShowsEverything() => WpfTestHost.RunAsync(() =>
	{
		DataGrid grid = CreateGrid();
		var window = new Window { Content = grid, Width = 300, Height = 300 };

		window.Show();

		try
		{
			window.UpdateLayout();
			DataGridColumnPriority.Update(grid);

			CollectionAssert.AreEqual(new[] { Visibility.Visible, Visibility.Collapsed, Visibility.Collapsed }, grid.Columns.Select(static column => column.Visibility).ToArray());
			CollectionAssert.AreEqual(new[] { "Hexadecimal Value", "Sounds" }, DataGridColumnPriority.GetHiddenColumns(grid).Select(static column => column.Header.ToString()).ToArray());
			Assert.AreEqual(DataGridRowDetailsVisibilityMode.VisibleWhenSelected, grid.RowDetailsVisibilityMode);

			IReadOnlyList<HiddenColumnValue> hidden = DataGridColumnPriority.GetHiddenValues(grid, grid.Items[0]);

			CollectionAssert.AreEqual(new[] { "$0001", "1, 2, 3" }, hidden.Select(static value => value.Value).ToArray());
			CollectionAssert.AreEqual(new[] { "Hexadecimal Value", "Sounds" }, hidden.Select(static value => value.Header).ToArray());

			window.Width = 700;
			window.UpdateLayout();
			DataGridColumnPriority.Update(grid);

			Assert.IsTrue(grid.Columns.All(static column => column.Visibility == Visibility.Visible));
			Assert.AreEqual(0, DataGridColumnPriority.GetHiddenColumns(grid).Count);
			Assert.AreEqual(DataGridRowDetailsVisibilityMode.Collapsed, grid.RowDetailsVisibilityMode);
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	[TestMethod]
	public void TheValueOfAHiddenColumn_InTheDetailsOfTheSelectedRow_IsNamedByItsColumn_ForAScreenReader() => WpfTestHost.RunAsync(() =>
	{
		DataGrid grid = CreateGrid();
		var window = new Window { Content = grid, Width = 300, Height = 300 };

		window.Show();

		try
		{
			window.UpdateLayout();
			DataGridColumnPriority.Update(grid);

			grid.SelectedIndex = 0;
			window.UpdateLayout();
			WpfTestHost.Flush();

			System.Windows.Controls.TextBox[] boxes = [.. FindAll<System.Windows.Controls.TextBox>(grid)];

			CollectionAssert.AreEqual(new[] { "Hexadecimal Value", "Sounds" }, boxes.Select(static box => System.Windows.Automation.AutomationProperties.GetName(box)).ToArray());
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	[TestMethod]
	public void TheDetailsOfTheSelectedRow_AreOneFontInOneSize_AlignTheLabels_AndTakeTheForegroundOfTheRow() => WpfTestHost.RunAsync(() =>
	{
		DataGrid grid = CreateGrid();
		var window = new Window { Content = grid, Width = 300, Height = 300 };

		window.Show();

		try
		{
			window.UpdateLayout();
			DataGridColumnPriority.Update(grid);

			grid.SelectedIndex = 0;
			window.UpdateLayout();
			WpfTestHost.Flush();

			System.Windows.Controls.TextBox[] boxes = [.. FindAll<System.Windows.Controls.TextBox>(grid)];

			Assert.AreEqual(2, boxes.Length, "The two hidden columns are in the details.");

			var row = (DataGridRow)grid.ItemContainerGenerator.ContainerFromIndex(0);

			foreach (System.Windows.Controls.TextBox box in boxes)
			{
				var item = (Grid)box.Parent;
				TextBlock label = item.Children.OfType<TextBlock>().Single();

				Assert.AreEqual(label.FontFamily, box.FontFamily, "The label and the value are one font.");
				Assert.AreEqual(label.FontSize, box.FontSize, "The label and the value are one size.");
				Assert.IsTrue(box.ActualHeight < 20.0, "The value box is as tall as its text, not the 24 px of an input: " + box.ActualHeight);
				Assert.AreEqual(((SolidColorBrush)row.Foreground).Color, ((SolidColorBrush)box.Foreground).Color, "The value has the foreground of its row.");
			}

			double[] labelWidths = [.. boxes.Select(static box => ((Grid)box.Parent).ColumnDefinitions[0].ActualWidth)];

			Assert.AreEqual(1, labelWidths.Distinct().Count(), "The labels share one width: " + string.Join(", ", labelWidths));

			_ = ThemeTestKit.Render(grid, 300, 120, "catalog-details");
		}
		finally
		{
			window.Close();
		}

		return Task.CompletedTask;
	});

	private static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in FindAll<T>(child))
				yield return inner;
		}
	}
}
