using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace DarkUI.WPF.Extensions;

/// <summary>
/// Decides which columns of a grid fit a width: the columns with the highest priority number are hidden first, and a column with priority <c>0</c> is never hidden.
/// </summary>
/// <remarks>
/// The rule has a hysteresis, so a grid whose width sits near a threshold does not flicker: a column that was hidden is shown again only when it fits with a margin to spare.
/// </remarks>
public static class ColumnPriorityFitter
{
	/// <summary>
	/// Gets the columns that fit.
	/// </summary>
	/// <param name="priorities">The priority of each column: <c>0</c> for a column that is never hidden, a higher number for a column that goes earlier.</param>
	/// <param name="widths">The width each column needs.</param>
	/// <param name="available">The width the grid has.</param>
	/// <param name="previous">Which columns were visible before, or <see langword="null"/> when there was no earlier decision.</param>
	/// <param name="hysteresis">How much more than its width a hidden column needs before it comes back.</param>
	/// <returns>Whether each column is visible.</returns>
	public static IReadOnlyList<bool> Fit(IReadOnlyList<int> priorities, IReadOnlyList<double> widths, double available, IReadOnlyList<bool>? previous = null, double hysteresis = 24.0)
	{
		ArgumentNullException.ThrowIfNull(priorities);
		ArgumentNullException.ThrowIfNull(widths);

		if (priorities.Count != widths.Count)
			throw new ArgumentException("There must be a width for each priority.", nameof(widths));

		// The order in which columns are kept: the lowest priority number first, a tie by position.
		int[] keepOrder = [.. Enumerable.Range(0, priorities.Count).OrderBy(index => priorities[index]).ThenBy(static index => index)];

		int mustKeep = keepOrder.Count(index => priorities[index] <= 0);
		int hideCount = CountThatFit(keepOrder, widths, available, mustKeep);
		int showCount = CountThatFit(keepOrder, widths, available - hysteresis, mustKeep);
		int previousCount = previous is null ? -1 : keepOrder.Count(index => index < previous.Count && previous[index]);

		// A column goes when it no longer fits; it comes back only with the margin; in between nothing changes.
		int count = previousCount < 0 || hideCount < previousCount ? hideCount : showCount > previousCount ? showCount : previousCount;

		bool[] visible = new bool[priorities.Count];

		for (int i = 0; i < count; i++)
			visible[keepOrder[i]] = true;

		return visible;
	}

	private static int CountThatFit(int[] keepOrder, IReadOnlyList<double> widths, double available, int mustKeep)
	{
		double used = 0.0;
		int count = 0;

		foreach (int index in keepOrder)
		{
			used += widths[index];

			if (used > available && count >= mustKeep)
				break;

			count++;
		}

		return count;
	}
}

/// <summary>
/// One column of a grid that is hidden, with the value of the row that shows it in its details.
/// </summary>
/// <param name="Header">The header of the column.</param>
/// <param name="Value">The value of the row.</param>
/// <param name="Column">The hidden column the value belongs to.</param>
public sealed record HiddenColumnValue(string Header, string Value, DataGridColumn? Column = null)
{
	/// <summary>
	/// Gets the short label of the column for the details of a row: the <see cref="DataGridColumnPriority.ShortHeaderProperty"/> of the column, else its header.
	/// </summary>
	public string ShortHeader
		=> Column is not null && DataGridColumnPriority.GetShortHeader(Column) is { Length: > 0 } shortHeader ? shortHeader : Header;
}

/// <summary>
/// Hides the columns of a <see cref="DataGrid"/> that do not fit its width, the lowest priority first, and shows what they hold in the details of the selected row.
/// </summary>
/// <remarks>
/// <para>
/// Set <see cref="IsEnabledProperty"/> on the grid, and <see cref="PriorityProperty"/> (and, when a column needs more or less than 100 device-independent pixels,
/// <see cref="PreferredWidthProperty"/>) on each column. The column with priority <c>0</c> is the identity of the row and is never hidden. The grid measures its
/// shown columns against its width whenever it is resized or its columns change; the hidden columns are listed by <see cref="GetHiddenColumns"/>, and the grid gets a row
/// details template (when it has none) that lists their values for the selected row. The widths are the preferred widths that the columns declare, not measured text;
/// turning the behavior off shows the hidden columns again.
/// </para>
/// </remarks>
public static class DataGridColumnPriority
{
	private const double DefaultWidth = 100.0;

	/// <summary>
	/// Identifies the attached property that turns the behavior on for a grid.
	/// </summary>
	public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
		"IsEnabled",
		typeof(bool),
		typeof(DataGridColumnPriority),
		new PropertyMetadata(false, HandleIsEnabledChanged));

	/// <summary>
	/// Identifies the attached property that holds the priority of a column (<c>0</c> is never hidden, a higher number goes earlier).
	/// </summary>
	public static readonly DependencyProperty PriorityProperty = DependencyProperty.RegisterAttached(
		"Priority",
		typeof(int),
		typeof(DataGridColumnPriority),
		new PropertyMetadata(1));

	/// <summary>
	/// Identifies the attached property that holds the width a column needs to be shown.
	/// </summary>
	public static readonly DependencyProperty PreferredWidthProperty = DependencyProperty.RegisterAttached(
		"PreferredWidth",
		typeof(double),
		typeof(DataGridColumnPriority),
		new PropertyMetadata(DefaultWidth));

	/// <summary>
	/// Identifies the attached property that holds the short label of a column, which the details of a row use for the column when it is hidden (<c>Hex</c> for a
	/// hexadecimal value); a column without one is labeled with its header.
	/// </summary>
	public static readonly DependencyProperty ShortHeaderProperty = DependencyProperty.RegisterAttached(
		"ShortHeader",
		typeof(string),
		typeof(DataGridColumnPriority),
		new PropertyMetadata(null));

	private static readonly DependencyPropertyKey HiddenColumnsPropertyKey = DependencyProperty.RegisterAttachedReadOnly(
		"HiddenColumns",
		typeof(IReadOnlyList<DataGridColumn>),
		typeof(DataGridColumnPriority),
		new PropertyMetadata(Array.Empty<DataGridColumn>()));

	/// <summary>
	/// Identifies the read-only attached property that lists the columns that are hidden now.
	/// </summary>
	public static readonly DependencyProperty HiddenColumnsProperty = HiddenColumnsPropertyKey.DependencyProperty;

	/// <summary>
	/// Gets whether the behavior is on for a grid.
	/// </summary>
	/// <param name="grid">The grid.</param>
	/// <returns><see langword="true"/> when it is on.</returns>
	public static bool GetIsEnabled(DataGrid grid)
		=> (bool)grid.GetValue(IsEnabledProperty);

	/// <summary>
	/// Turns the behavior on or off for a grid.
	/// </summary>
	/// <param name="grid">The grid.</param>
	/// <param name="value">Whether it is on.</param>
	public static void SetIsEnabled(DataGrid grid, bool value)
		=> grid.SetValue(IsEnabledProperty, value);

	/// <summary>
	/// Gets the priority of a column.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <returns>The priority.</returns>
	public static int GetPriority(DataGridColumn column)
		=> (int)column.GetValue(PriorityProperty);

	/// <summary>
	/// Sets the priority of a column.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <param name="value">The priority.</param>
	public static void SetPriority(DataGridColumn column, int value)
		=> column.SetValue(PriorityProperty, value);

	/// <summary>
	/// Gets the width a column needs.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <returns>The width in device-independent pixels.</returns>
	public static double GetPreferredWidth(DataGridColumn column)
		=> (double)column.GetValue(PreferredWidthProperty);

	/// <summary>
	/// Sets the width a column needs.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <param name="value">The width in device-independent pixels.</param>
	public static void SetPreferredWidth(DataGridColumn column, double value)
		=> column.SetValue(PreferredWidthProperty, value);

	/// <summary>
	/// Gets the short label of a column.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <returns>The label, or <see langword="null"/> when the column is labeled with its header.</returns>
	public static string? GetShortHeader(DataGridColumn column)
		=> (string?)column.GetValue(ShortHeaderProperty);

	/// <summary>
	/// Sets the short label of a column.
	/// </summary>
	/// <param name="column">The column.</param>
	/// <param name="value">The label.</param>
	public static void SetShortHeader(DataGridColumn column, string? value)
		=> column.SetValue(ShortHeaderProperty, value);

	/// <summary>
	/// Gets the converter that lists what the hidden columns hold for a row, for the template of the details (the grid, the row and the hidden columns are its values).
	/// </summary>
	public static IMultiValueConverter HiddenValuesConverter { get; } = new HiddenValuesConverterImpl();

	/// <summary>
	/// Gets the columns of a grid that are hidden now.
	/// </summary>
	/// <param name="grid">The grid.</param>
	/// <returns>The hidden columns, in the order of the grid.</returns>
	public static IReadOnlyList<DataGridColumn> GetHiddenColumns(DataGrid grid)
		=> (IReadOnlyList<DataGridColumn>)grid.GetValue(HiddenColumnsProperty);

	/// <summary>
	/// Reads what the hidden columns of a grid hold for one row.
	/// </summary>
	/// <param name="grid">The grid.</param>
	/// <param name="item">The row.</param>
	/// <returns>The header and the value of each hidden column.</returns>
	public static IReadOnlyList<HiddenColumnValue> GetHiddenValues(DataGrid grid, object item)
		=> [.. GetHiddenColumns(grid).Where(grid.Columns.Contains).Select(column => new HiddenColumnValue(column.Header?.ToString() ?? string.Empty, column.OnCopyingCellClipboardContent(item)?.ToString() ?? string.Empty, column))];

	/// <summary>
	/// Measures the columns of a grid against its width now (the behavior calls this itself when the grid is resized).
	/// </summary>
	/// <param name="grid">The grid.</param>
	public static void Update(DataGrid grid)
	{
		ArgumentNullException.ThrowIfNull(grid);

		DataGridColumn[] columns = [.. grid.Columns];

		// A grid whose columns were all removed has nothing hidden and no details to show.
		if (columns.Length == 0)
		{
			grid.ClearValue(HiddenColumnsPropertyKey);
			grid.RowDetailsVisibilityMode = DataGridRowDetailsVisibilityMode.Collapsed;

			return;
		}

		if (grid.ActualWidth <= 0.0)
			return;

		// The scroll bar and the row header take their share of the width.
		double available = grid.ActualWidth - SystemParameters.VerticalScrollBarWidth - 4.0;
		bool[] previous = [.. columns.Select(static column => column.Visibility == Visibility.Visible)];

		IReadOnlyList<bool> visible = ColumnPriorityFitter.Fit([.. columns.Select(GetPriority)], [.. columns.Select(GetPreferredWidth)], available, previous);
		var hidden = new List<DataGridColumn>();

		for (int i = 0; i < columns.Length; i++)
		{
			Visibility wanted = visible[i] ? Visibility.Visible : Visibility.Collapsed;

			if (columns[i].Visibility != wanted)
				columns[i].Visibility = wanted;

			if (!visible[i])
				hidden.Add(columns[i]);
		}

		if (!hidden.SequenceEqual(GetHiddenColumns(grid)))
			grid.SetValue(HiddenColumnsPropertyKey, hidden);

		grid.RowDetailsVisibilityMode = hidden.Count > 0 ? DataGridRowDetailsVisibilityMode.VisibleWhenSelected : DataGridRowDetailsVisibilityMode.Collapsed;
	}

	// The handler that follows the columns of a grid, kept so that turning the behavior off can remove it.
	private static readonly ConditionalWeakTable<DataGrid, NotifyCollectionChangedEventHandler> s_columnHandlers = new();

	private static void HandleIsEnabledChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
	{
		if (sender is not DataGrid grid)
			return;

		// Every path starts from "no handler of ours", so switching the behavior on twice never subscribes twice.
		grid.SizeChanged -= HandleGridSizeChanged;
		grid.Loaded -= HandleGridLoaded;

		if (s_columnHandlers.TryGetValue(grid, out NotifyCollectionChangedEventHandler? known))
		{
			((INotifyCollectionChanged)grid.Columns).CollectionChanged -= known;
			s_columnHandlers.Remove(grid);
		}

		if (e.NewValue is true)
		{
			NotifyCollectionChangedEventHandler handler = (_, _) => grid.Dispatcher.BeginInvoke(() => Update(grid), System.Windows.Threading.DispatcherPriority.Loaded);

			grid.SizeChanged += HandleGridSizeChanged;
			grid.Loaded += HandleGridLoaded;
			((INotifyCollectionChanged)grid.Columns).CollectionChanged += handler;
			s_columnHandlers.Add(grid, handler);

			grid.RowDetailsTemplate ??= CreateDetailsTemplate();
		}
		else
		{
			// What the behavior hid is shown again: the grid is the application's once more.
			foreach (DataGridColumn column in GetHiddenColumns(grid))
				column.Visibility = Visibility.Visible;

			grid.ClearValue(HiddenColumnsPropertyKey);
			grid.RowDetailsVisibilityMode = DataGridRowDetailsVisibilityMode.Collapsed;
		}
	}

	private static void HandleGridSizeChanged(object sender, SizeChangedEventArgs e)
	{
		if (e.WidthChanged)
			Update((DataGrid)sender);
	}

	private static void HandleGridLoaded(object sender, RoutedEventArgs e)
		=> Update((DataGrid)sender);

	// The details of a row: one subtle line that lists the hidden columns as short labels and values (Styles/DataGridDetails.xaml), read once.
	private static DataTemplate? s_detailsTemplate;

	private static DataTemplate CreateDetailsTemplate()
	{
		if (s_detailsTemplate is null)
		{
			var dictionary = new ResourceDictionary { Source = new Uri("/DarkUI.WPF;component/Styles/DataGridDetails.xaml", UriKind.Relative) };
			var template = (DataTemplate)dictionary["HiddenColumnsDetailsTemplate"];

			template.Seal();
			s_detailsTemplate = template;
		}

		return s_detailsTemplate;
	}

	private sealed class HiddenValuesConverterImpl : IMultiValueConverter
	{
		public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
			=> values is [DataGrid grid, { } item, ..] && item != DependencyProperty.UnsetValue ? GetHiddenValues(grid, item) : Array.Empty<HiddenColumnValue>();

		public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
			=> throw new NotSupportedException();
	}
}
