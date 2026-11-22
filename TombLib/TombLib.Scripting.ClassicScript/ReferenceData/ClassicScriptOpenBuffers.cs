using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TRNGScriptCompiler;

namespace TombLib.Scripting.ClassicScript.ReferenceData;

/// <summary>
/// The texts of the open documents of one binding, kept as the editor host reports them, and the overlay that the language service and
/// the compiler read instead of the files on disk.
/// </summary>
/// <remarks>
/// <para>
/// The store lives on what the host has already told the binding (a document opened, changed, renamed or closed), so reading the overlay
/// never asks the application anything: it is safe from any thread, and no caller needs the dispatcher of the application. Its lock
/// guards memory only and is never held while another lock is taken, a callback runs or a failure is logged.
/// </para>
/// <para>
/// The overlay is created on demand and reused until a text changes.
/// </para>
/// </remarks>
internal sealed class ClassicScriptOpenBuffers
{
	private readonly object _gate = new();
	private readonly ILogger _logger;
	private readonly Func<IReadOnlyDictionary<string, string>, VirtualFileSystem> _createOverlay;
	private readonly Dictionary<string, OpenDocument> _documents = new(StringComparer.OrdinalIgnoreCase);

	private VirtualFileSystem? _overlay;
	private bool _overlayCurrent = true;

	/// <summary>
	/// Initializes a new instance of the <see cref="ClassicScriptOpenBuffers"/> class.
	/// </summary>
	/// <param name="logger">The logger, or <see langword="null"/> to log nothing.</param>
	public ClassicScriptOpenBuffers(ILogger? logger = null)
		: this(logger, files => new VirtualFileSystem(files))
	{ }

	internal ClassicScriptOpenBuffers(ILogger? logger, Func<IReadOnlyDictionary<string, string>, VirtualFileSystem> createOverlay)
	{
		_logger = logger ?? NullLogger.Instance;
		_createOverlay = createOverlay;
	}

	/// <summary>
	/// Records the text of an open document.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text of the document.</param>
	/// <param name="version">The version of the text, or <see langword="null"/> when the host reports none.</param>
	public void Set(DocumentUri documentUri, string text, long? version)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		lock (_gate)
		{
			// A new version of the same text (a save, a version bump) leaves the overlay as it is.
			if (!_documents.TryGetValue(path, out OpenDocument? existing) || !string.Equals(existing.Text, text, StringComparison.Ordinal))
				_overlayCurrent = false;

			_documents[path] = new OpenDocument(documentUri, text, version);
		}
	}

	/// <summary>
	/// Forgets a document that was closed.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	public void Remove(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		lock (_gate)
		{
			if (_documents.Remove(path))
				_overlayCurrent = false;
		}
	}

	/// <summary>
	/// Tells whether a document is open with exactly this text.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="text">The text.</param>
	/// <returns><see langword="true"/> when the last reported text of the document is <paramref name="text"/>.</returns>
	public bool IsCurrent(DocumentUri documentUri, string text)
	{
		if (documentUri.LocalPath is not { } path)
			return false;

		lock (_gate)
			return _documents.TryGetValue(path, out OpenDocument? existing) && string.Equals(existing.Text, text, StringComparison.Ordinal);
	}

	/// <summary>
	/// Gets the open documents with their texts.
	/// </summary>
	/// <returns>A snapshot of the documents.</returns>
	public IReadOnlyList<OpenDocument> GetDocuments()
	{
		lock (_gate)
			return [.. _documents.Values];
	}

	/// <summary>
	/// Gets the overlay of the open documents.
	/// </summary>
	/// <returns>The overlay, or <see langword="null"/> when no document is open or a path cannot form an overlay.</returns>
	public VirtualFileSystem? GetOverlay()
	{
		VirtualFileSystem? overlay;
		ArgumentException? failure = null;

		lock (_gate)
		{
			if (!_overlayCurrent)
			{
				_overlay = CreateOverlay(_documents.ToDictionary(pair => pair.Key, pair => pair.Value.Text, StringComparer.OrdinalIgnoreCase), out failure);
				_overlayCurrent = true;
			}

			overlay = _overlay;
		}

		LogFailure(failure);

		return overlay;
	}

	/// <summary>
	/// Gets the overlay of the open documents with one document at a text that may be newer than the one reported.
	/// </summary>
	/// <param name="path">The full path of the document.</param>
	/// <param name="text">The current text of the document.</param>
	/// <returns>The overlay, which is created for this call when the text differs from the reported one.</returns>
	public VirtualFileSystem? GetOverlay(string path, string text)
	{
		Dictionary<string, string>? documents = null;

		lock (_gate)
		{
			if (!_documents.TryGetValue(path, out OpenDocument? existing) || !string.Equals(existing.Text, text, StringComparison.Ordinal))
				documents = _documents.ToDictionary(pair => pair.Key, pair => pair.Value.Text, StringComparer.OrdinalIgnoreCase);
		}

		// The reported text is the one the shared overlay has.
		if (documents is null)
			return GetOverlay();

		documents[path] = text;

		VirtualFileSystem? overlay = CreateOverlay(documents, out ArgumentException? failure);

		LogFailure(failure);

		return overlay;
	}

	private VirtualFileSystem? CreateOverlay(Dictionary<string, string> documents, out ArgumentException? failure)
	{
		failure = null;

		if (documents.Count == 0)
			return null;

		try
		{
			return _createOverlay(documents);
		}
		catch (ArgumentException exception)
		{
			// A path no file can have is no part of the project; the files are read from the disk instead.
			failure = exception;

			return null;
		}
	}

	private void LogFailure(ArgumentException? failure)
	{
		if (failure is not null)
			_logger.LogWarning(failure, "The unsaved text of the open documents could not form an overlay, so the project is read from disk.");
	}

	/// <summary>
	/// An open document.
	/// </summary>
	/// <param name="Uri">The document.</param>
	/// <param name="Text">The text the host last reported.</param>
	/// <param name="Version">The version of the text, or <see langword="null"/>.</param>
	public sealed record OpenDocument(DocumentUri Uri, string Text, long? Version);
}
