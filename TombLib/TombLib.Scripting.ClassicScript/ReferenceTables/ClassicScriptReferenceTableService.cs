using System;
using System.Data;
using System.Linq;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TRNGScriptCompiler.LanguageService;
using NgDialect = TRNGScriptCompiler.LanguageService.ClassicScriptDialect;

namespace TombLib.Scripting.ClassicScript.ReferenceTables;

/// <summary>
/// Builds the tables of the Reference Browser from the Script Catalog of the language service.
/// </summary>
/// <remarks>
/// A table is named as its category (<c>MnemonicConstants</c>, <c>OCBList</c>, ...; the case does not matter). Its columns carry the
/// names the Reference Browser has always used: the macro column is <c>flag</c> and the name column is <c>Name</c>; every other
/// column keeps the identity the catalog gives it. Every value is text.
/// </remarks>
public sealed class ClassicScriptReferenceTableService
{
	private const string MacroColumn = "macro";
	private const string NameColumn = "name";

	private readonly ClassicScriptReferenceSource _source;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptReferenceTableService"/> class over the default reference source.
	/// </summary>
	public ClassicScriptReferenceTableService()
		: this(ClassicScriptReferenceSource.Default)
	{ }

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptReferenceTableService"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding.</param>
	public ClassicScriptReferenceTableService(ClassicScriptReferenceSource source)
		=> _source = source;

	/// <summary>
	/// Builds the table of the given category.
	/// </summary>
	/// <param name="tableName">The category name (without extension), such as <c>SoundIndices</c>.</param>
	/// <returns>The table, or an empty table when the category is unknown.</returns>
	public DataTable GetTable(string tableName)
	{
		ReferenceCatalog? catalog = new ClassicScriptLanguageService(NgDialect.Trng)
			.GetCatalogs(_source.Environment)
			.FirstOrDefault(candidate => candidate.Id.Equals(tableName, StringComparison.OrdinalIgnoreCase));

		return catalog is null ? new DataTable() : CreateTable(catalog);
	}

	private static DataTable CreateTable(ReferenceCatalog catalog)
	{
		var table = new DataTable();

		foreach (ReferenceCatalogColumn column in catalog.Columns)
			table.Columns.Add(GetColumnName(column), typeof(string));

		foreach (ReferenceCatalogRow row in catalog.Rows)
			table.Rows.Add([.. row.Values]);

		return table;
	}

	private static string GetColumnName(ReferenceCatalogColumn column) => column.Id switch
	{
		MacroColumn => "flag",
		NameColumn => "Name",
		_ => column.Id
	};
}
