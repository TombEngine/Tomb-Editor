using ICSharpCode.AvalonEdit.CodeCompletion;
using Nickelony.IDEKit.Core.Indentation;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Completion;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Completion.Commit;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Lua.Completion;
using TombLib.Scripting.Lua.Editing;
using TombLib.Scripting.Lua.Resources;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Scripting.Lua;

public sealed partial class LuaEditor
{
	private void InitializeLuaCompletion()
		=> InitializeCompletion(
			new LuaCompletionProvider(this),
			new CompletionControllerHooks
			{
				ScopeAt = GetCompletionScope,
				ContextVersionProvider = () => SessionGeneration
			},
			// The server filters its own items and the completion window ranks the rest, so the kernel keeps every item.
			kernel: new CompletionSessionKernel(filter: static (items, _) => items));

	private void CloseCompletionWindow()
	{
		// Cancel first so the in-flight provider call stops, then reject its result and close the window.
		CompletionController?.CancelInFlightRequest();
		CompletionController?.InvalidateRequests();
		CompletionPresenter.Dismiss();
	}

	private void CancelPendingCompletionRequest()
		=> CompletionController?.CancelScheduledRequest();

	private Task RequestCompletionAsync()
		=> CompletionController?.RequestAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Answers which completion scope the caret is in, so that typing opens completion only where a request makes sense.
	/// </summary>
	private CompletionScopes GetCompletionScope(int offset)
	{
		if (!CompletionEnabled || !IsIntelliSenseAvailable())
			return CompletionScopes.None;

		// A window that stays open for an identifier character filters the typed word itself, and the characters that
		// close it were handled before this answer is asked.
		if (IsCompletionWindowOpen)
			return CompletionScopes.None;

		char? triggerCharacter = offset > 0 && Document.GetCharAt(offset - 1) is '.' or ':'
			? Document.GetCharAt(offset - 1)
			: null;

		return LuaEditorInteractionRules.IsValidCompletionContext(Document, offset, triggerCharacter)
			? CompletionScopes.Code
			: CompletionScopes.None;
	}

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
		=> CompletionPresenter.ScheduleDismissWhenEmpty();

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

	private CompletionInsertion NormalizeCompletionInsertion(ITextSnapshot snapshot, int replacementOffset, CompletionInsertion insertion)
	{
		ITextLine line = snapshot.GetLineByOffset(Math.Clamp(replacementOffset, 0, snapshot.TextLength));
		string currentLineIndentation = LuaIndentationText.GetLeadingWhitespace(snapshot.GetText(line.Offset, line.Length));

		CompletionInsertionResult normalizedInsertion = LuaIndentationStrategy.Instance.NormalizeCompletionInsertion(new CompletionInsertionContext(
			insertion.Text,
			insertion.CaretOffset,
			currentLineIndentation,
			IndentationOperations.CreateIndentationUnit(
				Options.ConvertTabsToSpaces,
				Options.IndentationSize)));

		return new CompletionInsertion(normalizedInsertion.Text, normalizedInsertion.CaretOffset);
	}

	/// <summary>
	/// Asks the language server for completion items. The controller turns the answer into a decision, discards a superseded or
	/// canceled request, and opens completion on the typed characters that the provider names; the document version and session
	/// generation checks discard a result for older text.
	/// </summary>
	private sealed class LuaCompletionProvider : ICompletionProvider, ICompletionTriggerCharacters
	{
		private readonly LuaEditor _editor;

		internal LuaCompletionProvider(LuaEditor editor)
			=> _editor = editor;

		public IReadOnlyList<string> TriggerCharacters { get; } = [".", ":"];

		public async Task<IReadOnlyList<CompletionItem>> GetCompletionItemsAsync(CompletionRequest request, CancellationToken cancellationToken = default)
		{
			int requestDocumentVersion = _editor._editorDocumentVersion;
			int requestGeneration = _editor.SessionGeneration;

			try
			{
				if (!_editor.IsIntelliSenseAvailable())
					return [];

				var intelliSenseProvider = _editor.IntelliSenseProvider;

				if (intelliSenseProvider is null)
					return [];

				_editor.DismissSignatureHelp();
				_editor.CloseDefinitionToolTip(true);

				IReadOnlyList<CompletionItem> items = await intelliSenseProvider
					.GetCompletionItemsAsync(request, cancellationToken)
					.ConfigureAwait(true);

				if (!_editor.IsAsyncEditorResultCurrent(cancellationToken, 0, 0, requestDocumentVersion, requestGeneration))
					return [];

				if (items.Count == 0)
				{
					// An empty answer opens nothing, so the window of an earlier answer would stay with items that no longer apply.
					_editor.CompletionPresenter.Dismiss();
					return [];
				}

				var currentItems = new CompletionItem[items.Count];

				for (int i = 0; i < items.Count; i++)
					currentItems[i] = items[i].WithRequestContext(requestDocumentVersion, requestGeneration);

				return currentItems;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception exception)
			{
				LogEditorFailure("Completion request", exception);
				_editor.CompletionPresenter.Dismiss();
				return [];
			}
		}
	}
}
