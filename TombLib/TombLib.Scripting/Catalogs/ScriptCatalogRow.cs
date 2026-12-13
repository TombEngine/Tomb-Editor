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
	/// <param name="isDescriptionDerived">
	/// <see langword="true"/> when the help text is made from the values of the row and the labels of the application, not read from the data; a search does not look into it.
	/// </param>
	public ScriptCatalogRow(IReadOnlyList<string> values, string? description = null, bool isDescriptionDerived = false)
	{
		Values = values;
		Description = description;
		IsDescriptionDerived = isDescriptionDerived;
	}

	/// <summary>
	/// Gets the value of each column, in the order of the columns of the catalog.
	/// </summary>
	public IReadOnlyList<string> Values { get; }

	/// <summary>
	/// Gets the help text of the row, or <see langword="null"/> when it has none.
	/// </summary>
	public string? Description { get; }

	/// <summary>
	/// Gets a value indicating whether <see cref="Description"/> is made from the values of the row and the labels of the application, so a search leaves it out: its words
	/// are the same in every row.
	/// </summary>
	public bool IsDescriptionDerived { get; }
}
