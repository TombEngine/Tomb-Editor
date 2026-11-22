using System.Collections.Generic;

namespace TombLib.Scripting.Catalogs;

/// <summary>
/// One row of a Script Catalog.
/// </summary>
public sealed class ScriptCatalogRow
{
	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptCatalogRow"/> class.
	/// </summary>
	/// <param name="values">The value of each column of the catalog, in the order of its columns.</param>
	/// <param name="description">The help text of the row, or <see langword="null"/> when it has none.</param>
	public ScriptCatalogRow(IReadOnlyList<string> values, string? description = null)
	{
		Values = values;
		Description = description;
	}

	/// <summary>
	/// Gets the value of each column, in the order of the columns of the catalog.
	/// </summary>
	public IReadOnlyList<string> Values { get; }

	/// <summary>
	/// Gets the help text of the row, or <see langword="null"/> when it has none.
	/// </summary>
	public string? Description { get; }
}
