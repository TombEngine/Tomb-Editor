using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.Failures;
using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.CodeKit.Editor.Wpf.Editing;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.Lsp.Provider.Abstractions;
using Nickelony.Toolkit.LocalPaths;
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
	private static readonly DocumentStoreOptions CaseInsensitivePaths = new()
	{
		DocumentIdentity = new DocumentIdentityPolicy { FileDefault = LocalPathComparisonPolicy.CaseInsensitive }
	};

	private static readonly DocumentUriComparer CaseInsensitivePathComparer = CaseInsensitivePaths.DocumentIdentity.Comparer;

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
			var unknownTargetIds = new List<DocumentUri>();

			for (int targetIndex = 0; targetIndex < preparedEdit.Targets.Count; targetIndex++)
			{
				PreparedTarget target = preparedEdit.Targets[targetIndex];
				if (!TryConfirmPreflightState(target, out DocumentOperationFailure? stateFailure))
				{
					DocumentOperationFailure failure = stateFailure ?? new DocumentOperationFailure(
						"TargetUnavailable",
						$"The target '{target.TargetId}' could not be confirmed.");
					targetResults.Add(target.CreateResult(
						DocumentReplacementTargetOutcome.StateUnknown,
						TryGetVersion(target.EditTarget),
						failure));
					unknownTargetIds.Add(target.DocumentUri);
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
								DocumentUri = target.DocumentUri,
								BeforeContent = target.BeforeContent,
								AfterContent = actualContent ?? string.Empty
							});
							// The content changed, but not to the prepared final content, so the target's final
							// state is unconfirmed.
							targetResults.Add(target.CreateResult(
								DocumentReplacementTargetOutcome.StateUnknown,
								actualVersion,
								new DocumentOperationFailure(
									"UnexpectedTargetContent",
									"The target did not reach the prepared final content.")));
						}
						else
						{
							unknownTargetIds.Add(target.DocumentUri);
							targetResults.Add(target.CreateResult(
								DocumentReplacementTargetOutcome.StateUnknown,
								actualVersion,
								new DocumentOperationFailure(
									"TargetNotChanged",
									"The target did not apply the prepared operations.")));
						}

						AddNotAppliedTargetResults(preparedEdit.Targets, targetResults, targetIndex + 1);
						return CreatePartialResult(documentChanges,
							targetResults,
							unknownTargetIds,
							new DocumentOperationFailure(
								"UnexpectedTargetContent",
								"The target did not reach the prepared final content."));
					}

					documentChanges.Add(new DocumentReplacementChange
					{
						DocumentUri = target.DocumentUri,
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
								DocumentUri = target.DocumentUri,
								BeforeContent = target.BeforeContent,
								AfterContent = actualContent ?? string.Empty
							});
						}
						else
							unknownTargetIds.Add(target.DocumentUri);
					}
					else
					{
						unknownTargetIds.Add(target.DocumentUri);
					}

					DocumentOperationFailure failure = new("TargetApplicationFailed", exception.Message, exception);
					// The target threw after it may have changed the document, so its final state is
					// unconfirmed.
					targetResults.Add(target.CreateResult(
						DocumentReplacementTargetOutcome.StateUnknown,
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
	public IReadOnlyList<string> ApplyBeforeSnapshot(DocumentReplacementChanges transaction)
		=> ApplyContentSnapshots(transaction, static documentChange => documentChange.BeforeContent);

	/// <summary>
	/// Applies the after snapshots from a transaction.
	/// </summary>
	/// <param name="transaction">The transaction whose after snapshots should be restored.</param>
	/// <returns>The file paths whose contents changed.</returns>
	public IReadOnlyList<string> ApplyAfterSnapshot(DocumentReplacementChanges transaction)
		=> ApplyContentSnapshots(transaction, static documentChange => documentChange.AfterContent);

	private IReadOnlyList<string> ApplyContentSnapshots(DocumentReplacementChanges transaction, Func<DocumentReplacementChange, string> selectContent)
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
				// A text editor opens only a file, so a change to a document that is no file has no editor to restore.
				if (documentChange.DocumentUri.LocalPath is not { } filePath)
					continue;

				TextEditorBase textEditor = _textEditorHost.OpenTextEditor(filePath);
				ApplyDocumentContent(textEditor, selectContent(documentChange));
				if (textEditor.WorkspaceEditTarget is null)
					SynchronizeOpenEditors(filePath, textEditor);
				updatedFiles.Add(filePath);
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
		DocumentOperationFailure? failure = null;

		IEnumerable<IGrouping<DocumentUri, TextDocumentEdit>> fileGroups = workspaceEdit.DocumentEdits
			.GroupBy(documentEdit => documentEdit.DocumentUri, CaseInsensitivePathComparer)
			.OrderBy(group => group.Key, CaseInsensitivePathComparer);

		foreach (IGrouping<DocumentUri, TextDocumentEdit> fileGroup in fileGroups)
		{
			string? targetId = fileGroup.Key.LocalPath;
			if (string.IsNullOrWhiteSpace(targetId))
			{
				DocumentOperationFailure targetFailure = new(
					"InvalidTarget",
					"A workspace edit target must have a file path.");
				failure ??= targetFailure;
				targetResults.Add(new DocumentReplacementTargetResult
				{
					DocumentUri = fileGroup.Key,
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
					DocumentOperationFailure targetFailure = new(
						"UnsupportedTargetCapability",
						$"The target '{targetId}' does not expose a document version.");
					failure ??= targetFailure;
					targetResults.Add(new DocumentReplacementTargetResult
					{
						DocumentUri = fileGroup.Key,
						ExpectedVersion = 0,
						PreparedOperationCount = 0,
						Outcome = DocumentReplacementTargetOutcome.NotApplied,
						Failure = targetFailure
					});
					continue;
				}

				string beforeContent = editTarget.Text;
				long expectedVersion = TryGetVersion(editTarget) ?? 0;
				var snapshot = new StringTextSnapshot(beforeContent);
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
						DocumentUri = fileGroup.Key,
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
				DocumentOperationFailure targetFailure = new("TargetResolutionFailed", exception.Message, exception);
				failure ??= targetFailure;
				targetResults.Add(new DocumentReplacementTargetResult
				{
					DocumentUri = fileGroup.Key,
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

	private static bool TryConfirmPreflightState(PreparedTarget target, out DocumentOperationFailure? failure)
	{
		failure = null;
		try
		{
			if (!string.Equals(target.EditTarget.Text, target.BeforeContent, StringComparison.Ordinal)
				|| TryGetVersion(target.EditTarget) != target.ExpectedVersion)
			{
				failure = new DocumentOperationFailure(
					"TargetChangedDuringPreflight",
					$"The target '{target.TargetId}' changed after preflight.");
				return false;
			}

			return true;
		}
		catch (Exception exception)
		{
			failure = new DocumentOperationFailure("TargetUnavailable", exception.Message, exception);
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
			new DocumentReplacementChanges(documentChanges),
			CaseInsensitivePaths);

	private static DocumentReplacementResult CreatePartialResult(
		IReadOnlyList<DocumentReplacementChange> documentChanges,
		IReadOnlyList<DocumentReplacementTargetResult> targetResults,
		IReadOnlyList<DocumentUri> unknownTargetIds,
		DocumentOperationFailure failure)
		=> DocumentReplacementResult.PartiallyApplied(
			targetResults,
			unknownTargetIds,
			failure,
			new DocumentReplacementChanges(documentChanges),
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
		DocumentOperationFailure? failure)
	{
		public IReadOnlyList<PreparedTarget> Targets { get; } = targets;
		public IReadOnlyList<DocumentReplacementTargetResult> TargetResults { get; } = targetResults;
		public int PreparedOperationCount { get; } = preparedOperationCount;
		public IReadOnlyList<TextEditPreparationIssue> Diagnostics { get; } = diagnostics;
		public DocumentOperationFailure? Failure { get; } = failure;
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
		public DocumentUri DocumentUri { get; } = DocumentUri.FromLocalPath(targetId);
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
			DocumentOperationFailure? failure = null)
			=> new()
			{
				DocumentUri = DocumentUri,
				ExpectedVersion = ExpectedVersion,
				ActualVersion = actualVersion,
				PreparedOperationCount = Edits.Operations.Count,
				Outcome = status,
				Failure = failure
			};
	}
}
