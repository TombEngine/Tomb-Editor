using IrisScript.LanguageService;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.LanguageFeatures.Synchronization;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.IrisScript.ReferenceData;

namespace TombLib.Scripting.IrisScript.Features;

/// <summary>
/// Publishes the semantic tokens of the open IrisScript documents: the exact meaning of each header, command, directive, constant,
/// plugin constant, slot, static object and define, from the language service and the environment of the project.
/// </summary>
/// <remarks>
/// <para>
/// The source learns the texts through <see cref="IDocumentSynchronizationTarget"/>, which the studio's DocumentSynchronizer reports to, and keeps them in
/// the open buffers of the context, which the project files and the links read through; each report computes the tokens of the new text
/// on a pool thread, and only the newest report of a document publishes. A document that the project does not reach is read as a
/// script (see <see cref="IrisScriptProjectContext"/>). A token has the name of its type and modifiers in the legend of the
/// language service; <see cref="IrisScriptSemanticTokenScopes"/> maps them to the scopes of the editor themes. Number and text
/// tokens are not published, because the grammar colors them.
/// </para>
/// <para>
/// Opening a document makes the next request read the files of the project again. Saving one, or a report of
/// <see cref="NotifyFilesChanged"/>, reads them and the environment again now, and when the set of files or the environment is another
/// (so are an edit of the <c>#INCLUDE</c> or <c>File=</c> lines), the tokens of every open document are computed again, and published
/// where they changed.
/// </para>
/// <para>
/// Disposing the source stops it: no later report computes or publishes anything. A raise that was already under way may still reach a
/// handler.
/// </para>
/// </remarks>
internal sealed class IrisScriptSemanticTokensSource : ISemanticTokensSource, IDocumentSynchronizationTarget, IIrisScriptProjectNotifications, IDisposable
{
	private readonly object _gate = new();
	private readonly IrisScriptProjectContext _context;
	private readonly ILogger _logger;
	private readonly Dictionary<string, Published> _published = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, long> _latest = new(StringComparer.OrdinalIgnoreCase);

	private long _generation;
	private int _refreshPending;
	private bool _disposed;

	public IrisScriptSemanticTokensSource(IrisScriptProjectContext context, ILogger? logger = null)
	{
		_context = context;
		_logger = logger ?? NullLogger.Instance;

		_context.ProjectChanged += OnProjectChanged;
	}

	/// <inheritdoc/>
	public event EventHandler<SemanticTokensChangedEventArgs>? SemanticTokensChanged;

	/// <summary>
	/// Gets the number of documents whose text the source holds in the open buffers of its context.
	/// </summary>
	internal int OpenDocumentCount => _context.Buffers.GetDocuments().Count;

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
		_context.Buffers.Set(documentUri, documentText, documentVersion);
		_context.InvalidateProjectFiles();

		Update(documentUri, documentText, documentVersion, onlyIfChanged: false);
	}

	/// <inheritdoc/>
	public void UpdateDocument(DocumentUri documentUri, string documentText, long? documentVersion = null)
	{
		_context.Buffers.Set(documentUri, documentText, documentVersion);

		Update(documentUri, documentText, documentVersion, onlyIfChanged: false);
	}

	/// <inheritdoc/>
	public void RenameDocument(DocumentUri oldDocumentUri, DocumentUri newDocumentUri, string documentText, long? documentVersion = null)
	{
		CloseDocument(oldDocumentUri);

		_context.Buffers.Set(newDocumentUri, documentText, documentVersion);
		_context.InvalidateProjectFiles();

		Update(newDocumentUri, documentText, documentVersion, onlyIfChanged: false);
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

		_context.Buffers.Remove(documentUri);
		_context.Forget(documentUri);
	}

	/// <inheritdoc/>
	public void MarkDocumentSaved(DocumentUri documentUri)
	{
		_context.InvalidateProjectFiles();

		ScheduleRefresh();
	}

	/// <inheritdoc/>
	public void NotifyFilesChanged(IEnumerable<string> paths)
	{
		if (!paths.Any())
			return;

		_context.InvalidateProjectFiles();

		ScheduleRefresh();
	}

	/// <summary>
	/// Stops the source: no later report computes or publishes anything.
	/// </summary>
	public void Dispose()
	{
		lock (_gate)
		{
			_disposed = true;

			_published.Clear();
			_latest.Clear();
		}

		_context.ProjectChanged -= OnProjectChanged;
	}

	/// <summary>
	/// Gets the semantic tokens of a text now, on the calling thread.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <returns>The tokens, none when the document is not a local file.</returns>
	public IReadOnlyList<SemanticToken> GetTokens(DocumentUri documentUri, string text)
	{
		if (_context.GetDocument(documentUri, text) is not { } parsed)
			return [];

		IReadOnlyList<IrisScriptSemanticToken> tokens = _context.Service.GetSemanticTokens(parsed.Document, _context.Reference.Environment);
		var result = new List<SemanticToken>(tokens.Count);

		foreach (IrisScriptSemanticToken token in tokens)
		{
			if (token.Type is IrisScriptTokenType.Number or IrisScriptTokenType.Text)
				continue;

			TextRange range = parsed.GetRange(token.Range);

			if (!range.IsEmpty)
				result.Add(new SemanticToken(range, IrisScriptSemanticTokenLegend.TokenTypes[(int)token.Type], GetModifiers(token.Modifiers)));
		}

		return result;
	}

	// Computes the tokens on a pool thread, so typing waits for nothing; a report that a newer one overtook publishes nothing. A report
	// that only recomputes (the project changed) is skipped for a document that was closed meanwhile, and publishes only what changed.
	private void Update(DocumentUri documentUri, string text, long? version, bool onlyIfChanged)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		long generation;

		lock (_gate)
		{
			if (_disposed)
				return;

			// A recompute works from a snapshot of the open documents. It yields to a document that was closed, and to one that a newer
			// report changed since (that report computes it), so a stale text never overtakes a newer one.
			if (onlyIfChanged && (!_latest.ContainsKey(path) || !_context.Buffers.IsCurrent(documentUri, text)))
				return;

			_latest[path] = generation = ++_generation;
		}

		_ = Task.Run(() => Compute(documentUri, path, text, version, generation, onlyIfChanged));
	}

	private void Compute(DocumentUri documentUri, string path, string text, long? version, long generation, bool onlyIfChanged)
	{
		try
		{
			if (!IsLatest(path, generation))
				return;

			IReadOnlyList<SemanticToken> tokens = GetTokens(documentUri, text);
			bool publish = false;

			lock (_gate)
			{
				if (!_disposed && _latest.TryGetValue(path, out long latest) && latest == generation)
				{
					if (!onlyIfChanged || !_published.TryGetValue(path, out Published? previous) || previous.Version != version || !previous.Tokens.SequenceEqual(tokens))
					{
						_published[path] = new Published(tokens, version);
						publish = true;
					}
				}
			}

			if (publish)
				SemanticTokensChanged?.Invoke(this, new SemanticTokensChangedEventArgs(documentUri, tokens, version));
		}
		catch (Exception exception)
		{
			// A failure of one report must not stop the next one; the previous tokens stay on show.
			_logger.LogWarning(exception, "The semantic tokens of '{Path}' could not be computed.", path);
		}
		finally
		{
			ForgetIfClosed(documentUri, path);
		}
	}

	// The parse of a document that was closed while its report ran must not stay in the context.
	private void ForgetIfClosed(DocumentUri documentUri, string path)
	{
		bool open;

		lock (_gate)
			open = _latest.ContainsKey(path);

		if (!open)
			_context.Forget(documentUri);
	}

	private bool IsLatest(string path, long generation)
	{
		lock (_gate)
			return !_disposed && _latest.TryGetValue(path, out long latest) && latest == generation;
	}

	// Reads the files of the project and the environment on a pool thread; reports that arrive while one is queued share it.
	private void ScheduleRefresh()
	{
		if (Interlocked.Exchange(ref _refreshPending, 1) == 1)
			return;

		_ = Task.Run(() =>
		{
			Volatile.Write(ref _refreshPending, 0);

			try
			{
				if (!IsDisposed())
					_context.Refresh();
			}
			catch (Exception exception)
			{
				_logger.LogWarning(exception, "The files of the IrisScript project could not be read again.");
			}
		});
	}

	private bool IsDisposed()
	{
		lock (_gate)
			return _disposed;
	}

	// The files or the environment of the project changed: every open document may read differently now.
	private void OnProjectChanged(object? sender, EventArgs e)
	{
		foreach (IrisScriptOpenBuffers.OpenDocument document in _context.Buffers.GetDocuments())
			Update(document.Uri, document.Text, document.Version, onlyIfChanged: true);
	}

	private static List<string>? GetModifiers(IrisScriptTokenModifiers modifiers)
	{
		if (modifiers == IrisScriptTokenModifiers.None)
			return null;

		var result = new List<string>(2);

		for (int i = 0; i < IrisScriptSemanticTokenLegend.TokenModifiers.Count; i++)
		{
			if (((int)modifiers & (1 << i)) != 0)
				result.Add(IrisScriptSemanticTokenLegend.TokenModifiers[i]);
		}

		return result;
	}

	private sealed record Published(IReadOnlyList<SemanticToken> Tokens, long? Version);
}
