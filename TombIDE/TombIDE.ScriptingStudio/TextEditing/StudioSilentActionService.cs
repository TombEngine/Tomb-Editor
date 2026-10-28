#nullable enable

using System;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Controls;
using TombIDE.ScriptingStudio.Shell;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;
using Nickelony.IDEKit.Core.Paths;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.Workspace;
using Nickelony.IDEKit.Workspace.Documents;
using Nickelony.IDEKit.Workspace.FileSystem;
using Nickelony.IDEKit.Workspace.Replacement;
using Nickelony.IDEKit.Workspace.Views;
using Nickelony.IDEKit.Workspace.Views.Coordination;

namespace TombIDE.ScriptingStudio.TextEditing;

internal readonly record struct SilentActionFileState(
	string FilePath,
	EditorType EditorType,
	bool OpenSourceView,
	bool WasContentChanged,
	IEditorSession? Session);

internal readonly record struct SilentActionCompletion(
	IEditorControl? Editor,
	bool SaveAffectedFile,
	IEditorSession? Session);

internal sealed class StudioSilentActionService
{
	private readonly IEditorDocumentController _documentController;
	private readonly IScriptingHostOperations _hostOperations;
	private readonly IEditorViewHost? _viewHost;
	private readonly IWorkspaceViewCoordinator? _documentManager;
	// Host flavor: target ids are Windows file paths, so deduplicate them case-insensitively.
	private static readonly WorkspaceOptions CaseInsensitivePaths = new() { PathComparison = LocalPathComparisonPolicy.CaseInsensitive };

	private readonly DocumentReplacementApplier? _workspaceEditApplier;

	public StudioSilentActionService(
		IEditorDocumentController documentController,
		IScriptingHostOperations hostOperations,
		IEditorViewHost? viewHost = null,
		IWorkspaceViewCoordinator? documentManager = null)
	{
		_documentController = documentController ?? throw new ArgumentNullException(nameof(documentController));
		_hostOperations = hostOperations ?? throw new ArgumentNullException(nameof(hostOperations));
		_viewHost = viewHost;
		_documentManager = documentManager;
		_workspaceEditApplier = documentManager is null
			? null
			: new DocumentReplacementApplier(
				(request, cancellationToken) => ReplaceThroughCoordinatorAsync(documentManager, request, cancellationToken),
				CaseInsensitivePaths);
	}

	public SilentActionFileState CaptureFileState(string filePath, EditorType editorType = EditorType.Default)
	{
		IEditorControl? editor = _documentController.FindEditor(filePath, editorType);
		bool wasContentChanged = editor is not null && editor.IsContentChanged;
		IEditorSession? session = AcquireSession(filePath);

		return new SilentActionFileState(filePath, editorType, false, wasContentChanged, session);
	}

	public SilentActionFileState CaptureSourceFileState(string filePath)
	{
		IEditorControl? editor = _documentController.FindSourceEditor(filePath);
		bool wasContentChanged = editor is not null && editor.IsContentChanged;
		IEditorSession? session = AcquireSession(filePath);

		return new SilentActionFileState(filePath, EditorType.Default, true, wasContentChanged, session);
	}

	public SilentActionCompletion CreateCompletion(
		SilentActionFileState fileState,
		bool saveAffectedFile = true)
	{
		IEditorControl? editor = fileState.OpenSourceView
			? _documentController.FindSourceEditor(fileState.FilePath)
			: _documentController.FindEditor(fileState.FilePath, fileState.EditorType);

		return new SilentActionCompletion(
			editor,
			saveAffectedFile && !fileState.WasContentChanged,
			fileState.Session);
	}

	public void Complete(bool indicateChange, params SilentActionCompletion[] completions)
	{
		if (indicateChange && _documentController.CurrentEditor is { } currentEditor)
		{
			currentEditor.LastModified = DateTime.Now;
			_hostOperations.IndicateExternalChange();
		}

		foreach (SilentActionCompletion completion in completions)
		{
			if (!completion.SaveAffectedFile
				|| completion.Editor is not { } editor
				|| !_documentController.ContainsEditor(editor))
				continue;

			if (_workspaceEditApplier is not null
				&& editor is TextEditorBase textEditor
				&& textEditor.WorkspaceEditTarget is null)
			{
				ApplyThroughWorkspace(textEditor);
				continue;
			}

			_documentController.SaveFile(editor);
		}

		for (int completionIndex = completions.Length - 1; completionIndex >= 0; completionIndex--)
			completions[completionIndex].Session?.Dispose();

		_documentController.EnsureTabFileSynchronization();
	}

	private void ApplyThroughWorkspace(TextEditorBase editor)
	{
			WorkspaceViewCoordinatorOpenResult openResult = _documentManager!
			.OpenAsync(editor.FilePath, DefaultWorkspaceOpenOptions)
			.GetAwaiter()
			.GetResult();

		if (openResult.Snapshot is not WorkspaceDocumentSnapshot snapshot)
		{
			_documentController.SaveFile(editor);
			return;
		}

		_workspaceEditApplier!.ApplyAsync([
			new DocumentReplacementTarget
			{
				Identity = new(snapshot.DocumentKey, snapshot.DocumentId, snapshot.Version),
				BeforeContent = snapshot.Content,
				AfterContent = editor.Text,
				BeforeFileFormat = snapshot.FileFormat,
				AfterFileFormat = snapshot.FileFormat
			}])
			.GetAwaiter()
			.GetResult();

		_documentController.SaveFile(editor);
	}

	private IEditorSession? AcquireSession(string filePath)
	{
		if (_viewHost is null || _documentManager is null)
			return null;

WorkspaceViewCoordinatorOpenResult result = _documentManager
			.OpenAsync(filePath, DefaultWorkspaceOpenOptions)
			.GetAwaiter()
			.GetResult();

		WorkspaceDocumentSnapshot snapshot = result.Snapshot
			?? throw new InvalidOperationException($"Unable to resolve the canonical document for '{filePath}'.");

		return _viewHost.Open(snapshot, new(EditorSessionMode.Transient)).Session;
	}

	/// <summary>
	/// Replaces documents through the view coordinator, so the open views of a replaced document stay synchronized.
	/// </summary>
	private static async Task<DocumentReplacementAttemptResult> ReplaceThroughCoordinatorAsync(
		IWorkspaceViewCoordinator coordinator,
		WorkspaceDocumentReplaceRequest request,
		CancellationToken cancellationToken)
	{
		var replaced = await coordinator.ReplaceAsync(request, cancellationToken).ConfigureAwait(false);

		return replaced.StoreResult is { } storeResult
			? DocumentReplacementAttemptResult.Reached(storeResult)
			: DocumentReplacementAttemptResult.Refused(new WorkspaceOperationFailure(
				WorkspaceViewOperationFailureCodes.ViewHoldsPendingEdits,
				$"The views of '{request.Identity.DocumentId}' hold edits the store does not have."));
	}

	private static readonly WorkspaceDocumentOpenOptions DefaultWorkspaceOpenOptions = new(
		[TextEncoding.Utf8],
		new TextFileFormat(TextEncoding.Utf8, false, LineTerminatorStyle.Lf));
}
