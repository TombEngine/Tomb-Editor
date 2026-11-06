#nullable enable

using System;
using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Failures;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Editor.Wpf.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Editing;
using TombIDE.ScriptingStudio.Workspace;
using TombLib.Scripting.UI.Editing;

namespace TombIDE.ScriptingStudio.TextEditing;

/// <summary>
/// Projects a workspace document into an AvalonEdit text editor, publishing edits and
/// acknowledging store mutations while keeping the editor's document as the local view.
/// </summary>
internal sealed class TextEditorWorkspaceView : IDocumentDeleteLeaseView, ITextEditTarget, ITextEditVersionSource, IWorkspaceScriptView, IWorkspaceViewPendingEdits
{
	private readonly ICSharpCode.AvalonEdit.TextEditor _editor;
	private readonly IAvalonEditWorkspaceViewHost _host;
	private readonly TextEditorEditTarget _editTarget;
	private readonly string _projectionId = Guid.NewGuid().ToString("N");
	private string _text;
	private string _documentId = string.Empty;
	private DocumentKey? _documentKey;
	private TextFileFormat _fileFormat;
	private long _version;
	private int _suppressionDepth;
	private bool _hasPendingEdits;
	private bool _hasConflict;
	private int _deleteLeaseDepth;
	private bool _wasReadOnly;

	/// <summary>
	/// Initializes a new instance of the <see cref="TextEditorWorkspaceView"/> class.
	/// </summary>
	/// <param name="editor">The AvalonEdit editor to project into.</param>
	/// <param name="host">The host adapter exposing the editor's workspace state.</param>
	public TextEditorWorkspaceView(ICSharpCode.AvalonEdit.TextEditor editor, IAvalonEditWorkspaceViewHost host)
	{
		_editor = editor ?? throw new ArgumentNullException(nameof(editor));
		_host = host ?? throw new ArgumentNullException(nameof(host));
		_editTarget = new TextEditorEditTarget(editor);
		_text = editor.Text;
		_host.ActiveEditTarget = this;
		_editor.Document.Changed += EditorDocument_Changed;
	}

	/// <inheritdoc/>
	public event EventHandler<ApplyRequestedEventArgs>? ApplyRequested;

	/// <inheritdoc/>
	public string ViewId => _projectionId;

	/// <inheritdoc/>
	public string DocumentId => _documentId;

	/// <inheritdoc/>
	public DocumentKey? DocumentKey => _documentKey;

	/// <inheritdoc/>
	public bool HasPendingEdits => _hasPendingEdits;

	/// <inheritdoc/>
	public bool HasConflict => _hasConflict;

	/// <inheritdoc/>
	public string Text => _text;

	/// <inheritdoc/>
	public long Version => _version;

	/// <inheritdoc/>
	public long CaptureVersion() => _version;

	/// <inheritdoc/>
	public void Apply(PreparedTextEdits edits)
	{
		ArgumentNullException.ThrowIfNull(edits);
		if (edits.Operations.Count == 0)
			return;

		using (IDisposable suppression = BeginSuppression())
			_editTarget.Apply(edits);

		_host.ProcessContentChange(_text);
		PublishCurrentContent(_text);
	}

	/// <inheritdoc/>
	public DocumentViewOpenResult Open(DocumentSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (_documentKey is not null)
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.AlreadyOpen);

		if (_hasPendingEdits || _hasConflict)
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.Unavailable);

		try
		{
			ApplyAttachSnapshot(snapshot);
			SetViewState(snapshot);
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.Opened);
		}
		catch (Exception exception)
		{
			ClearActiveEditTarget();
			return new DocumentViewOpenResult(
				DocumentViewOpenOutcome.Unavailable,
				new DocumentOperationFailure("OpenFailed", exception.Message, exception));
		}
	}

	/// <inheritdoc/>
	public DocumentViewRefreshResult Refresh(DocumentSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (_documentKey is null)
			return new DocumentViewRefreshResult(
				DocumentViewRefreshOutcome.Failed,
				new DocumentOperationFailure("ViewNotAttached", "The view is not attached."));

		if (snapshot.DocumentKey != _documentKey
			|| !string.Equals(snapshot.DocumentId, _documentId, StringComparison.Ordinal))
		{
			_hasConflict = true;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);
		}

		if (snapshot.Version < _version)
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);

		if (_hasPendingEdits || _hasConflict)
		{
			_hasConflict = true;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);
		}

		try
		{
			ApplyRefreshedSnapshot(snapshot);
			SetViewState(snapshot);
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.Refreshed);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return new DocumentViewRefreshResult(
				DocumentViewRefreshOutcome.Failed,
				new DocumentOperationFailure("ViewRefreshFailed", exception.Message, exception));
		}
	}

	/// <inheritdoc/>
	public DocumentViewRefreshResult DiscardPendingEdits(DocumentSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (_documentKey is null
			|| snapshot.DocumentKey != _documentKey
			|| !string.Equals(snapshot.DocumentId, _documentId, StringComparison.Ordinal))
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);

		try
		{
			if (!string.Equals(Text, snapshot.Content, StringComparison.Ordinal))
				_host.ApplyAuthoritativeContent(snapshot.DisplayPath, snapshot.Content);

			_text = snapshot.Content;
			_fileFormat = snapshot.FileFormat;
			_version = snapshot.Version;
			_hasPendingEdits = false;
			_hasConflict = false;
			_host.RecordPersistedContent(snapshot.Content);
			_host.IsContentChanged = snapshot.IsDirty;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.Refreshed);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return new DocumentViewRefreshResult(
				DocumentViewRefreshOutcome.Failed,
				new DocumentOperationFailure("ViewDiscardFailed", exception.Message, exception));
		}
	}

	/// <inheritdoc/>
	public DocumentViewIdentityResult AcknowledgeIdentity(DocumentViewIdentityChange change)
	{
		ArgumentNullException.ThrowIfNull(change);

		if (_documentKey is null
			|| _documentKey != change.OldDocumentKey
			|| !string.Equals(_documentId, change.OldDocumentId, StringComparison.Ordinal))
			return new DocumentViewIdentityResult(
				DocumentViewIdentityOutcome.Failed,
				new DocumentOperationFailure("ViewIdentityMismatch", "The view is not attached to the expected document identity."));

		try
		{
			_host.FilePath = change.Snapshot.DisplayPath;
			SetViewState(change.Snapshot);
			_hasPendingEdits = false;
			_hasConflict = false;
			return new DocumentViewIdentityResult(DocumentViewIdentityOutcome.Updated);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return new DocumentViewIdentityResult(
				DocumentViewIdentityOutcome.Failed,
				new DocumentOperationFailure("ViewIdentityUpdateFailed", exception.Message, exception));
		}
	}

	/// <inheritdoc/>
	public DocumentViewDeleteLeaseResult EnterDeleteLease()
	{
		try
		{
			// The first lease saves the read-only state and sets it; the last release restores it.
			if (_deleteLeaseDepth == 0)
			{
				_wasReadOnly = _editor.IsReadOnly;
				_editor.IsReadOnly = true;
			}

			_deleteLeaseDepth++;
			return new DocumentViewDeleteLeaseResult(DocumentViewDeleteLeaseOutcome.Entered);
		}
		catch (Exception exception)
		{
			return new DocumentViewDeleteLeaseResult(
				DocumentViewDeleteLeaseOutcome.Failed,
				new DocumentOperationFailure("DeleteBarrierUpdateFailed", exception.Message, exception));
		}
	}

	/// <inheritdoc/>
	public DocumentViewDeleteLeaseResult ReleaseDeleteLease()
	{
		if (_deleteLeaseDepth == 0)
			return new DocumentViewDeleteLeaseResult(DocumentViewDeleteLeaseOutcome.Released);

		try
		{
			if (_deleteLeaseDepth == 1)
				_editor.IsReadOnly = _wasReadOnly;

			_deleteLeaseDepth--;
			return new DocumentViewDeleteLeaseResult(DocumentViewDeleteLeaseOutcome.Released);
		}
		catch (Exception exception)
		{
			return new DocumentViewDeleteLeaseResult(
				DocumentViewDeleteLeaseOutcome.Failed,
				new DocumentOperationFailure("DeleteBarrierUpdateFailed", exception.Message, exception));
		}
	}

	/// <inheritdoc/>
	public DocumentViewApplyResult AcknowledgeApply(DocumentMutationResult result)
	{
		ArgumentNullException.ThrowIfNull(result);

		if (_documentKey is null)
			return new DocumentViewApplyResult(
				DocumentViewApplyOutcome.Failed,
				new DocumentOperationFailure("ViewNotAttached", "The view is not attached."));

		if (result.Outcome is not (DocumentMutationOutcome.Changed or DocumentMutationOutcome.NoChange)
			|| result.Snapshot is null)
		{
			_hasConflict = true;
			return StaleApply();
		}

		try
		{
			if (result.RequestedIdentity.DocumentKey != _documentKey
				|| !string.Equals(result.RequestedIdentity.DocumentId, _documentId, StringComparison.Ordinal))
			{
				_hasConflict = true;
				return StaleApply();
			}

			if (!string.Equals(Text, result.Snapshot.Content, StringComparison.Ordinal))
				ApplyRefreshedSnapshot(result.Snapshot);

			SetViewState(result.Snapshot);
			_hasPendingEdits = false;
			_hasConflict = false;
			return new DocumentViewApplyResult(DocumentViewApplyOutcome.Applied);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return new DocumentViewApplyResult(
				DocumentViewApplyOutcome.Failed,
				new DocumentOperationFailure("ViewAcknowledgeFailed", exception.Message, exception));
		}
	}

	// A view that cannot take the store's answer as its state reports the apply as failed, so the coordinator treats it as unsynchronized.
	private static DocumentViewApplyResult StaleApply()
		=> new(DocumentViewApplyOutcome.Failed, new DocumentOperationFailure("ViewStale", "The view is stale or conflicted."));

	/// <inheritdoc/>
	public void Close()
	{
		// A closed view gives the editor back its read-only state whatever number of leases it still holds.
		if (_deleteLeaseDepth > 0)
		{
			_deleteLeaseDepth = 1;
			ReleaseDeleteLease();
		}

		_editor.Document.Changed -= EditorDocument_Changed;
		ClearActiveEditTarget();

		_documentId = string.Empty;
		_documentKey = null;
		_version = 0;
		_hasPendingEdits = false;
		_hasConflict = false;
	}

	private void EditorDocument_Changed(object? sender, DocumentChangeEventArgs e)
	{
		_text = ApplyDocumentChange(_text, e);

		if (_suppressionDepth > 0 || _documentKey is null)
			return;

		_host.ProcessContentChange(_text);
		PublishCurrentContent(_text);
	}

	private void PublishCurrentContent(string content)
	{
		if (_documentKey is null)
			return;

		_hasPendingEdits = true;
		_host.IsContentChanged = true;
		ApplyRequested?.Invoke(
			this,
			new ApplyRequestedEventArgs(
				new DocumentReplaceRequest(
					new(_documentKey.Value, _documentId, _version),
					content,
					_fileFormat)));
	}

	private void ApplyAttachSnapshot(DocumentSnapshot snapshot)
	{
		using IDisposable suppression = BeginSuppression();
		TextWorkspaceEditSelectionState selectionState = TextWorkspaceEditSelectionState.Capture(_editor, _host.FilePath ?? snapshot.DisplayPath);

		if (string.Equals(Text, snapshot.Content, StringComparison.Ordinal))
			_host.ApplyAuthoritativeBaseline(snapshot.DisplayPath, snapshot.Content);
		else
			_host.ApplyAuthoritativeContent(snapshot.DisplayPath, snapshot.Content);

		RestoreSelectionState(selectionState);
		_text = snapshot.Content;
	}

	private void ApplyRefreshedSnapshot(DocumentSnapshot snapshot)
	{
		using IDisposable suppression = BeginSuppression();
		TextWorkspaceEditSelectionState selectionState = TextWorkspaceEditSelectionState.Capture(_editor, _host.FilePath ?? snapshot.DisplayPath);

		_host.FilePath = snapshot.DisplayPath;
		if (!string.Equals(Text, snapshot.Content, StringComparison.Ordinal))
			_editor.Text = snapshot.Content;
		_host.ApplyAuthoritativeBaseline(snapshot.DisplayPath, snapshot.Content);

		RestoreSelectionState(selectionState);
		_text = snapshot.Content;
	}

	private void SetViewState(DocumentSnapshot snapshot)
	{
		_documentId = snapshot.DocumentId;
		_documentKey = snapshot.DocumentKey;
		_fileFormat = snapshot.FileFormat;
		_version = snapshot.Version;
		_host.RecordPersistedContent(snapshot.Content);
		_host.IsContentChanged = snapshot.IsDirty;
	}

	private void RestoreSelectionState(TextWorkspaceEditSelectionState selectionState)
	{
		int documentLength = _editor.Document.TextLength;
		int selectionStart = Math.Clamp(selectionState.SelectionStart, 0, documentLength);
		int selectionEnd = Math.Clamp(selectionState.SelectionEnd, 0, documentLength);
		int caretOffset = Math.Clamp(selectionState.CaretOffset, 0, documentLength);

		if (selectionEnd < selectionStart)
			(selectionStart, selectionEnd) = (selectionEnd, selectionStart);

		_editor.Select(selectionStart, selectionEnd - selectionStart);
		_editor.CaretOffset = caretOffset;
	}

	private void ClearActiveEditTarget()
	{
		if (ReferenceEquals(_host.ActiveEditTarget, this))
			_host.ActiveEditTarget = null;
	}

	private static string ApplyDocumentChange(string text, DocumentChangeEventArgs change)
	{
		string insertedText = change.InsertedText.Text;
		int newLength = text.Length - change.RemovalLength + insertedText.Length;

		return string.Create(
			newLength,
			(text, change.Offset, change.RemovalLength, insertedText),
			static (destination, state) =>
			{
				state.text.AsSpan(0, state.Offset).CopyTo(destination);
				state.insertedText.AsSpan().CopyTo(destination[state.Offset..]);
				state.text.AsSpan(state.Offset + state.RemovalLength).CopyTo(
					destination[(state.Offset + state.insertedText.Length)..]);
			});
	}

	private SuppressionScope BeginSuppression()
	{
		_suppressionDepth++;
		return new SuppressionScope(this);
	}

	private sealed class SuppressionScope : IDisposable
	{
		private readonly TextEditorWorkspaceView _projection;
		private bool _disposed;

		public SuppressionScope(TextEditorWorkspaceView view)
		{
			_projection = view;
		}

		public void Dispose()
		{
			if (_disposed)
				return;

			_disposed = true;
			_projection._suppressionDepth--;
		}
	}
}
