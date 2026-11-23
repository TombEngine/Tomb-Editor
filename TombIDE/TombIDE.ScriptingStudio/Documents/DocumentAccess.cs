using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What the language modules, the builders and the automations see of the documents (plan T35): the current text of any file, open or closed, and
/// the unsaved text of the open ones.
/// </summary>
/// <remarks>
/// <para>
/// The documents depend on the language registry (the language of a file decides how its tab opens), and the language modules depend on the documents
/// (the diagnostics read the open buffers), so the modules take this small object instead of the session: the session attaches itself when it is
/// created. Nothing here is available before that, and the answers are empty until it is.
/// </para>
/// <para>
/// The unsaved text is read from the editors, which belong to the UI thread; the calls that read them say so.
/// </para>
/// </remarks>
internal sealed class DocumentAccess(IUiDispatcher dispatcher) : IDocumentSnapshotSource
{
	private DocumentSession? _session;

	/// <summary>
	/// Connects the access to the session of the project.
	/// </summary>
	/// <param name="session">The session; its documents are the ones that this object reads.</param>
	public void Attach(DocumentSession session)
	{
		ArgumentNullException.ThrowIfNull(session);

		_session = session;
	}

	/// <summary>
	/// Gets the unsaved text of the open documents, keyed by full path. It includes text that an editor did not publish to the store yet, and leaves out
	/// the open documents that equal their file. It belongs to the UI thread.
	/// </summary>
	/// <returns>The text of every open document with unsaved changes.</returns>
	public IReadOnlyDictionary<string, string> GetOpenBuffers()
	{
		var buffers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		if (_session is not { } session)
			return buffers;

		foreach (ScriptEditorView view in session.Views)
		{
			if (view.DocumentUri is { LocalPath: { } path } documentUri && session.IsModified(documentUri))
				buffers[path] = view.Editor.Document.Text;
		}

		return buffers;
	}

	/// <summary>
	/// Gets the text of a document that is open: the editor text when an editor shows it (it can lead the store by the publish delay), else the store.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns>The text, or <see langword="null"/> when the document is not open.</returns>
	/// <exception cref="InvalidOperationException">The caller is not on the UI thread, which owns the editors: a caller of another thread uses <see cref="TryGetOpenTextAsync"/>, which never blocks a thread on the UI.</exception>
	public string? TryGetOpenText(DocumentUri documentUri)
	{
		dispatcher.VerifyAccess();

		return documentUri.LocalPath is { } path ? TryGetOpenText(Path.GetFullPath(path)) : null;
	}

	/// <summary>
	/// Gets the text of a document that is open, from whichever thread asks: the work runs on the UI thread and the caller awaits it.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns>The text, or <see langword="null"/> when the document is not open.</returns>
	public async Task<string?> TryGetOpenTextAsync(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return null;

		string fullPath = Path.GetFullPath(path);

		if (dispatcher.CheckAccess())
			return TryGetOpenText(fullPath);

		string? open = null;

		await dispatcher.InvokeAsync(() => open = TryGetOpenText(fullPath)).ConfigureAwait(false);

		return open;
	}

	// The editor text goes first: it is what the user sees, and the store may lag behind the typing by the publish delay. One path is looked up directly (the
	// workspace diagnostics of a language server call this once for each file it reports, so it never copies the text of the other open documents).
	private string? TryGetOpenText(string fullPath)
	{
		if (_session is not { } session)
			return null;

		var documentUri = DocumentUri.FromLocalPath(fullPath);

		if (session.IsModified(documentUri) && session.Views.FirstOrDefault(view => view.DocumentUri is { } viewUri && session.Identity.Comparer.Equals(viewUri, documentUri)) is { } modified)
			return modified.Editor.Document.Text;

		return session.Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot) ? snapshot.Content : null;
	}

	/// <inheritdoc/>
	public async Task<ITextSnapshot?> GetSnapshotAsync(string filePath, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

		string fullPath = Path.GetFullPath(filePath);

		// The editors belong to the UI thread and an integration reads from whichever thread its continuation runs on, so the open text is read there (awaited,
		// so a caller that waits on this thread cannot deadlock it).
		string? open = null;

		if (dispatcher.CheckAccess())
			open = TryGetOpenText(fullPath);
		else
			await dispatcher.InvokeAsync(() => open = TryGetOpenText(fullPath)).ConfigureAwait(false);

		if (open is not null)
			return new StringTextSnapshot(open);

		try
		{
			byte[] bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(true);

			return new StringTextSnapshot(TextFileCodec.Decode(bytes, DocumentFormats.Candidates, out _, out _));
		}
		catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
		{
			return null;
		}
	}
}
