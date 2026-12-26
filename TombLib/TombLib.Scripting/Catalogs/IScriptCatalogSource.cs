using System.Collections.Generic;

namespace TombLib.Scripting.Catalogs;

/// <summary>
/// Reads the catalogs of an engine: the data of the Script Catalog that an engine profile names by a <see cref="Profiles.CatalogSource"/>.
/// </summary>
public interface IScriptCatalogSource
{
	/// <summary>
	/// Reads the catalogs as they are now.
	/// </summary>
	/// <returns>The catalogs in display order, each with its columns and rows.</returns>
	IReadOnlyList<ScriptCatalog> GetCatalogs();
}
