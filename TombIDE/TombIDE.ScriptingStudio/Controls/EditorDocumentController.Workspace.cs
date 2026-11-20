#nullable enable

using Nickelony.CodeKit.Documents.Failures;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TombIDE.ScriptingStudio.Editors;
using TombIDE.ScriptingStudio.Editors.ClassicScript.StringEditor;
using TombIDE.ScriptingStudio.Helpers;
using TombIDE.ScriptingStudio.TextEditing;
using TombIDE.ScriptingStudio.UI;
using TombIDE.ScriptingStudio.Workspace;
using TombIDE.Shared;
using TombIDE.Shared.SharedClasses;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Reloading;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;

namespace TombIDE.ScriptingStudio.Controls;

/// <summary>
/// Implements session restore, file reload, and workspace view attachment for the controller.
/// </summary>
internal sealed partial class EditorDocumentController
{
	public void CheckPreviousSession()
	{
		if (string.IsNullOrWhiteSpace(ScriptRootDirectoryPath) || !Directory.Exists(ScriptRootDirectoryPath))
			return;

		string[] files = Directory.GetFiles(ScriptRootDirectoryPath, $"*{SupportedFormats.Backup}", SearchOption.AllDirectories);

		if (files.Length == 0)
			return;

		DialogResult result = _messageService.ShowConfirmation(
			Strings.Default.AskRestoreSession,
			Strings.Default.RestoreSessionMBT,
			DialogResult.Yes,
			DialogResult.No,
			defaultValue: DialogResult.Yes);

		if (result == DialogResult.Yes)
			RestoreSession(files);
		else if (result == DialogResult.No)
			SharedMethods.DeleteFiles(files);
	}

	// The reload coordinator reads the documents of the manager, so it is created when the first reload is queued.
	private FileReloadCoordinator<DialogResult>? FileReloads
		=> _documentManager is null
			? null
			: _fileReloadCoordinator ??= new FileReloadCoordinator<DialogResult>(_documentManager.Documents, CreateFileReloadHooks());

	public void AddFileToReloadQueue(string filePath)
		=> FileReloads?.QueueFiles([filePath]);

	public void TryRunFileReloadQueue()
	{
		if (FileReloads is not { } fileReloads)
			return;

		// The hooks complete synchronously, so the pass runs to its end on this UI thread before the call returns.
		fileReloads
			.ProcessQueuedFilesAsync()
			.GetAwaiter()
			.GetResult();
		CloseInvalidEditors();
	}

	private FileReloadHooks<DialogResult> CreateFileReloadHooks()
	{
		return new FileReloadHooks<DialogResult>
		{
			DecideReload = (DocumentReloadResult result, CancellationToken _) =>
				Task.FromResult(ShowFileReloadPrompt(result.Snapshot?.DisplayName ?? result.RequestedIdentity.DocumentUri.LocalPath ?? result.RequestedIdentity.DocumentUri.ToString())),
			ReloadDocument = (string filePath, CancellationToken _) => Task.FromResult(ReloadWorkspaceDocument(filePath)),
			ReportReloadFailure = (DocumentReloadResult result, CancellationToken _) =>
			{
				ReportReloadFailure(result);
				return Task.CompletedTask;
			},
			ResolveConflict = (DocumentReloadResult result, DialogResult choice, CancellationToken _) =>
				Task.FromResult(ResolveWorkspaceConflict(result, choice))
		};
	}

	private DialogResult ShowFileReloadPrompt(string filePath)
	{
		return _messageService.ShowConfirmation(
			string.Format(Strings.Default.AskFileReload, filePath),
			Strings.Default.FileReloadMBT,
			DialogResult.Yes,
			DialogResult.No,
			defaultValue: DialogResult.Yes);
	}

	private void RestoreSession(IEnumerable<string> files)
	{
		foreach (string file in files)
		{
			if (!File.Exists(file))
				continue;

			string backupFileContent = ReadBackupFileContent(file);
			string originalFilePath = FileHelper.GetOriginalFilePathFromBackupFile(file);

			OpenFile(originalFilePath);

			if (_documentManager is null
				|| !TryGetWorkspaceSnapshot(originalFilePath, out DocumentSnapshot? snapshot)
				|| snapshot is null)
			{
				if (_currentEditor is not null)
					_currentEditor.Content = backupFileContent;

				continue;
			}

			if (snapshot.IsDirty)
				continue;

			DocumentViewCoordinatorDocumentResult<DocumentMutationResult> replacement = _documentManager
				.ReplaceAsync(new DocumentReplaceRequest(
					new(snapshot.DocumentKey, snapshot.DocumentUri, snapshot.Version),
					backupFileContent,
					snapshot.FileFormat))
				.GetAwaiter()
				.GetResult();
			if (replacement.StoreResult?.Outcome is not (DocumentMutationOutcome.Changed or DocumentMutationOutcome.NoChange))
				System.Diagnostics.Debug.WriteLine(
					$"Unable to restore backup for '{originalFilePath}': {replacement.StoreResult?.Outcome.ToString() ?? "blocked by a view"}.");
		}
	}

	private string ReadBackupFileContent(string filePath)
	{
		if (_workspaceFileSystem is null)
			return File.ReadAllText(filePath);

		FileReadResult result = _workspaceFileSystem
			.ReadAsync(filePath, CancellationToken.None)
			.GetAwaiter()
			.GetResult();
		if (result.RawBytes is ReadOnlyMemory<byte> rawBytes)
			return TextFileCodec.Decode(rawBytes.Span, [TextEncoding.Utf8], out _, out _);

		return result.Content;
	}

	private DocumentReloadResult ReloadWorkspaceDocument(string filePath)
	{
		if (!TryGetWorkspaceSnapshot(filePath, out DocumentSnapshot? snapshot) || snapshot is null)
			return new DocumentReloadResult(
				DocumentReloadOutcome.DocumentNotFound,
				new DocumentRequestIdentity(new DocumentKey(Guid.Empty), DocumentUri.FromLocalPath(filePath), 0),
				null);

		var request = new DocumentReloadRequest(
			new(snapshot.DocumentKey, snapshot.DocumentUri, snapshot.Version));

		DocumentViewCoordinatorDocumentResult<DocumentReloadResult> reload = _documentManager!
			.ReloadAsync(request)
			.GetAwaiter()
			.GetResult();

		// The reload coordinator consumes store-level results. Attached views that blocked the reload
		// report no store result; mapping that to a non-reloaded status makes the coordinator report
		// the failure, which is the desired outcome for a view-blocked reload.
		return reload.StoreResult ?? new DocumentReloadResult(
			DocumentReloadOutcome.OperationInProgress,
			request.Identity,
			reload.StoreResult?.Snapshot);
	}

	private DocumentConflictResolutionResult? ResolveWorkspaceConflict(
		DocumentReloadResult reloadResult,
		DialogResult choice)
	{
		if (_documentManager is null
			|| reloadResult.Snapshot is not DocumentSnapshot snapshot)
			return null;

		DocumentConflictResolutionMode resolutionChoice;
		if (choice == DialogResult.Yes)
			resolutionChoice = DocumentConflictResolutionMode.ResolveWithDisk;
		else if (choice == DialogResult.No)
			resolutionChoice = DocumentConflictResolutionMode.ResolveWithLogical;
		else
			return null;

		if (resolutionChoice == DocumentConflictResolutionMode.ResolveWithDisk)
		{
			List<string> unsynchronizedViewIds = [];
			foreach (IDocumentView view in _workspaceViews.Values
				.Where(view => view is IWorkspaceScriptView scriptView
					&& scriptView.DocumentUri == snapshot.DocumentUri))
			{
				DocumentViewRefreshResult discardResult = view is IWorkspaceViewPendingEdits pendingEdits
					? pendingEdits.DiscardPendingEdits(snapshot)
					: new DocumentViewRefreshResult(
						DocumentViewRefreshOutcome.Failed,
						new DocumentOperationFailure(
							DocumentViewOperationFailureCodes.ViewRefreshFailed,
							"The view does not support discarding pending edits."));

				if (discardResult.Outcome != DocumentViewRefreshOutcome.Refreshed)
					unsynchronizedViewIds.Add(view.ViewId);
			}

			// The reload coordinator consumes store-level results only; a view that could not discard
			// its pending edits reports a failed resolution, which re-reports the original conflict.
			if (unsynchronizedViewIds.Count > 0)
				return null;
		}

		DocumentViewCoordinatorDocumentResult<DocumentConflictResolutionResult> resolved = _documentManager
			.ResolveExternalConflictAsync(new DocumentConflictResolutionRequest(
				new(snapshot.DocumentKey, snapshot.DocumentUri, snapshot.Version),
				reloadResult.ObservedOnDiskStamp ?? snapshot.OnDiskStamp,
				resolutionChoice))
			.GetAwaiter()
			.GetResult();

			// The reload coordinator consumes store-level results. A resolution whose attached views
			// stayed unsynchronized is reported as a failed resolution - the coordinator re-reports the
			// original conflict - while the manager still tracks the unsynchronized view and blocks
			// later disk operations for it.
			if (resolved.ViewSynchronization.Outcome == DocumentViewSynchronizationOutcome.Unsynchronized)
				return null;

			return resolved.StoreResult;
	}

	private bool TryGetWorkspaceSnapshot(string filePath, out DocumentSnapshot? snapshot)
	{
		snapshot = null;
		if (_documentManager is null)
			return false;

		DocumentViewCoordinatorOpenResult result = _documentManager
				.OpenAsync(filePath, DefaultWorkspaceOpenOptions)
				.GetAwaiter()
				.GetResult();
		snapshot = result.Snapshot;
		return snapshot is not null;
	}

	private void ReportReloadFailure(DocumentReloadResult result)
	{
		if (result.Outcome is DocumentReloadOutcome.ExternalFileConflict
			or DocumentReloadOutcome.Unchanged
			or DocumentReloadOutcome.Reloaded)
			return;

		if (result.Failure is not null)
			System.Diagnostics.Debug.WriteLine(result.Failure.Message);
	}

	private bool TryAttachWorkspaceView(IEditorControl editor, string filePath, DocumentLoadOptions options)
	{
		if (_documentManager is null)
		{
			_documentController.InitializeEditor(editor, filePath, options);
			return true;
		}

		IDocumentView? view = editor switch
		{
			TextEditorBase textEditor when editor.EditorType == EditorType.Text
				=> new TextEditorWorkspaceView(textEditor, new AvalonEditWorkspaceViewHostAdapter(textEditor)),
			StringEditorView stringEditor when editor.EditorType == EditorType.Strings => new StringEditorWorkspaceView(stringEditor),
			_ => null
		};

		if (view is null)
		{
			_documentController.InitializeEditor(editor, filePath, options);
			return true;
		}

		using IDisposable processingScope = editor.BeginProcessingScope(options.ProcessingMode);

		DocumentViewCoordinatorOpenResult result = _documentManager
			.OpenWithViewAsync(filePath, DefaultWorkspaceOpenOptions, view)
			.GetAwaiter()
			.GetResult();

		if (result.Outcome != DocumentViewCoordinatorOpenOutcome.Opened)
		{
			view.CloseAsync().GetAwaiter().GetResult();
			editor.Dispose();
			return false;
		}

		_workspaceViews.Add(editor, view);
		return true;
	}

	private static readonly DocumentOpenOptions DefaultWorkspaceOpenOptions = new()
	{
		NoBomEncodings = [TextEncoding.Utf8],
		NewFileFormat = new TextFileFormat(TextEncoding.Utf8, false, LineTerminatorStyle.Lf)
	};

	private void Editor_ContentChangedWorkerRunCompleted(object? sender, EventArgs e)
	{
		if (sender is not IEditorControl senderEditor)
			return;

		foreach (IEditorControl fileEditor in FindEditorsOfFile(senderEditor.FilePath))
		{
			fileEditor.IsContentChanged = senderEditor.IsContentChanged;
			RaiseEditorTitleChanged(fileEditor);
		}
	}
}
