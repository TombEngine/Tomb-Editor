using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Lists the sections of a script, each with its includes and defines, and the includes and defines above the first section, as the
/// language service finds them.
/// </summary>
/// <remarks>
/// A section is a <see cref="DocumentSymbolKind.Section"/>, a level (a <c>[Level]</c> section named by its <c>Name=</c> text) a
/// <see cref="DocumentSymbolKind.Module"/>, an include a <see cref="DocumentSymbolKind.File"/> and a define a
/// <see cref="DocumentSymbolKind.Constant"/>. <see cref="ClassicScriptOutlineGroups"/> groups them as the Outline pane lists them.
/// </remarks>
internal sealed class ClassicScriptSymbolProvider : IDocumentSymbolProvider
{
	private readonly ClassicScriptProjectContext _context;

	public ClassicScriptSymbolProvider(ClassicScriptProjectContext context)
		=> _context = context;

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		return Task.FromResult(GetDocumentSymbols(request.DocumentUri, request.DocumentText, request.FilterText));
	}

	/// <summary>
	/// Gets the symbols of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="filterText">The text that a symbol name must contain, or an empty text for all of them.</param>
	/// <returns>The symbols; none when the document is not a file of the project.</returns>
	public IReadOnlyList<DocumentSymbol> GetDocumentSymbols(DocumentUri documentUri, string text, string filterText)
	{
		if (_context.GetDocument(documentUri, text) is not { } parsed)
			return [];

		IReadOnlyList<ClassicScriptSymbol> symbols = _context.Service.GetDocumentSymbols(parsed.Document);
		var result = new List<DocumentSymbol>(symbols.Count);

		foreach (ClassicScriptSymbol symbol in symbols)
			result.Add(ToSymbol(parsed, symbol));

		return DocumentSymbolFilter.FilterByName(result, filterText);
	}

	private static DocumentSymbol ToSymbol(ClassicScriptParsedDocument parsed, ClassicScriptSymbol symbol)
	{
		var children = new List<DocumentSymbol>(symbol.Children.Count);

		foreach (ClassicScriptSymbol child in symbol.Children)
			children.Add(ToSymbol(parsed, child));

		TextRange range = parsed.GetRange(symbol.Range);
		TextRange selectionRange = parsed.GetRange(symbol.SelectionRange);

		return new DocumentSymbol(symbol.Name, ToKind(symbol.Kind), range, selectionRange)
		{
			Detail = symbol.Detail,
			Children = children
		};
	}

	private static DocumentSymbolKind ToKind(ClassicScriptSymbolKind kind) => kind switch
	{
		ClassicScriptSymbolKind.Level => DocumentSymbolKind.Module,
		ClassicScriptSymbolKind.Include => DocumentSymbolKind.File,
		ClassicScriptSymbolKind.Define => DocumentSymbolKind.Constant,
		_ => DocumentSymbolKind.Section
	};
}
