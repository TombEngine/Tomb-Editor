using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.UI.Bases;

namespace TombLib.Scripting.Lua.ContentNodes;

/// <summary>
/// Provides the document symbols (outline entries) for a Lua document from the live language-server session.
/// </summary>
/// <remarks>
/// <para>
/// The language-server provider bounds the request with its own timeout. The adapter instance is bound to one document
/// path and is created per document.
/// </para>
/// <para>
/// The filter text narrows the returned tree by name (case-insensitive containment); a matching
/// descendant keeps its ancestor chain visible, and children that do not match are omitted. When the
/// request cannot produce a result, the last successful snapshot for the document is returned instead
/// so a transient failure does not blank the outline.
/// </para>
/// </remarks>
public sealed class LuaDocumentSymbolsProvider : IDocumentSymbolProvider
{
	private readonly ILanguageServerFeatureProvider _intelliSenseProvider;
	private readonly DocumentUri _documentUri;

	private IReadOnlyList<DocumentSymbol> _lastSymbols = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="LuaDocumentSymbolsProvider"/> class.
	/// </summary>
	/// <param name="intelliSenseProvider">The language-server provider serving the document.</param>
	/// <param name="filePath">The local file path of the outlined document.</param>
	/// <exception cref="ArgumentNullException">
	/// <paramref name="intelliSenseProvider"/> or <paramref name="filePath"/> is <see langword="null"/>.
	/// </exception>
	/// <exception cref="ArgumentException"><paramref name="filePath"/> is empty or whitespace-only.</exception>
	public LuaDocumentSymbolsProvider(ILanguageServerFeatureProvider intelliSenseProvider, string filePath)
	{
		_intelliSenseProvider = intelliSenseProvider ?? throw new ArgumentNullException(nameof(intelliSenseProvider));
		ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

		_documentUri = TextEditorBase.GetLanguageDocumentUri(filePath);
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<DocumentSymbol>> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(request);

		IReadOnlyList<DocumentSymbol> symbols;

		try
		{
			// The server sees the bound document path; the filter is applied here, because the server has no filter.
			symbols = await _intelliSenseProvider
				.GetDocumentSymbolsAsync(new DocumentSymbolRequest(_documentUri, request.DocumentText, string.Empty), cancellationToken)
				.ConfigureAwait(false);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception)
		{
			// Outline generation is best-effort: keep showing the last successful snapshot instead of
			// letting a failed or unavailable request blank the tree.
			return _lastSymbols;
		}

		_lastSymbols = symbols;

		return string.IsNullOrWhiteSpace(request.FilterText)
			? symbols
			: FilterSymbols(symbols, request.FilterText);
	}

	private static IReadOnlyList<DocumentSymbol> FilterSymbols(IReadOnlyList<DocumentSymbol> symbols, string filterText)
	{
		var result = new List<DocumentSymbol>(symbols.Count);

		foreach (DocumentSymbol symbol in symbols)
		{
			DocumentSymbol? filtered = FilterSymbol(symbol, filterText);

			if (filtered is not null)
				result.Add(filtered);
		}

		return result;
	}

	private static DocumentSymbol? FilterSymbol(DocumentSymbol symbol, string filterText)
	{
		var matchingChildren = new List<DocumentSymbol>(symbol.Children.Count);

		foreach (DocumentSymbol child in symbol.Children)
		{
			DocumentSymbol? filteredChild = FilterSymbol(child, filterText);

			if (filteredChild is not null)
				matchingChildren.Add(filteredChild);
		}

		// A symbol stays visible when it matches or when a descendant matches; a matching ancestor
		// keeps its matching subtree only.
		if (!symbol.Name.Contains(filterText, StringComparison.OrdinalIgnoreCase) && matchingChildren.Count == 0)
			return null;

		return new DocumentSymbol(symbol.Name, symbol.Kind, symbol.Range, symbol.SelectionRange)
		{
			Detail = symbol.Detail,
			Data = symbol.Data,
			Children = matchingChildren
		};
	}
}
