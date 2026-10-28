using Nickelony.IDEKit.AvalonEdit.Editing;
using Nickelony.IDEKit.Core.Editing;
using Nickelony.IDEKit.Core.Paths;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Editing;
using Nickelony.IDEKit.Workspace;
using Nickelony.IDEKit.Workspace.Documents;
using Nickelony.IDEKit.Workspace.Replacement;
using Nickelony.LanguageServer.Provider.Abstractions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editors;

namespace TombLib.Scripting.UI.Editing;

/// <summary>
/// Applies shared workspace edits through a host-provided text-editor seam.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TextWorkspaceEditApplier
{
	// Host flavor: target ids are Windows file paths, so deduplicate them case-insensitively.
	private static readonly WorkspaceOptions CaseInsensitivePaths = new() { PathComparison = LocalPathComparisonPolicy.CaseInsensitive };

	private readonly ITextEditorHost _textEditorHost;

	/// <summary>
	/// Initializes a new instance of the <see cref="TextWorkspaceEditApplier"/> class.
	/// </summary>
	/// <param name="textEditorHost">The host used to open and synchronize text editors.</param>
	public TextWorkspaceEditApplier(ITextEditorHost textEditorHost)
	{
		ArgumentNullException.ThrowIfNull(textEditorHost);
		_textEditorHost = textEditorHost;
	}

	/// <summary>
	/// Applies a workspace edit after resolving and preflighting every target.
	/// </summary>
	/// <param name="workspaceEdit">The workspace edit to apply.</param>
	/// <param name="selectionState">The optional selection state to restore for the initiating editor.</param>
	/// <returns>The explicit application result and its non-atomic change set.</returns>
	public DocumentReplacementResult Apply(WorkspaceEdit workspaceEdit, TextWorkspaceEditSelectionState? selectionState = null)
	{
		ArgumentNullException.ThrowIfNull(workspaceEdit);

		if (!workspaceEdit.HasChanges)
			return CreateCompletedResult([], []);

		PreparedWorkspaceEdit preparedEdit = Preflight(workspaceEdit, selectionState);
		if (!preparedEdit.IsValid)
			return DocumentReplacementResult.ValidationFailed(
				preparedEdit.Diagnostics,
				preparedEdit.Failure,
				CaseInsensitivePaths);

		return _textEditorHost.ExecutePreservingSelection(() =>
		{
			var documentChanges = new List<DocumentReplacementChange>();
			var targetResults = new List<DocumentReplacementTargetResult>(preparedEdit.Targets.Count);
			var unknownTargetIds = new List<string>();

			for (int targetIndex = 0; targetIndex < preparedEdit.Targets.Count; targetIndex++)
			{
				PreparedTarget target = preparedEdit.Targets[targetIndex];
				if (!TryConfirmPreflightState(target, out WorkspaceOperationFailure? stateFailure))
				{
					WorkspaceOperationFailure failure = stateFailure ?? new WorkspaceOperationFailure(
						"TargetUnavailable",
						$"The target '{target.TargetId}' could not be confirmed.");
					targetResults.Add(target.CreateResult(
						DocumentReplacementTargetOutcome.Unknown,
						TryGetVersion(target.EditTarget),
						failure));
					unknownTargetIds.Add(target.TargetId);
					AddNotAppliedTargetResults(preparedEdit.Targets, targetResults, targetIndex + 1);
					return CreatePartialResult(documentChanges,
						targetResults,
						unknownTargetIds,
						failure);
				}

				if (string.Equals(target.BeforeContent, target.ExpectedAfterContent, StringComparison.Ordinal))
				{
					targetResults.Add(target.CreateResult(
						DocumentReplacementTargetOutcome.Applied,
						TryGetVersion(target.EditTarget)));
					continue;
				}

				try
				{
					target.EditTarget.Apply(target.Edits);
					string actualContent = target.EditTarget.Text;
					long? actualVersion = TryGetVersion(target.EditTarget);

					if (!string.Equals(actualContent, target.ExpectedAfterContent, StringComparison.Ordinal))
					{
						if (!string.Equals(actualContent, target.BeforeContent, StringComparison.Ordinal))
						{
							documentChanges.Add(new DocumentReplacementChange
							{
								DocumentId = target.TargetId,
								BeforeContent = target.BeforeContent,
								AfterContent = actualContent ?? string.Empty
							});
							// The content changed, but not to the prepared final content, so the target's final
							// state is unconfirmed.
							targetResults.Add(target.CreateResult(
								DocumentReplacementTargetOutcome.Unknown,
								actualVersion,
								new WorkspaceOperationFailure(
									"UnexpectedTargetContent",
									"The target did not reach the prepared final content.")));
						}
						else
						{
							unknownTargetIds.Add(target.TargetId);
							targetResults.Add(target.CreateResult(
								DocumentReplacementTargetOutcome.Unknown,
								actualVersion,
								new WorkspaceOperationFailure(
									"TargetNotChanged",
									"The target did not apply the prepared operations.")));
						}

						AddNotAppliedTargetResults(preparedEdit.Targets, targetResults, targetIndex + 1);
						return CreatePartialResult(documentChanges,
							targetResults,
							unknownTargetIds,
							new WorkspaceOperationFailure(
								"UnexpectedTargetContent",
								"The target did not reach the prepared final content."));
					}

					documentChanges.Add(new DocumentReplacementChange
					{
						DocumentId = target.TargetId,
						BeforeContent = target.BeforeContent,
						AfterContent = actualContent
					});
					targetResults.Add(target.CreateResult(
						DocumentReplacementTargetOutcome.Applied,
						actualVersion));

					if (target.SelectionState is not null && target.RestoredSelectionState is not null)
						RestoreSelectionState(target.Editor, target.RestoredSelectionState.Value);

					if (target.Editor.WorkspaceEditTarget is null)
						target.Editor.RunContentChangedWorker();
					if (target.Editor.WorkspaceEditTarget is null)
						SynchronizeOpenEditors(target.TargetId, target.Editor);
				}
				catch (Exception exception)
				{
					if (TryGetContent(target.EditTarget, out string? actualContent))
					{
						if (!string.Equals(actualContent, target.BeforeContent, StringComparison.Ordinal))
						{
							documentChanges.Add(new DocumentReplacementChange
							{
								DocumentId = target.TargetId,
								BeforeContent = target.BeforeContent,
								AfterContent = actualContent ?? string.Empty
							});
						}
						else
							unknownTargetIds.Add(target.TargetId);
					}
					else
					{
						unknownTargetIds.Add(target.TargetId);
					}

					WorkspaceOperationFailure failure = new("TargetApplicationFailed", exception.Message, exception);
					// The target threw after it may have changed the document, so its final state is
					// unconfirmed.
					targetResults.Add(target.CreateResult(
						DocumentReplacementTargetOutcome.Unknown,
						TryGetVersion(target.EditTarget),
						failure));
					AddNotAppliedTargetResults(preparedEdit.Targets, targetResults, targetIndex + 1);
					return CreatePartialResult(documentChanges,
						targetResults,
						unknownTargetIds,
						failure);
				}
			}

			return CreateCompletedResult(documentChanges, targetResults);
		});
	}

	/// <summary>
	/// Applies the before snapshots from a transaction.
	/// </summary>
	/// <param name="transaction">The transaction whose before snapshots should be restored.</param>
	/// <returns>The file paths whose contents changed.</returns>
	public IReadOnlyList<string> ApplyBeforeSnapshot(DocumentReplacementChangeSet transaction)
		=> ApplyContentSnapshots(transaction, static documentChange => documentChange.BeforeContent);

	/// <summary>
	/// Applies the after snapshots from a transaction.
	/// </summary>
	/// <param name="transaction">The transaction whose after snapshots should be restored.</param>
	/// <returns>The file paths whose contents changed.</returns>
	public IReadOnlyList<string> ApplyAfterSnapshot(DocumentReplacementChangeSet transaction)
		=> ApplyContentSnapshots(transaction, static documentChange => documentChange.AfterContent);

	private IReadOnlyList<string> ApplyContentSnapshots(DocumentReplacementChangeSet transaction, Func<DocumentReplacementChange, string> selectContent)
	{
		ArgumentNullException.ThrowIfNull(transaction);
		ArgumentNullException.ThrowIfNull(selectContent);

		if (!transaction.HasChanges)
			return [];

		return _textEditorHost.ExecutePreservingSelection(() =>
		{
			var updatedFiles = new List<string>(transaction.DocumentChanges.Count);

			foreach (DocumentReplacementChange documentChange in transaction.DocumentChanges)
			{
				TextEditorBase textEditor = _textEditorHost.OpenTextEditor(documentChange.DocumentId);
				ApplyDocumentContent(textEditor, selectContent(documentChange));
				if (textEditor.WorkspaceEditTarget is null)
					SynchronizeOpenEditors(documentChange.DocumentId, textEditor);
				updatedFiles.Add(documentChange.DocumentId);
			}

			return (IReadOnlyList<string>)updatedFiles;
		});
	}

	private static RestoredSelectionState MapSelectionState(TextWorkspaceEditSelectionState selectionState, PreparedTextEdits preparedTextEdits)
	{
		int selectionStart = preparedTextEdits.MapOffset(selectionState.SelectionStart);
		int selectionEnd = preparedTextEdits.MapOffset(selectionState.SelectionEnd);
		int caretOffset = preparedTextEdits.MapOffset(selectionState.CaretOffset);

		if (selectionEnd < selectionStart)
			(selectionStart, selectionEnd) = (selectionEnd, selectionStart);

		return new RestoredSelectionState(selectionStart, selectionEnd, caretOffset);
	}

	private static void RestoreSelectionState(TextEditorBase textEditor, RestoredSelectionState restoredSelectionState)
	{
		int documentLength = textEditor.Document.TextLength;
		int selectionStart = Math.Clamp(restoredSelectionState.SelectionStart, 0, documentLength);
		int selectionEnd = Math.Clamp(restoredSelectionState.SelectionEnd, 0, documentLength);
		int caretOffset = Math.Clamp(restoredSelectionState.CaretOffset, 0, documentLength);

		if (selectionEnd < selectionStart)
			(selectionStart, selectionEnd) = (selectionEnd, selectionStart);

		textEditor.Select(selectionStart, selectionEnd - selectionStart);
		textEditor.CaretOffset = caretOffset;
	}

	private static void ApplyDocumentContent(TextEditorBase textEditor, string content)
	{
		ITextEditTarget? editTarget = textEditor.WorkspaceEditTarget;
		if (editTarget is not null)
		{
			if (string.Equals(editTarget.Text, content, StringComparison.Ordinal))
				return;

			editTarget.Apply(TextEditKernel.Prepare([new TextEditOperation(new TextRange(0, editTarget.Text.Length), content, 0)]).Edits);
			return;
		}

		if (string.Equals(textEditor.Text, content, StringComparison.Ordinal))
			return;

		textEditor.Content = content;
	}

	private PreparedWorkspaceEdit Preflight(
		WorkspaceEdit workspaceEdit,
		TextWorkspaceEditSelectionState? selectionState)
	{
		var targets = new List<PreparedTarget>();
		var targetResults = new List<DocumentReplacementTargetResult>();
		var diagnostics = new List<TextEditPreparationIssue>();
		WorkspaceOperationFailure? failure = null;

		IEnumerable<IGrouping<string, TextDocumentEdit>> fileGroups = workspaceEdit.DocumentEdits
			.GroupBy(documentEdit => documentEdit.DocumentId, StringComparer.OrdinalIgnoreCase)
			.OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase);

		foreach (IGrouping<string, TextDocumentEdit> fileGroup in fileGroups)
		{
			string targetId = fileGroup.Key;
			if (string.IsNullOrWhiteSpace(targetId))
			{
				WorkspaceOperationFailure targetFailure = new(
					"InvalidTarget",
					"A workspace edit target must have a file path.");
				failure ??= targetFailure;
				targetResults.Add(new DocumentReplacementTargetResult
				{
					DocumentId = targetId,
					ExpectedVersion = 0,
					PreparedOperationCount = 0,
					Outcome = DocumentReplacementTargetOutcome.NotApplied,
					Failure = targetFailure
				});
				continue;
			}

			try
			{
				TextEditorBase editor = _textEditorHost.OpenTextEditor(targetId);
				ITextEditTarget editTarget = _textEditorHost.GetTextEditTarget(editor);
				if (editTarget is not ITextEditVersionSource)
				{
					WorkspaceOperationFailure targetFailure = new(
						"UnsupportedTargetCapability",
						$"The target '{targetId}' does not expose a document version.");
					failure ??= targetFailure;
					targetResults.Add(new DocumentReplacementTargetResult
					{
						DocumentId = targetId,
						ExpectedVersion = 0,
						PreparedOperationCount = 0,
						Outcome = DocumentReplacementTargetOutcome.NotApplied,
						Failure = targetFailure
					});
					continue;
				}

				string beforeContent = editTarget.Text;
				long expectedVersion = TryGetVersion(editTarget) ?? 0;
				var snapshot = new StringTextSnapshot(beforeContent, targetId);
				TextEditPreparationResult preparation = TextEditKernel.Prepare(
					snapshot,
					TextEditInputAdapter.Convert(
						snapshot,
						fileGroup.SelectMany(documentEdit => documentEdit.TextEdits)));
				if (!preparation.Succeeded)
				{
					diagnostics.AddRange(preparation.Issues);
					targetResults.Add(new DocumentReplacementTargetResult
					{
						DocumentId = targetId,
						ExpectedVersion = expectedVersion,
						ActualVersion = expectedVersion,
						PreparedOperationCount = preparation.Edits.Operations.Count,
						Outcome = DocumentReplacementTargetOutcome.NotApplied
					});
					continue;
				}

				TextWorkspaceEditSelectionState? selectionStateForTarget = selectionState is not null
					&& string.Equals(selectionState.FilePath, targetId, StringComparison.OrdinalIgnoreCase)
						? selectionState
						: null;
				RestoredSelectionState? restoredSelectionState = selectionStateForTarget is null
					? null
					: MapSelectionState(selectionStateForTarget, preparation.Edits);

				var target = new PreparedTarget(
					targetId,
					editor,
					editTarget,
					beforeContent,
					preparation.Edits.ApplyTo(beforeContent),
					preparation.Edits,
					expectedVersion,
					selectionStateForTarget,
					restoredSelectionState);
				targets.Add(target);
				targetResults.Add(target.CreateResult(DocumentReplacementTargetOutcome.NotApplied, expectedVersion));
			}
			catch (Exception exception)
			{
				WorkspaceOperationFailure targetFailure = new("TargetResolutionFailed", exception.Message, exception);
				failure ??= targetFailure;
				targetResults.Add(new DocumentReplacementTargetResult
				{
					DocumentId = targetId,
					ExpectedVersion = 0,
					PreparedOperationCount = 0,
					Outcome = DocumentReplacementTargetOutcome.NotApplied,
					Failure = targetFailure
				});
			}
		}

		int preparedOperationCount = targets.Sum(target => target.Edits.Operations.Count);
		return new PreparedWorkspaceEdit(
			targets,
			targetResults,
			preparedOperationCount,
			diagnostics,
			failure);
	}

	private static bool TryConfirmPreflightState(PreparedTarget target, out WorkspaceOperationFailure? failure)
	{
		failure = null;
		try
		{
			if (!string.Equals(target.EditTarget.Text, target.BeforeContent, StringComparison.Ordinal)
				|| TryGetVersion(target.EditTarget) != target.ExpectedVersion)
			{
				failure = new WorkspaceOperationFailure(
					"TargetChangedDuringPreflight",
					$"The target '{target.TargetId}' changed after preflight.");
				return false;
			}

			return true;
		}
		catch (Exception exception)
		{
			failure = new WorkspaceOperationFailure("TargetUnavailable", exception.Message, exception);
			return false;
		}
	}

	private static long? TryGetVersion(ITextEditTarget editTarget)
		=> editTarget is ITextEditVersionSource versionedTarget
			? versionedTarget.Version
			: null;

	private static bool TryGetContent(ITextEditTarget editTarget, out string? content)
	{
		try
		{
			content = editTarget.Text;
			return true;
		}
		catch
		{
			content = null;
			return false;
		}
	}

	private static void AddNotAppliedTargetResults(
		IReadOnlyList<PreparedTarget> targets,
		ICollection<DocumentReplacementTargetResult> targetResults,
		int startIndex)
	{
		for (int index = startIndex; index < targets.Count; index++)
			targetResults.Add(targets[index].CreateResult(DocumentReplacementTargetOutcome.NotApplied, null));
	}

	private static DocumentReplacementResult CreateCompletedResult(
		IReadOnlyList<DocumentReplacementChange> documentChanges,
		IReadOnlyList<DocumentReplacementTargetResult> targetResults)
		=> DocumentReplacementResult.Completed(
			targetResults,
			new DocumentReplacementChangeSet(documentChanges),
			CaseInsensitivePaths);

	private static DocumentReplacementResult CreatePartialResult(
		IReadOnlyList<DocumentReplacementChange> documentChanges,
		IReadOnlyList<DocumentReplacementTargetResult> targetResults,
		IReadOnlyList<string> unknownTargetIds,
		WorkspaceOperationFailure failure)
		=> DocumentReplacementResult.PartiallyApplied(
			targetResults,
			unknownTargetIds,
			failure,
			new DocumentReplacementChangeSet(documentChanges),
			CaseInsensitivePaths);

	private void SynchronizeOpenEditors(string filePath, TextEditorBase sourceEditor)
	{
		foreach (IEditorControl editorControl in _textEditorHost.GetOpenEditors(filePath))
		{
			if (editorControl is not TextEditorBase editor)
				continue;

			if (ReferenceEquals(editor, sourceEditor))
				continue;

			ApplyDocumentContent(editor, sourceEditor.Text);
		}
	}

	private readonly record struct RestoredSelectionState(int SelectionStart, int SelectionEnd, int CaretOffset);

	private sealed class PreparedWorkspaceEdit(
		IReadOnlyList<PreparedTarget> targets,
		IReadOnlyList<DocumentReplacementTargetResult> targetResults,
		int preparedOperationCount,
		IReadOnlyList<TextEditPreparationIssue> diagnostics,
		WorkspaceOperationFailure? failure)
	{
		public IReadOnlyList<PreparedTarget> Targets { get; } = targets;
		public IReadOnlyList<DocumentReplacementTargetResult> TargetResults { get; } = targetResults;
		public int PreparedOperationCount { get; } = preparedOperationCount;
		public IReadOnlyList<TextEditPreparationIssue> Diagnostics { get; } = diagnostics;
		public WorkspaceOperationFailure? Failure { get; } = failure;
		public bool IsValid => Failure is null && Diagnostics.Count == 0;
	}

	private sealed class PreparedTarget(
		string targetId,
		TextEditorBase editor,
		ITextEditTarget editTarget,
		string beforeContent,
		string expectedAfterContent,
		PreparedTextEdits edits,
		long expectedVersion,
		TextWorkspaceEditSelectionState? selectionState,
		RestoredSelectionState? restoredSelectionState)
	{
		public string TargetId { get; } = targetId;
		public TextEditorBase Editor { get; } = editor;
		public ITextEditTarget EditTarget { get; } = editTarget;
		public string BeforeContent { get; } = beforeContent;
		public string ExpectedAfterContent { get; } = expectedAfterContent;
		public PreparedTextEdits Edits { get; } = edits;
		public long ExpectedVersion { get; } = expectedVersion;
		public TextWorkspaceEditSelectionState? SelectionState { get; } = selectionState;
		public RestoredSelectionState? RestoredSelectionState { get; } = restoredSelectionState;

		public DocumentReplacementTargetResult CreateResult(
			DocumentReplacementTargetOutcome status,
			long? actualVersion,
			WorkspaceOperationFailure? failure = null)
			=> new()
			{
				DocumentId = TargetId,
				ExpectedVersion = ExpectedVersion,
				ActualVersion = actualVersion,
				PreparedOperationCount = Edits.Operations.Count,
				Outcome = status,
				Failure = failure
			};
	}
}
