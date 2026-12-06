using DarkUI.WPF.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using TombLib.Scripting.Catalogs;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// A grid column of a catalog and the position of its values in a row.
/// </summary>
/// <param name="Column">The grid column.</param>
/// <param name="Index">The position of the column among the columns of the catalog.</param>
internal sealed record CatalogGridColumn(DataGridColumn Column, int Index);

/// <summary>
/// Makes the grid columns of a catalog, for the pane and for the table tab: the headers of the catalog, text that wraps (never clipped), a sort key for each column
/// and the priority that the column hiding of the pane reads.
/// </summary>
internal static class CatalogGridColumns
{
	// A column of the pane needs this much width to be shown; a wider kind needs more.
	private const double IdentityWidth = 180.0;
	private const double NumberWidth = 90.0;
	private const double ShortTextWidth = 140.0;

	/// <summary>
	/// Makes the columns of a catalog.
	/// </summary>
	/// <param name="category">The category.</param>
	/// <param name="includeLongText">Whether the long texts get a column too (the table tab shows them; the pane never does).</param>
	/// <param name="shortHeader">Gives the short label of a column that the details of a row use for it (localized), from the id of the column; <see langword="null"/> for a column with only its header.</param>
	/// <returns>The columns, in the order of the catalog.</returns>
	public static IReadOnlyList<CatalogGridColumn> Create(CatalogCategory category, bool includeLongText, Func<string, string?>? shortHeader = null)
	{
		var columns = new List<CatalogGridColumn>();

		// The name leads and the number follows it, whatever order the catalog lists them in; the rest keeps its order. A value is read at its place in the row, so
		// the order of the columns of the grid is free.
		foreach (int i in Enumerable.Range(0, category.Catalog.Columns.Count).OrderBy(index => ShowOrder(category.Catalog.Columns[index].Kind)))
		{
			ScriptCatalogColumn column = category.Catalog.Columns[i];

			if (column.Kind == ScriptCatalogColumnKind.LongText && !includeLongText)
				continue;

			bool isIdentity = column.Kind == ScriptCatalogColumnKind.Identity;

			// The identity shows break opportunities after the underscores; a copy reads the raw value (see CatalogRowItem).
			var gridColumn = new DataGridTextColumn
			{
				Header = column.Header,
				Binding = new Binding(isIdentity ? nameof(CatalogRowItem.DisplayIdentity) : $"Values[{i}]") { Mode = BindingMode.OneWay },
				SortMemberPath = $"SortKeys[{i}]",
				ElementStyle = CreateWrappingStyle(),
				MinWidth = 60.0,
				Width = new DataGridLength(WidthWeight(column.Kind), DataGridLengthUnitType.Star)
			};

			DataGridColumnPriority.SetPriority(gridColumn, isIdentity ? 0 : System.Math.Max(1, column.Priority));
			DataGridColumnPriority.SetShortHeader(gridColumn, shortHeader?.Invoke(column.Id));
			DataGridColumnPriority.SetPreferredWidth(gridColumn, column.Kind switch
			{
				ScriptCatalogColumnKind.Identity => IdentityWidth,
				ScriptCatalogColumnKind.Number => NumberWidth,
				_ => ShortTextWidth
			});

			columns.Add(new CatalogGridColumn(gridColumn, i));
		}

		return columns;
	}

	// The name first, then the numbers, then the texts.
	private static int ShowOrder(ScriptCatalogColumnKind kind) => kind switch
	{
		ScriptCatalogColumnKind.Identity => 0,
		ScriptCatalogColumnKind.Number => 1,
		_ => 2
	};

	private static double WidthWeight(ScriptCatalogColumnKind kind) => kind switch
	{
		ScriptCatalogColumnKind.Identity => 2.0,
		ScriptCatalogColumnKind.Number => 1.0,
		ScriptCatalogColumnKind.ShortText => 1.5,
		_ => 3.0
	};

	private static Style CreateWrappingStyle()
	{
		// The implicit text style of the theme is the base, so the cell keeps its ClearType hint and its layout rounding.
		var style = new Style(typeof(TextBlock), Application.Current?.TryFindResource(typeof(TextBlock)) as Style);

		style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
		style.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(4.0, 2.0, 4.0, 2.0)));

		return style;
	}
}
