namespace TombLib.Scripting.Catalogs;

/// <summary>
/// Tells what kind of value a column of a Script Catalog holds, which decides how a view lays it out.
/// </summary>
public enum ScriptCatalogColumnKind
{
	/// <summary>
	/// The name of the row, which a view never hides.
	/// </summary>
	Identity,

	/// <summary>
	/// A number, in decimal or hexadecimal form.
	/// </summary>
	Number,

	/// <summary>
	/// A short text that fits a grid cell, such as a list of sound files.
	/// </summary>
	ShortText,

	/// <summary>
	/// A long text that a view shows beside the grid instead of in a cell.
	/// </summary>
	LongText
}
