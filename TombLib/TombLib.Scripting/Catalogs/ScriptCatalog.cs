using System.Collections.Generic;

namespace TombLib.Scripting.Catalogs;

/// <summary>
/// A category of the Script Catalog: a titled table of rows with the metadata a generic view needs.
/// </summary>
public sealed class ScriptCatalog
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptCatalog"/> class.
	/// </summary>
	/// <param name="id">The stable identity of the catalog, which a view can also use as a localization key.</param>
	/// <param name="title">The English title of the catalog.</param>
	/// <param name="columns">The columns, in display order.</param>
	/// <param name="copyColumnId">The identity of the column that a copy takes by default.</param>
	/// <param name="hasDescriptions">Whether the rows carry help texts.</param>
	/// <param name="rows">The rows; each has one value for each column.</param>
	public ScriptCatalog(
		string id,
		string title,
		IReadOnlyList<ScriptCatalogColumn> columns,
		string copyColumnId,
		bool hasDescriptions,
		IReadOnlyList<ScriptCatalogRow> rows)
	{
		Id = id;
		Title = title;
		Columns = columns;
		CopyColumnId = copyColumnId;
		HasDescriptions = hasDescriptions;
		Rows = rows;
	}

	/// <summary>
	/// Gets the stable identity of the catalog.
	/// </summary>
	public string Id { get; }

	/// <summary>
	/// Gets the English title of the catalog.
	/// </summary>
	public string Title { get; }

	/// <summary>
	/// Gets the columns, in display order.
	/// </summary>
	public IReadOnlyList<ScriptCatalogColumn> Columns { get; }

	/// <summary>
	/// Gets the identity of the column that a copy takes by default.
	/// </summary>
	public string CopyColumnId { get; }

	/// <summary>
	/// Gets whether the rows carry help texts.
	/// </summary>
	public bool HasDescriptions { get; }

	/// <summary>
	/// Gets the rows; each has one value for each column.
	/// </summary>
	public IReadOnlyList<ScriptCatalogRow> Rows { get; }
}
