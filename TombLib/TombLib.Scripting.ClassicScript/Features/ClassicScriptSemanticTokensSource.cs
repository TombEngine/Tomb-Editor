using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TRNGScriptCompiler.LanguageService;

namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Publishes the semantic tokens of the open ClassicScript documents: the exact meaning of each header, command, directive, constant,
/// plugin constant, slot, static object and define, from the language service and the environment of the project.
/// </summary>
/// <remarks>
/// <para>
/// The source learns the texts through <see cref="IDocumentSynchronizationTarget"/>, which the editor host reports to; each report
/// computes the tokens of the new text on a pool thread, and only the newest report of a document publishes. A document that is not a
/// file of the project gets none. A token has the name of its type and modifiers in the legend of the language service;
/// <see cref="ClassicScriptSemanticTokenScopes"/> maps them to the scopes of the editor themes. Number and text tokens are not
/// published, because the grammar colours them.
/// </para>
/// <para>
/// Opening, saving or renaming a document also makes the next request read the files of the project again, so a changed include
/// graph is seen.
/// </para>
/// </remarks>
internal sealed class ClassicScriptSemanticTokensSource : ISemanticTokensSource, IDocumentSynchronizationTarget
{
	private readonly object _gate = new();
	private readonly ClassicScriptProjectContext _context;
	private readonly ILogger _logger;
	private readonly Dictionary<string, Published> _published = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, long> _latest = new(StringComparer.OrdinalIgnoreCase);

	private long _generation;

	public ClassicScriptSemanticTokensSource(ClassicScriptProjectContext context, ILogger? logger = null)
	{
		_context = context;
		_logger = logger ?? NullLogger.Instance;
	}

	/// <inheritdoc/>
	public event EventHandler<SemanticTokensUpdatedEventArgs>? SemanticTokensUpdated;

	/// <inheritdoc/>
	public SemanticTokensSnapshot GetSemanticTokens(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return SemanticTokensSnapshot.Empty;

		lock (_gate)
		{
			return _published.TryGetValue(path, out Published? published)
				? new SemanticTokensSnapshot(published.Tokens, published.Version)
				: SemanticTokensSnapshot.Empty;
		}
	}

	/// <inheritdoc/>
	public void OpenDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
	{
		_context.InvalidateProjectFiles();

		Update(documentUri, documentText, documentVersion);
	}

	/// <inheritdoc/>
	public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
		=> Update(documentUri, documentText, documentVersion);

	/// <inheritdoc/>
	public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null)
	{
		CloseDocument(oldDocumentUri);

		_context.InvalidateProjectFiles();

		Update(newDocumentUri, documentText, documentVersion);
	}

	/// <inheritdoc/>
	public void CloseDocument(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		lock (_gate)
		{
			_published.Remove(path);
			_latest.Remove(path);
		}

		_context.Forget(documentUri);
	}

	/// <inheritdoc/>
	public void SaveDocument(DocumentUri documentUri)
		=> _context.InvalidateProjectFiles();

	// Computes the tokens on a pool thread, so typing waits for nothing; a report that a newer one overtook publishes nothing.
	private void Update(DocumentUri documentUri, string text, long? version)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		long generation;

		lock (_gate)
			_latest[path] = generation = ++_generation;

		_ = Task.Run(() => Compute(documentUri, path, text, version, generation));
	}

	private void Compute(DocumentUri documentUri, string path, string text, long? version, long generation)
	{
		try
		{
			if (!IsLatest(path, generation))
				return;

			IReadOnlyList<SemanticToken> tokens = GetTokens(documentUri, text);

			lock (_gate)
			{
				if (!_latest.TryGetValue(path, out long latest) || latest != generation)
					return;

				_published[path] = new Published(tokens, version);
			}

			SemanticTokensUpdated?.Invoke(this, new SemanticTokensUpdatedEventArgs(documentUri, tokens, version));
		}
		catch (Exception exception)
		{
			// A failure of one report must not stop the next one; the previous tokens stay on show.
			_logger.LogWarning(exception, "The semantic tokens of '{Path}' could not be computed.", path);
		}
	}

	/// <summary>
	/// Gets the semantic tokens of a text now, on the calling thread.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <returns>The tokens, none when the document is not a file of the project.</returns>
	public IReadOnlyList<SemanticToken> GetTokens(DocumentUri documentUri, string text)
	{
		if (_context.GetDocument(documentUri, text) is not { } parsed)
			return [];

		IReadOnlyList<ClassicScriptSemanticToken> tokens = _context.Service.GetSemanticTokens(parsed.Document, _context.Reference.Environment);
		var result = new List<SemanticToken>(tokens.Count);

		foreach (ClassicScriptSemanticToken token in tokens)
		{
			if (token.Type is ClassicScriptTokenType.Number or ClassicScriptTokenType.Text)
				continue;

			TextRange range = parsed.GetRange(token.Range);

			if (!range.IsEmpty)
				result.Add(new SemanticToken(range, ClassicScriptSemanticTokenLegend.TokenTypes[(int)token.Type], GetModifiers(token.Modifiers)));
		}

		return result;
	}

	private bool IsLatest(string path, long generation)
	{
		lock (_gate)
			return _latest.TryGetValue(path, out long latest) && latest == generation;
	}

	private static List<string>? GetModifiers(ClassicScriptTokenModifiers modifiers)
	{
		if (modifiers == ClassicScriptTokenModifiers.None)
			return null;

		var result = new List<string>(2);

		for (int i = 0; i < ClassicScriptSemanticTokenLegend.TokenModifiers.Count; i++)
		{
			if (((int)modifiers & (1 << i)) != 0)
				result.Add(ClassicScriptSemanticTokenLegend.TokenModifiers[i]);
		}

		return result;
	}

	private sealed record Published(IReadOnlyList<SemanticToken> Tokens, long? Version);
}
