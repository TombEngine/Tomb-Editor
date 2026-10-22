using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;
using Nickelony.IDEKit.AvalonEdit.LanguageFeatures.Completion;
using Nickelony.IDEKit.Core.Indentation;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Completion.Sessions;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Lua.Completion;
using TombLib.Scripting.Lua.Editing;
using TombLib.Scripting.Lua.Parsing;
using TombLib.Scripting.Lua.Resources;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Scripting.Lua;

public sealed partial class LuaEditor
{
	private void CloseCompletionWindow()
	{
		// Cancel first so the in-flight provider call stops, then reject its result and close the window.
		CompletionController.CancelInFlightRequest();
		CompletionController.InvalidateRequests();
		CompletionController.Dismiss();
	}

	private void ScheduleCompletionRequest()
		=> CompletionController.ScheduleRequest();

	private void CancelPendingCompletionRequest()
		=> CompletionController.CancelScheduledRequest();

	private Task RequestCompletionAsync(int offset, char? triggerCharacter)
		=> RequestCompletionAsyncCore(offset, triggerCharacter);

	private bool CanApplyCompletionItem(CompletionItem item)
	{
		return IsCompletionItemCurrent(item.RequestDocumentVersion, _editorDocumentVersion,
			item.RequestGeneration, SessionGeneration, IsLoaded, IsIntelliSenseAvailable());
	}

	private void RebaseOpenCompletionItems()
		=> RebaseOpenCompletionItems(_editorDocumentVersion, SessionGeneration);

	private static bool IsCompletionItemCurrent(int? requestDocumentVersion,
		int currentDocumentVersion,
		int? requestGeneration,
		int currentGeneration,
		bool isEditorLoaded,
		bool isIntelliSenseAvailable)
	{
		if (!isEditorLoaded || !isIntelliSenseAvailable)
			return false;

		if (!requestDocumentVersion.HasValue && !requestGeneration.HasValue)
			return true;

		if (!requestDocumentVersion.HasValue || !requestGeneration.HasValue)
			return false;

		return requestDocumentVersion.Value == currentDocumentVersion
			&& requestGeneration.Value == currentGeneration;
	}

	private void ScheduleCloseIfEmpty()
		=> CompletionController.ScheduleDismissWhenEmpty();

	/// <summary>
	/// Requests completion for the current caret offset when completion is enabled and the editor
	/// state is a valid completion context.
	/// </summary>
	protected override async Task RequestScheduledCompletionAsync(CancellationToken cancellationToken)
	{
		if (!CompletionEnabled || !IsIntelliSenseAvailable())
			return;

		if (!LuaEditorInteractionRules.IsValidCompletionContext(Document, CaretOffset, triggerCharacter: null))
			return;

		await RequestCompletionAsyncCore(CaretOffset, null).ConfigureAwait(true);
	}

	private Task RequestCompletionAsyncCore(int offset, char? triggerCharacter)
		=> CompletionController.RequestAsync(cancellationToken => GetCompletionDirectiveAsync(offset, triggerCharacter, cancellationToken));

	/// <summary>
	/// Asks the language server for completion and turns the answer into the controller's directive. The controller discards a
	/// superseded or canceled request; the document version and session generation checks discard a result for older text.
	/// </summary>
	private async Task<CompletionSessionDirective> GetCompletionDirectiveAsync(int offset, char? triggerCharacter, CancellationToken cancellationToken)
	{
		int requestDocumentVersion = _editorDocumentVersion;
		int requestGeneration = SessionGeneration;

		try
		{
			if (!IsIntelliSenseAvailable())
				return CompletionSessionDirective.None;

			var intelliSenseProvider = IntelliSenseProvider;

			if (intelliSenseProvider is null)
				return CompletionSessionDirective.None;

			DismissSignatureHelp();
			CloseDefinitionToolTip(true);

			CompletionContext context = triggerCharacter is char character
				? CompletionContext.ForCharacter(character)
				: CompletionContext.Invoked;

			IReadOnlyList<CompletionItem> items = await intelliSenseProvider
				.GetCompletionItemsAsync(new CompletionRequest(LanguageDocumentId, Text, offset, context), cancellationToken)
				.ConfigureAwait(true);

			if (!IsAsyncEditorResultCurrent(cancellationToken, 0, 0, requestDocumentVersion, requestGeneration))
				return CompletionSessionDirective.None;

			if (items.Count == 0)
				return CompletionSessionDirective.Close;

			var currentItems = new CompletionItem[items.Count];

			for (int i = 0; i < items.Count; i++)
				currentItems[i] = items[i].WithRequestContext(requestDocumentVersion, requestGeneration);

			(int startOffset, int endOffset) = GetCompletionWindowOffsets(offset);
			return CompletionSessionDirective.Open(currentItems, TextRange.FromBounds(startOffset, endOffset));
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception)
		{
			LogEditorFailure("Completion request", exception);
			return CompletionSessionDirective.Close;
		}
	}

	/// <inheritdoc/>
	protected override ICompletionData CreateCompletionData(CompletionItem item)
	{
		LuaThemeBrushSet brushSet = GetThemeBrushSet();

		return new CompletionData(
			item,
			completionItem => LuaCompletionIconFactory.GetIcon(completionItem.Kind, brushSet),
			CanApplyCompletionItem,
			NormalizeCompletionInsertion);
	}

	private (int StartOffset, int EndOffset) GetCompletionWindowOffsets(int offset)
	{
		int endOffset = Math.Max(0, Math.Min(offset, Document.TextLength));
		int startOffset = endOffset;

		while (startOffset > 0)
		{
			char currentChar = Document.GetCharAt(startOffset - 1);

			if (LuaLineParser.IsIdentifierCharacter(currentChar))
				startOffset--;
			else
				break;
		}

		return (startOffset, endOffset);
	}

	private static CompletionDataInsertionResult NormalizeCompletionInsertion(TextArea textArea, int replacementOffset, string insertText, int? insertCaretOffset)
	{
		TextDocument document = textArea.Document;
		DocumentLine line = document.GetLineByOffset(Math.Clamp(replacementOffset, 0, document.TextLength));
		string currentLineIndentation = LuaIndentationText.GetLeadingWhitespace(document.GetText(line));

		CompletionInsertionResult normalizedInsertion = LuaIndentationStrategy.Instance.NormalizeCompletionInsertion(new CompletionInsertionContext(
			insertText,
			insertCaretOffset,
			currentLineIndentation,
			IndentationOperations.CreateIndentationUnit(
				textArea.Options.ConvertTabsToSpaces,
				textArea.Options.IndentationSize)));

		return new CompletionDataInsertionResult(normalizedInsertion.Text, normalizedInsertion.CaretOffset);
	}
}
