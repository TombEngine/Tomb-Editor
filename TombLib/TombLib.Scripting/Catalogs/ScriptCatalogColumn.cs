namespace TombLib.Scripting.Catalogs;

/// <summary>
/// Describes one column of a Script Catalog.
/// </summary>
/// <param name="Id">The stable identity of the column, which a view can also use as a localization key.</param>
/// <param name="Header">The English header of the column.</param>
/// <param name="Kind">The kind of the values of the column.</param>
/// <param name="Priority">
/// When the columns do not fit, a view hides the column with the highest priority first; the identity column has priority <c>0</c>.
/// </param>
public sealed record ScriptCatalogColumn(string Id, string Header, ScriptCatalogColumnKind Kind, int Priority);
