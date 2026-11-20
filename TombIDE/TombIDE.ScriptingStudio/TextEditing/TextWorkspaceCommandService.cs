#nullable enable

using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.Documents.Replacement;
using Nickelony.CodeKit.Editor.Wpf.Editing;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Editing;
using Nickelony.Lsp.Provider.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.UI.Bases;
using TombLib.Scripting.UI.Editing;

namespace TombIDE.ScriptingStudio.TextEditing;

internal sealed class TextWorkspaceCommandService(TextWorkspaceEditApplier workspaceEditApplier, IRenameProvider? editProvider = null)
{
	private readonly IRenameProvider? _editProvider = editProvider;
	private readonly TextWorkspaceEditApplier _workspaceEditApplier = workspaceEditApplier ?? throw new ArgumentNullException(nameof(workspaceEditApplier));

	// A language-server provider reports whether its server renames; any other rename provider is taken to support it.
	public bool SupportsRename => _editProvider is ILanguageServerCapabilitiesSource capabilitiesSource
		? capabilitiesSource.Capabilities.SupportsRename
		: _editProvider is not null;

	public async Task<TextWorkspaceCommandResult> FormatDocumentAsync(
		TextEditorBase editor,
		IFormattingProvider formattingProvider,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(formattingProvider);

		try
		{
			WorkspaceEdit? workspaceEdit = await formattingProvider
				.GetFormattingEditsAsync(CreateFormatRequest(editor), cancellationToken)
				.ConfigureAwait(true);

			if (workspaceEdit is null || !workspaceEdit.HasChanges)
				return TextWorkspaceCommandResult.NoChanges;

			TextWorkspaceEditSelectionState selectionState = TextWorkspaceEditSelectionState.Capture(editor, editor.FilePath);
			DocumentReplacementResult result = _workspaceEditApplier.Apply(workspaceEdit, selectionState);

			return result.Outcome switch
			{
				DocumentReplacementOutcome.Completed when result.Changes.HasChanges => TextWorkspaceCommandResult.Applied(result),
				DocumentReplacementOutcome.Completed => TextWorkspaceCommandResult.NoChanges,
				DocumentReplacementOutcome.ValidationFailed => TextWorkspaceCommandResult.ValidationFailed(result),
				DocumentReplacementOutcome.PartiallyApplied => TextWorkspaceCommandResult.PartiallyApplied(result),
				DocumentReplacementOutcome.Canceled => TextWorkspaceCommandResult.Cancelled,
				_ => throw new InvalidOperationException($"Unknown workspace edit status: {result.Outcome}.")
			};
		}
		catch (OperationCanceledException)
		{
			return TextWorkspaceCommandResult.Cancelled;
		}
	}

	public async Task<TextWorkspaceCommandResult> RenameSymbolAsync(
		TextEditorBase editor,
		int line,
		int column,
		string newName,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(editor);

		if (_editProvider is null)
			return TextWorkspaceCommandResult.NoChanges;

		try
		{
			WorkspaceEdit? workspaceEdit = await _editProvider
				.GetRenameEditsAsync(new RenameRequest(editor.LanguageDocumentUri, editor.Text, GetOffset(editor, line, column), newName), cancellationToken)
				.ConfigureAwait(true);

			if (workspaceEdit is null || !workspaceEdit.HasChanges)
				return TextWorkspaceCommandResult.NoChanges;

			DocumentReplacementResult result = _workspaceEditApplier.Apply(workspaceEdit);

			return result.Outcome switch
			{
				DocumentReplacementOutcome.Completed when result.Changes.HasChanges => TextWorkspaceCommandResult.Applied(result),
				DocumentReplacementOutcome.Completed => TextWorkspaceCommandResult.NoChanges,
				DocumentReplacementOutcome.ValidationFailed => TextWorkspaceCommandResult.ValidationFailed(result),
				DocumentReplacementOutcome.PartiallyApplied => TextWorkspaceCommandResult.PartiallyApplied(result),
				DocumentReplacementOutcome.Canceled => TextWorkspaceCommandResult.Cancelled,
				_ => throw new InvalidOperationException($"Unknown workspace edit status: {result.Outcome}.")
			};
		}
		catch (OperationCanceledException)
		{
			return TextWorkspaceCommandResult.Cancelled;
		}
	}

	// The zero-based line and column are clamped to the document, so a stale position addresses its nearest offset instead of throwing.
	private static int GetOffset(TextEditorBase editor, int line, int column)
	{
		DocumentLine documentLine = editor.Document.GetLineByNumber(Math.Clamp(line + 1, 1, editor.Document.LineCount));
		return documentLine.Offset + Math.Clamp(column, 0, documentLine.Length);
	}

	private static FormattingRequest CreateFormatRequest(TextEditorBase editor)
	{
		int tabSize = editor.Options.IndentationSize > 0
			? editor.Options.IndentationSize
			: 4;

		return new FormattingRequest(
			editor.LanguageDocumentUri,
			editor.Text,
			new FormattingOptions
			{
				TabSize = tabSize,
				InsertSpaces = editor.Options.ConvertTabsToSpaces
			});
	}
}
