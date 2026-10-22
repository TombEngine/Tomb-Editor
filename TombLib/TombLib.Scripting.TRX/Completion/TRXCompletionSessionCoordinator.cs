using ICSharpCode.AvalonEdit.Document;
using Nickelony.IDEKit.Core.Text;
using Nickelony.IDEKit.LanguageFeatures.Completion;
using Nickelony.IDEKit.LanguageFeatures.Controllers.Completion.Sessions;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Scripting.TRX.Completion;

/// <summary>
/// Coordinates completion session decisions for the TRX editor.
/// </summary>
public sealed class TRXCompletionSessionCoordinator
{
	private readonly ICompletionProvider _completionProvider;
	private readonly TextAnalysisService _textAnalysisService;
	private readonly CompletionManager _completionManager;
	private readonly CompletionSessionKernel _kernel;

	/// <summary>
	/// Initializes a new instance of the <see cref="TRXCompletionSessionCoordinator"/> class.
	/// </summary>
	/// <param name="completionProvider">The completion provider used to source completion items.</param>
	/// <param name="textAnalysisService">The text analysis service used to validate completion contexts.</param>
	/// <param name="completionManager">The completion manager used to filter completion items.</param>
	public TRXCompletionSessionCoordinator(
		ICompletionProvider completionProvider,
		TextAnalysisService textAnalysisService,
		CompletionManager completionManager)
	{
		_completionProvider = completionProvider;
		_textAnalysisService = textAnalysisService;
		_completionManager = completionManager;
		_kernel = new CompletionSessionKernel(filter: completionManager.FilterCompletions);
	}

	/// <summary>
	/// Computes the completion session directive for a Ctrl+Space invocation.
	/// </summary>
	/// <param name="documentId">The identifier of the document.</param>
	/// <param name="document">The current document.</param>
	/// <param name="caretOffset">The current caret offset.</param>
	/// <param name="completionWindowIsOpen">Whether a completion window is already open.</param>
	/// <param name="cancellationToken">A token that can cancel the completion request.</param>
	/// <returns>The completion session directive to apply.</returns>
	public Task<CompletionSessionDirective> GetCtrlSpaceDirectiveAsync(
		string documentId,
		TextDocument document,
		int caretOffset,
		bool completionWindowIsOpen,
		CancellationToken cancellationToken = default)
	{
		if (completionWindowIsOpen || !_textAnalysisService.IsValidPositionForCtrlSpaceCompletion(document, caretOffset))
			return Task.FromResult(CompletionSessionDirective.None);

		return CreateOpenDirectiveAsync(documentId, document, caretOffset, cancellationToken);
	}

	/// <summary>
	/// Computes the completion session directive for text entered into the editor.
	/// </summary>
	/// <param name="documentId">The identifier of the document.</param>
	/// <param name="document">The current document.</param>
	/// <param name="caretOffset">The current caret offset.</param>
	/// <param name="inputText">The text that was entered.</param>
	/// <param name="completionWindowIsOpen">Whether a completion window is already open.</param>
	/// <param name="cancellationToken">A token that can cancel the completion request.</param>
	/// <returns>The completion session directive to apply.</returns>
	public async Task<CompletionSessionDirective> GetTextEnteredDirectiveAsync(
		string documentId,
		TextDocument document,
		int caretOffset,
		string inputText,
		bool completionWindowIsOpen,
		CancellationToken cancellationToken = default)
	{
		if (completionWindowIsOpen)
		{
			CompletionSessionDirective directive = await CreateOpenDirectiveAsync(documentId, document, caretOffset, cancellationToken).ConfigureAwait(true);

			return directive != CompletionSessionDirective.None
				? CompletionSessionDirective.None
				: CompletionSessionDirective.Close;
		}

		if (ShouldTriggerCompletion(inputText))
		{
			int contextOffset = caretOffset > 0 ? caretOffset - 1 : 0;

			if (!_textAnalysisService.IsValidContextForCompletion(document, contextOffset))
				return CompletionSessionDirective.None;

			return await CreateOpenDirectiveAsync(documentId, document, caretOffset, cancellationToken).ConfigureAwait(true);
		}

		var source = new StringTextSnapshot(document.Text, documentId);

		if (_completionManager.ShouldTriggerCompletionOnEmptyLine(source, caretOffset))
			return await CreateOpenDirectiveAsync(documentId, document, caretOffset, cancellationToken).ConfigureAwait(true);

		return CompletionSessionDirective.None;
	}

	private static bool ShouldTriggerCompletion(string inputText)
		=> inputText == "\"";

	private Task<CompletionSessionDirective> CreateOpenDirectiveAsync(string documentId, TextDocument document, int caretOffset, CancellationToken cancellationToken)
	{
		string currentWord = _textAnalysisService.GetCurrentWordBeingTyped(document, caretOffset);
		var source = new StringTextSnapshot(document.Text, documentId);
		(int startOffset, int endOffset) = _completionManager.GetCompletionWindowOffsets(source, caretOffset, currentWord);

		var wordInfo = new CompletionWordSpan(currentWord, new TextRange(startOffset, endOffset - startOffset));
		return _kernel.GetDirectiveAsync(documentId, source, caretOffset, _completionProvider, wordSpan: wordInfo, cancellationToken: cancellationToken);
	}
}
