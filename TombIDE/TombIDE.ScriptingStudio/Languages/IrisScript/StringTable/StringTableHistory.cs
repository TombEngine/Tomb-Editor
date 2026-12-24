using Nickelony.CodeKit.Documents.Views.History;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.Undo;
using System;

namespace TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;

/// <summary>
/// Puts the changes of the string table in the undo history of its document.
/// </summary>
/// <remarks>
/// <para>
/// Every text editor of a document has a recorder that mirrors its undo stack into the history, and the first one holds the recording. The string table
/// has no editor engine, so it joins the same line with a lease and, while it holds the recording, records each text change of the document as a text
/// entry: its own changes and the ones that another view published (the store refreshed this view with them). While another view holds the recording,
/// that view records them, and this one stays quiet, so a change is never recorded twice. A change an undo or a redo makes is never recorded.
/// </para>
/// </remarks>
internal sealed class StringTableHistory : IDisposable
{
	private readonly DocumentHistoryTracker _histories;
	private readonly StringTableDocumentView _document;
	private readonly DocumentRecordingLease _lease;

	/// <summary>
	/// Initializes a new instance of the <see cref="StringTableHistory"/> class.
	/// </summary>
	/// <param name="histories">The histories of the documents.</param>
	/// <param name="document">The view of the document, which says which one it is.</param>
	/// <param name="documentUri">The document at the time of the open.</param>
	public StringTableHistory(DocumentHistoryTracker histories, StringTableDocumentView document, DocumentUri documentUri)
	{
		_histories = histories;
		_document = document;

		// The text that the entries leave in the document is what the view receives, so there is nothing to do when the recording comes to this view.
		_lease = histories.JoinRecording(documentUri, static _ => { });
	}

	/// <summary>
	/// Gets a value indicating whether an undo or a redo of the document is running, so a change of the text that arrives now is its result.
	/// </summary>
	public bool IsUndoRunning
		=> _histories.UndoTracker.RunningEntry is not null;

	/// <summary>
	/// Records a change of the text, when this view holds the recording and no undo or redo is running.
	/// </summary>
	/// <param name="before">The text before the change.</param>
	/// <param name="after">The text after it.</param>
	/// <param name="description">The text of the undo step.</param>
	public void Record(string before, string after, string description)
	{
		if (!_lease.IsRecording || _histories.UndoTracker.RunningEntry is not null || _document.DocumentUri is not { } documentUri)
			return;

		UndoHistory history = _histories.GetOrCreateHistory(documentUri);
		history.Record(new StringTableUndoEntry(_histories, history, description, before, after));
	}

	/// <inheritdoc/>
	public void Dispose()
		=> _lease.Dispose();
}
