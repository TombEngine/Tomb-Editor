using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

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
/// The outline is not narrowed here; a caller that filters by name applies <see cref="DocumentSymbolFilter.FilterByName"/> to the answer. When the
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

		_documentUri = DocumentUri.FromLocalPath(Path.GetFullPath(filePath));
	}

	/// <inheritdoc/>
	public async Task<IReadOnlyList<DocumentSymbol>?> GetDocumentSymbolsAsync(DocumentSymbolRequest request, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(request);

		IReadOnlyList<DocumentSymbol>? symbols;

		try
		{
			// The server sees the bound document path.
			symbols = await _intelliSenseProvider
				.GetDocumentSymbolsAsync(new DocumentSymbolRequest(_documentUri, request.DocumentText), cancellationToken)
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

		// No answer from the server: the outline keeps its last snapshot, as it does for a failed request.
		if (symbols is null)
			return _lastSymbols;

		_lastSymbols = symbols;

		return symbols;
	}
}
