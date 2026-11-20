#nullable enable

using Nickelony.CodeKit.Documents.Failures;
using System;
using TombIDE.ScriptingStudio.Editors.ClassicScript.StringEditor;
using TombLib.Scripting.ClassicScript.StringTables;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Documents;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.CodeKit.Documents.Views;

namespace TombIDE.ScriptingStudio.Workspace;

internal sealed class StringEditorWorkspaceView : IDocumentDeleteLeaseView, ITextEditTarget, ITextEditVersionSource, IWorkspaceScriptView, IWorkspaceViewPendingEdits
{
	private readonly StringEditorView _view;
	private readonly string _projectionId = Guid.NewGuid().ToString("N");
	private DocumentUri? _documentUri;
	private DocumentKey? _documentKey;
	private TextFileFormat _fileFormat;
	private long _version;
	private bool _hasPendingEdits;
	private bool _hasConflict;
	private int _deleteLeaseDepth;
	private bool _wasEnabled;

	public StringEditorWorkspaceView(StringEditorView view)
	{
		_view = view ?? throw new ArgumentNullException(nameof(view));
		_view.WorkspaceContentChanged += OnWorkspaceContentChanged;
	}

	public event EventHandler<ApplyRequestedEventArgs>? ApplyRequested;

	public string ViewId => _projectionId;

	public DocumentUri? DocumentUri => _documentUri;

	public DocumentKey? DocumentKey => _documentKey;

	public bool HasPendingEdits => _hasPendingEdits;

	public bool HasConflict => _hasConflict;

	public string Text => _documentKey is null
		? string.Empty
		: _hasPendingEdits ? _view.WorkspacePendingContent : _view.WorkspaceCanonicalContent;

	public long Version => _version;

	public long CaptureVersion() => _version;

	public void Apply(PreparedTextEdits edits)
	{
		ArgumentNullException.ThrowIfNull(edits);
		if (_documentKey is null)
			throw new InvalidOperationException("The string-table view is not attached.");

		string updatedContent = edits.ApplyTo(Text);

		ClassicScriptStringTableParseResult parseResult = _view.ParseWorkspaceContent(
			updatedContent,
			GetParsedNewline(updatedContent));
		if (!parseResult.IsSuccess || parseResult.Model is null)
			throw new InvalidOperationException(parseResult.Diagnostics[0].Message);

		_view.ApplyWorkspaceTable(parseResult.Model);
		_view.SetWorkspacePendingContent(updatedContent);
		OnWorkspaceContentChanged(_view, EventArgs.Empty);
	}

	public ValueTask<DocumentViewOpenResult> OpenAsync(DocumentSnapshot snapshot, CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(Open(snapshot));

	private DocumentViewOpenResult Open(DocumentSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (_documentKey is not null)
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.AlreadyOpen);

		if (_hasPendingEdits || _hasConflict)
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.Unavailable);

		if (!TryParse(snapshot.Content, out ClassicScriptStringTableParseResult? parseResult))
			return new DocumentViewOpenResult(
				DocumentViewOpenOutcome.Unavailable,
				new DocumentOperationFailure("ParseFailed", parseResult.Diagnostics[0].Message));

		try
		{
			_view.ApplyWorkspaceSnapshot(snapshot, parseResult.Model!);
			SetViewState(snapshot);
			return new DocumentViewOpenResult(DocumentViewOpenOutcome.Opened);
		}
		catch (Exception exception)
		{
			return new DocumentViewOpenResult(
				DocumentViewOpenOutcome.Unavailable,
				new DocumentOperationFailure("OpenFailed", exception.Message, exception));
		}
	}

	public ValueTask<DocumentViewRefreshResult> RefreshAsync(DocumentSnapshot snapshot, CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(Refresh(snapshot));

	private DocumentViewRefreshResult Refresh(DocumentSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (_documentKey is null)
			return Failed("ViewNotAttached", "The view is not attached.");

		if (snapshot.DocumentKey != _documentKey
			|| snapshot.DocumentUri != _documentUri)
		{
			_hasConflict = true;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);
		}

		if (snapshot.Version < _version || _hasPendingEdits || _hasConflict)
		{
			_hasConflict = true;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);
		}

		if (!TryParse(snapshot.Content, out ClassicScriptStringTableParseResult? parseResult))
		{
			_hasConflict = true;
			return Failed("ParseFailed", parseResult.Diagnostics[0].Message);
		}

		try
		{
			_view.ApplyWorkspaceSnapshot(snapshot, parseResult.Model!);
			SetViewState(snapshot);
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.Refreshed);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return Failed("RefreshFailed", exception.Message, exception);
		}
	}

	public DocumentViewRefreshResult DiscardPendingEdits(DocumentSnapshot snapshot)
	{
		ArgumentNullException.ThrowIfNull(snapshot);

		if (_documentKey is null
			|| snapshot.DocumentKey != _documentKey
			|| snapshot.DocumentUri != _documentUri)
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.MarkedStale);

		if (!TryParse(snapshot.Content, out ClassicScriptStringTableParseResult? parseResult))
			return Failed("ParseFailed", parseResult.Diagnostics[0].Message);

		try
		{
			_view.ApplyWorkspaceSnapshot(snapshot, parseResult.Model!);
			SetViewState(snapshot);
			_hasPendingEdits = false;
			_hasConflict = false;
			return new DocumentViewRefreshResult(DocumentViewRefreshOutcome.Refreshed);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return Failed("ViewDiscardFailed", exception.Message, exception);
		}
	}

	public ValueTask<DocumentViewIdentityResult> AcknowledgeIdentityAsync(DocumentViewIdentityChange change, CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(AcknowledgeIdentity(change));

	private DocumentViewIdentityResult AcknowledgeIdentity(DocumentViewIdentityChange change)
	{
		ArgumentNullException.ThrowIfNull(change);

		if (_documentKey is null
			|| _documentKey != change.OldDocumentKey
			|| _documentUri != change.OldDocumentUri)
			return new DocumentViewIdentityResult(
				DocumentViewIdentityOutcome.Failed,
				new DocumentOperationFailure("ViewIdentityMismatch", "The view is not attached to the expected document identity."));

		if (!TryParse(change.Snapshot.Content, out ClassicScriptStringTableParseResult? parseResult))
			return new DocumentViewIdentityResult(
				DocumentViewIdentityOutcome.Failed,
				new DocumentOperationFailure("ParseFailed", parseResult.Diagnostics[0].Message));

		try
		{
			_view.ApplyWorkspaceSnapshot(change.Snapshot, parseResult.Model!);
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

	public ValueTask<DocumentViewDeleteLeaseResult> EnterDeleteLeaseAsync(CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(EnterDeleteLease());

	private DocumentViewDeleteLeaseResult EnterDeleteLease()
	{
		try
		{
			// The first lease saves the enabled state and disables the view; the last release restores it.
			if (_deleteLeaseDepth == 0)
			{
				_wasEnabled = _view.IsEnabled;
				_view.IsEnabled = false;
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

	public ValueTask<DocumentViewDeleteLeaseResult> ReleaseDeleteLeaseAsync(CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(ReleaseDeleteLease());

	private DocumentViewDeleteLeaseResult ReleaseDeleteLease()
	{
		if (_deleteLeaseDepth == 0)
			return new DocumentViewDeleteLeaseResult(DocumentViewDeleteLeaseOutcome.Released);

		try
		{
			if (_deleteLeaseDepth == 1)
				_view.IsEnabled = _wasEnabled;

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

	public ValueTask<DocumentViewApplyResult> AcknowledgeApplyAsync(DocumentMutationResult result, CancellationToken cancellationToken = default)
		=> ValueTask.FromResult(AcknowledgeApply(result));

	private DocumentViewApplyResult AcknowledgeApply(DocumentMutationResult result)
	{
		ArgumentNullException.ThrowIfNull(result);

		if (_documentKey is null)
			return FailedApply("ViewNotAttached", "The view is not attached.");

		if (result.Outcome is not (DocumentMutationOutcome.Changed or DocumentMutationOutcome.NoChange)
			|| result.Snapshot is null)
		{
			_hasConflict = true;
			return StaleApply();
		}

		if (result.RequestedIdentity.DocumentKey != _documentKey
			|| result.RequestedIdentity.DocumentUri != _documentUri)
		{
			_hasConflict = true;
			return StaleApply();
		}

		if (!TryParse(result.Snapshot.Content, out ClassicScriptStringTableParseResult? parseResult))
		{
			_hasConflict = true;
			return FailedApply("ParseFailed", parseResult.Diagnostics[0].Message);
		}

		try
		{
			_view.ApplyWorkspaceSnapshot(result.Snapshot, parseResult.Model!);
			SetViewState(result.Snapshot);
			_hasPendingEdits = false;
			_hasConflict = false;
			return new DocumentViewApplyResult(DocumentViewApplyOutcome.Applied);
		}
		catch (Exception exception)
		{
			_hasConflict = true;
			return FailedApply("AcknowledgeFailed", exception.Message, exception);
		}
	}

	public ValueTask CloseAsync(CancellationToken cancellationToken = default)
	{
		Close();
		return ValueTask.CompletedTask;
	}

	private void Close()
	{
		// A closed view gives the view back its enabled state whatever number of leases it still holds.
		if (_deleteLeaseDepth > 0)
		{
			_deleteLeaseDepth = 1;
			ReleaseDeleteLease();
		}

		_view.WorkspaceContentChanged -= OnWorkspaceContentChanged;
		_view.DetachWorkspaceView();
		_documentUri = null;
		_documentKey = null;
		_version = 0;
		_hasPendingEdits = false;
		_hasConflict = false;
	}

	private void OnWorkspaceContentChanged(object? sender, EventArgs e)
	{
		if (_documentKey is null)
			return;

		_hasPendingEdits = true;
		ApplyRequested?.Invoke(
			this,
			new ApplyRequestedEventArgs(
				new DocumentReplaceRequest(
					new(_documentKey.Value, _documentUri!, _version),
					_view.WorkspacePendingContent,
					_fileFormat)));
	}

	private void SetViewState(DocumentSnapshot snapshot)
	{
		_documentUri = snapshot.DocumentUri;
		_documentKey = snapshot.DocumentKey;
		_fileFormat = snapshot.FileFormat;
		_version = snapshot.Version;
	}

	private bool TryParse(
		string content,
		out ClassicScriptStringTableParseResult result)
	{
		result = _view.ParseWorkspaceContent(content, GetParsedNewline(content));
		return result.IsSuccess && result.Model is not null;
	}

	private static string GetParsedNewline(string content)
	{
		int carriageReturnIndex = content.IndexOf('\r');
		int lineFeedIndex = content.IndexOf('\n');
		if (carriageReturnIndex >= 0 && carriageReturnIndex + 1 < content.Length && content[carriageReturnIndex + 1] == '\n')
			return "\r\n";

		if (carriageReturnIndex >= 0 && (lineFeedIndex < 0 || carriageReturnIndex < lineFeedIndex))
			return "\r";

		return "\n";
	}

	private static DocumentViewRefreshResult Failed(
		string code,
		string message,
		Exception? exception = null)
		=> new(
			DocumentViewRefreshOutcome.Failed,
			new DocumentOperationFailure(code, message, exception));

	private static DocumentViewApplyResult FailedApply(
		string code,
		string message,
		Exception? exception = null)
		=> new(
			DocumentViewApplyOutcome.Failed,
			new DocumentOperationFailure(code, message, exception));

	// A view that cannot take the store's answer as its state reports the apply as failed, so the coordinator treats it as unsynchronized.
	private static DocumentViewApplyResult StaleApply()
		=> FailedApply("ViewStale", "The view is stale or conflicted.");
}
