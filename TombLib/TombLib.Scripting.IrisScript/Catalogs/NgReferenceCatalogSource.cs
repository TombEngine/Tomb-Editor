using IrisScript.LanguageService;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.IrisScript.Building;
using TombLib.Scripting.IrisScript.ReferenceData;
using TombLib.Scripting.Languages;
using NgDialect = IrisScript.IrisScriptDialect;

namespace TombLib.Scripting.IrisScript.Catalogs;

/// <summary>
/// The Script Catalog source of the TR4 and TRNG engines: the categories, columns and rows of the Script Catalog of the
/// IrisScript language service, as typed catalogs.
/// </summary>
/// <remarks>
/// <para>
/// It needs no data folder and no options in the engine profile (<see cref="IrisScriptIds.NgReferenceCatalogSourceId"/>): the data is
/// embedded in the language service and in <c>scripter_constants.txt</c>, and the project supplies its plugin constants and its
/// <c>Objects.h</c>. The categories follow the dialect: the TR4 dialect lists the classic commands, the sound and slot indices and the OCBs;
/// the TRNG dialect all ten. The plugin constants are part of the mnemonic constants, and the slot lists are those of the project's
/// <c>Objects.h</c>, or the stock ones without it.
/// </para>
/// <para>
/// The command lists name a section in brackets and a command with its equals sign (<c>Legend=</c>), and a directive or a topic without
/// one, as earlier TombIDE releases wrote them in the Reference Browser; the language service writes them so.
/// </para>
/// </remarks>
public sealed class NgReferenceCatalogSource : IScriptCatalogSource
{
	private const string VariablePlaceholdersId = "variablePlaceholders";

	private readonly IrisScriptReferenceSource _source;
	private readonly IrisScriptLanguageService _service;
	private readonly IrisScriptLabels _labels;

	/// <summary>
	/// Initializes a new instance of the <see cref="NgReferenceCatalogSource"/> class.
	/// </summary>
	/// <param name="source">The reference source of the binding, which reads the environment of the project.</param>
	/// <param name="dialect">The dialect of the binding.</param>
	/// <param name="labels">The texts that the catalogs produce themselves, or <see langword="null"/> for the English defaults.</param>
	public NgReferenceCatalogSource(IrisScriptReferenceSource source, IrisScriptDialect dialect, IrisScriptLabels? labels = null)
	{
		_source = source;
		_labels = labels ?? new IrisScriptLabels();
		_service = new IrisScriptLanguageService(dialect == IrisScriptDialect.Tr4 ? NgDialect.Tr4 : NgDialect.Trng);
	}

	/// <summary>
	/// Creates the source of one IrisScript language binding.
	/// </summary>
	/// <param name="binding">What the binding sees: the folders, the binding root and the options of the language.</param>
	/// <param name="labels">The texts that the catalogs produce themselves, or <see langword="null"/> for the English defaults.</param>
	/// <returns>The source; it reads the environment of the project, from the files on disk, each time the catalogs are asked for.</returns>
	public static NgReferenceCatalogSource Create(LanguageBindingContext binding, IrisScriptLabels? labels = null)
	{
		IrisScriptOptions options = binding.GetOptions<IrisScriptOptions>() ?? new IrisScriptOptions();

		return new NgReferenceCatalogSource(new IrisScriptReferenceSource(() => NgScripterOptionsBuilder.Create(binding, options)), options.Dialect, labels);
	}

	/// <inheritdoc/>
	public IReadOnlyList<ScriptCatalog> GetCatalogs()
		=> [.. _service.GetCatalogs(_source.Refresh()).Select(ToCatalog)];

	private ScriptCatalog ToCatalog(ReferenceCatalog catalog)
		=> catalog.Id == VariablePlaceholdersId && catalog.Columns.Count == 2 ? ToPlaceholderCatalog(catalog) : ToPlainCatalog(catalog);

	private static ScriptCatalog ToPlainCatalog(ReferenceCatalog catalog) => new(
		catalog.Id,
		catalog.Title,
		[.. catalog.Columns.Select(column => new ScriptCatalogColumn(column.Id, column.Header, ToKind(column.Kind), column.Priority))],
		catalog.CopyColumnId,
		catalog.HasDescriptions,
		[.. catalog.Rows.Select(row => new ScriptCatalogRow(row.Values, row.Description))]);

	// The language service lists a placeholder by its code (#0020) and gives the text second, so a narrow pane shows only the numbers. The Script Catalog names an entry by
	// its text, as the other categories do, and shows the code next to it: the two columns swap places and the text is the identity. The copy column stays the code, which is
	// what a script writes, and the rows keep the order of the source. A row has no description in the source, so the definition names the code, which is shown nowhere else in it.
	private ScriptCatalog ToPlaceholderCatalog(ReferenceCatalog catalog)
	{
		ReferenceCatalogColumn code = catalog.Columns[0];
		ReferenceCatalogColumn text = catalog.Columns[1];

		return new ScriptCatalog(
			catalog.Id,
			catalog.Title,
			[
				new ScriptCatalogColumn(text.Id, text.Header, ScriptCatalogColumnKind.Identity, 0),
				new ScriptCatalogColumn(code.Id, code.Header, ScriptCatalogColumnKind.Number, 1)
			],
			catalog.CopyColumnId,
			true,
			[.. catalog.Rows.Select(row => new ScriptCatalogRow([row.Values[1], row.Values[0]], DescribePlaceholder(row), IsDerived(row)))]);
	}

	// A description that the source gave stays the data of the row; the one that is made from the labels is the same text in every row, and a search leaves it out.
	private static bool IsDerived(ReferenceCatalogRow row)
		=> row.Description is not { Length: > 0 };

	private string DescribePlaceholder(ReferenceCatalogRow row)
		=> row.Description is { Length: > 0 } described
			? described
			: string.Format(CultureInfo.CurrentCulture, _labels.VariablePlaceholderDescriptionFormat, row.Values[1], row.Values[0]);

	private static ScriptCatalogColumnKind ToKind(ReferenceCatalogColumnKind kind) => kind switch
	{
		ReferenceCatalogColumnKind.Number => ScriptCatalogColumnKind.Number,
		ReferenceCatalogColumnKind.ShortText => ScriptCatalogColumnKind.ShortText,
		ReferenceCatalogColumnKind.LongText => ScriptCatalogColumnKind.LongText,
		_ => ScriptCatalogColumnKind.Identity
	};
}
