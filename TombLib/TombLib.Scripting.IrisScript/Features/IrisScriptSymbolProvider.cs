using IrisScript.LanguageService;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// Lists the sections of a script, each with its includes and defines, and the includes and defines above the first section, as the
/// language service finds them.
/// </summary>
/// <remarks>
/// A section is a <see cref="DocumentSymbolKind.Section"/>, a level (a <c>[Level]</c> section named by its <c>Name=</c> text) a
/// <see cref="DocumentSymbolKind.Module"/>, an include a <see cref="DocumentSymbolKind.File"/> and a define a
/// <see cref="DocumentSymbolKind.Constant"/>. <see cref="IrisScriptOutlineGroups"/> groups them as the Outline pane lists them.
/// </remarks>
internal sealed class IrisScriptSymbolProvider : IDocumentSymbolProvider
{
	private readonly IrisScriptProjectContext _context;

	public IrisScriptSymbolProvider(IrisScriptProjectContext context)
		=> _context = context;

	/// <inheritdoc/>
	public Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		// The context reads the files of the project and parses them ("call it on a pool thread"), and this is asked on the UI thread: the first refresh of the Outline held it for the includes of a large script.
		return Task.Run(() => GetDocumentSymbols(request.DocumentUri, request.DocumentText, request.FilterText, cancellationToken), cancellationToken);
	}

	/// <summary>
	/// Gets the symbols of a document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="filterText">The text that a symbol name must contain, or an empty text for all of them.</param>
	/// <param name="cancellationToken">A token that ends the work between its steps (a request that a newer one replaced).</param>
	/// <returns>The symbols; none when the document is not a file of the project.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled.</exception>
	public IReadOnlyList<DocumentSymbol> GetDocumentSymbols(DocumentUri documentUri, string text, string filterText, CancellationToken cancellationToken = default)
	{
		if (_context.GetDocument(documentUri, text) is not { } parsed)
			return [];

		cancellationToken.ThrowIfCancellationRequested();

		IReadOnlyList<IrisScriptSymbol> symbols = _context.Service.GetDocumentSymbols(parsed.Document);
		var result = new List<DocumentSymbol>(symbols.Count);

		foreach (IrisScriptSymbol symbol in symbols)
		{
			cancellationToken.ThrowIfCancellationRequested();

			result.Add(ToSymbol(parsed, symbol));
		}

		return DocumentSymbolFilter.FilterByName(result, filterText);
	}

	private static DocumentSymbol ToSymbol(IrisScriptParsedDocument parsed, IrisScriptSymbol symbol)
	{
		var children = new List<DocumentSymbol>(symbol.Children.Count);

		foreach (IrisScriptSymbol child in symbol.Children)
			children.Add(ToSymbol(parsed, child));

		TextRange range = parsed.GetRange(symbol.Range);
		TextRange selectionRange = parsed.GetRange(symbol.SelectionRange);

		return new DocumentSymbol(symbol.Name, ToKind(symbol.Kind), range, selectionRange)
		{
			Detail = symbol.Detail,
			Children = children
		};
	}

	private static DocumentSymbolKind ToKind(IrisScriptSymbolKind kind) => kind switch
	{
		IrisScriptSymbolKind.Level => DocumentSymbolKind.Module,
		IrisScriptSymbolKind.Include => DocumentSymbolKind.File,
		IrisScriptSymbolKind.Define => DocumentSymbolKind.Constant,
		_ => DocumentSymbolKind.Section
	};
}
