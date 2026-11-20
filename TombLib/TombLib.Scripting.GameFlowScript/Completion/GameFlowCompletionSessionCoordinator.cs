using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Text.Identifiers;
using Nickelony.Toolkit.LocalPaths;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Documents;
using TombLib.Scripting.GameFlowScript.Services;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Scripting.GameFlowScript.Completion;

/// <summary>
/// Coordinates completion session decisions for the GameFlow editor.
/// </summary>
/// <param name="completionProvider">The completion provider used to source completion items.</param>
/// <param name="lineService">The line service used to analyze document lines.</param>
public sealed class GameFlowCompletionSessionCoordinator(GameFlowCompletionProvider completionProvider, IGameFlowScriptLineService lineService)
{
	private readonly GameFlowCompletionProvider _completionProvider = completionProvider;
	private readonly IGameFlowScriptLineService _lineService = lineService;
	private readonly CompletionSessionKernel _kernel = new();

	/// <summary>
	/// Gets the directive for whether a completion session should open at the caret.
	/// </summary>
	/// <param name="documentUri">The URI of the document.</param>
	/// <param name="document">The current document.</param>
	/// <param name="caretOffset">The caret offset.</param>
	/// <param name="completionWindowIsOpen">Whether a completion window is already open.</param>
	/// <param name="cancellationToken">A token that can cancel the completion request.</param>
	/// <returns>The completion session directive.</returns>
	public Task<CompletionSessionDirective> GetOpenDirectiveAsync(
		DocumentUri documentUri,
		TextDocument document,
		int caretOffset,
		bool completionWindowIsOpen,
		CancellationToken cancellationToken = default)
	{
		var source = new StringTextSnapshot(document.Text);

		if (completionWindowIsOpen || !ShouldShowCompletion(source, caretOffset))
			return Task.FromResult(CompletionSessionDirective.None);

		CompletionWordSpan? wordInfo = LocateWord(document, caretOffset);

		return wordInfo is null
			? Task.FromResult(CompletionSessionDirective.None)
			: _kernel.GetDirectiveForWordSpanAsync(documentUri, _completionProvider, source, caretOffset, wordInfo.Value, cancellationToken: cancellationToken);
	}

	private static CompletionWordSpan? LocateWord(TextDocument document, int caretOffset)
	{
		// TextUtilities.GetNextCaretPosition is AvalonEdit-specific and must use TextDocument.
		int wordStartOffset = TextUtilities.GetNextCaretPosition(document, caretOffset, LogicalDirection.Backward, CaretPositioningMode.WordStartOrSymbol);

		if (wordStartOffset < 0)
			return null;

		string word = document.GetText(wordStartOffset, caretOffset - wordStartOffset);
		int startOffset = word.StartsWith(':') ? caretOffset : wordStartOffset;

		// The kernel filters by the identifier prefix before the caret, matching the legacy
		// FilterByCurrentWord behavior, while the replacement range keeps WordStartOrSymbol
		// semantics plus the ':' prefix quirk.
		string filterWord = IdentifierOperations.GetWordEndingAt(document.Text, caretOffset);

		return new CompletionWordSpan(filterWord, new Nickelony.CodeKit.Text.TextRange(startOffset, caretOffset - startOffset));
	}

	private bool ShouldShowCompletion(ITextSnapshot source, int caretOffset)
	{
		if (source.TextLength == 0 || caretOffset < 0 || caretOffset > source.TextLength)
			return false;

		ITextLine line = source.GetLineByOffset(caretOffset);
		string currentLineText = _lineService.EscapeComments(source.GetText(line.Offset, line.Length)).Trim();
		return EditorCompletionTriggerHelper.IsSingleCharacterLine(currentLineText);
	}
}
