using System.Collections.Generic;
using System.Linq;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.ClassicScript.Building;
using TombLib.Scripting.ClassicScript.ReferenceData;
using TombLib.Scripting.Languages;
using TRNGScriptCompiler.LanguageService;
using NgDialect = TRNGScriptCompiler.LanguageService.ClassicScriptDialect;

namespace TombLib.Scripting.ClassicScript.Catalogs;

/// <summary>
/// The Script Catalog source of the TR4 and TRNG engines: the categories, columns and rows of the Script Catalog of the
/// NG_Scripter.NET language service, as typed catalogs.
/// </summary>
/// <remarks>
/// <para>
/// It needs no data folder and no options in the engine profile (<see cref="ClassicScriptIds.NgReferenceCatalogSourceId"/>): the data is
/// embedded in the language service and in <c>scripter_constants.txt</c>, and the project supplies its plugin constants and its
/// <c>Objects.h</c>. The categories follow the dialect: the TR4 dialect lists the classic commands, the sound and slot indices and the OCBs;
/// the TRNG dialect all ten. The plugin constants are part of the mnemonic constants, and the slot lists are those of the project's
/// <c>Objects.h</c>, or the stock ones without it.
/// </para>
/// <para>
/// The command lists name a section in brackets and a command with its equals sign (<c>Legend=</c>), and a directive or a topic without
/// one, as the Reference Browser of the previous studio wrote them; the language service writes them so.
/// </para>
/// </remarks>
public sealed class NgReferenceCatalogSource : IScriptCatalogSource
{
	private readonly ClassicScriptReferenceSource _source;
	private readonly ClassicScriptLanguageService _service;

	/// <summary>
	/// Initializes a new instance of the <see cref="NgReferenceCatalogSource"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding, which reads the environment of the project.</param>
	/// <param name="dialect">The dialect of the binding.</param>
	public NgReferenceCatalogSource(ClassicScriptReferenceSource source, ClassicScriptDialect dialect)
	{
		_source = source;
		_service = new ClassicScriptLanguageService(dialect == ClassicScriptDialect.Tr4 ? NgDialect.Tr4 : NgDialect.Trng);
	}

	/// <summary>
	/// Creates the source of one ClassicScript language binding.
	/// </summary>
	/// <param name="binding">What the binding sees: the folders, the binding root and the options of the language.</param>
	/// <param name="host">What the application supplies for the overlay of unsaved buffers, or <see langword="null"/> for none.</param>
	/// <returns>The source; it reads the environment of the project each time the catalogs are asked for.</returns>
	public static NgReferenceCatalogSource Create(LanguageBindingContext binding, ClassicScriptLanguageHost? host = null)
	{
		ClassicScriptOptions options = binding.GetOptions<ClassicScriptOptions>() ?? new ClassicScriptOptions();

		return new NgReferenceCatalogSource(
			new ClassicScriptReferenceSource(() => NgScripterOptionsBuilder.Create(binding, options), () => ClassicScriptOverlays.Create(host)),
			options.Dialect);
	}

	/// <inheritdoc/>
	public IReadOnlyList<ScriptCatalog> GetCatalogs()
		=> [.. _service.GetCatalogs(_source.Refresh()).Select(ToCatalog)];

	private static ScriptCatalog ToCatalog(ReferenceCatalog catalog) => new(
		catalog.Id,
		catalog.Title,
		[.. catalog.Columns.Select(column => new ScriptCatalogColumn(column.Id, column.Header, ToKind(column.Kind), column.Priority))],
		catalog.CopyColumnId,
		catalog.HasDescriptions,
		[.. catalog.Rows.Select(row => new ScriptCatalogRow(row.Values, row.Description))]);

	private static ScriptCatalogColumnKind ToKind(ReferenceCatalogColumnKind kind) => kind switch
	{
		ReferenceCatalogColumnKind.Number => ScriptCatalogColumnKind.Number,
		ReferenceCatalogColumnKind.ShortText => ScriptCatalogColumnKind.ShortText,
		ReferenceCatalogColumnKind.LongText => ScriptCatalogColumnKind.LongText,
		_ => ScriptCatalogColumnKind.Identity
	};
}
