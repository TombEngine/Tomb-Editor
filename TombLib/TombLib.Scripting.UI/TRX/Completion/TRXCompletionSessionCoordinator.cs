using ICSharpCode.AvalonEdit.Document;
using Nickelony.CodeKit.Editor.Wpf.Text;
using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.TRX.Completion;

namespace TombLib.Scripting.UI.TRX.Completion;

/// <summary>
/// Coordinates completion session decisions for the TRX editor.
/// </summary>
public sealed class TRXCompletionSessionCoordinator
{
	private readonly ICompletionProvider _completionProvider;
	private readonly TrxTextAnalyzer _textAnalysisService;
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
		TrxTextAnalyzer textAnalysisService,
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
	/// <param name="documentUri">The URI of the document.</param>
	/// <param name="document">The current document.</param>
	/// <param name="caretOffset">The current caret offset.</param>
	/// <param name="completionWindowIsOpen">Whether a completion window is already open.</param>
	/// <param name="cancellationToken">A token that can cancel the completion request.</param>
	/// <returns>The completion session directive to apply.</returns>
	public Task<CompletionSessionDirective> GetCtrlSpaceDirectiveAsync(
		DocumentUri documentUri,
		TextDocument document,
		int caretOffset,
		bool completionWindowIsOpen,
		CancellationToken cancellationToken = default)
	{
		if (completionWindowIsOpen || !_textAnalysisService.IsValidPositionForCtrlSpaceCompletion(new TextDocumentSnapshot(document), caretOffset))
			return Task.FromResult(CompletionSessionDirective.None);

		return CreateOpenDirectiveAsync(documentUri, document, caretOffset, cancellationToken);
	}

	/// <summary>
	/// Computes the completion session directive for text entered into the editor.
	/// </summary>
	/// <param name="documentUri">The URI of the document.</param>
	/// <param name="document">The current document.</param>
	/// <param name="caretOffset">The current caret offset.</param>
	/// <param name="inputText">The text that was entered.</param>
	/// <param name="completionWindowIsOpen">Whether a completion window is already open.</param>
	/// <param name="cancellationToken">A token that can cancel the completion request.</param>
	/// <returns>The completion session directive to apply.</returns>
	public async Task<CompletionSessionDirective> GetTextEnteredDirectiveAsync(
		DocumentUri documentUri,
		TextDocument document,
		int caretOffset,
		string inputText,
		bool completionWindowIsOpen,
		CancellationToken cancellationToken = default)
	{
		if (completionWindowIsOpen)
		{
			CompletionSessionDirective directive = await CreateOpenDirectiveAsync(documentUri, document, caretOffset, cancellationToken).ConfigureAwait(true);

			return directive != CompletionSessionDirective.None
				? CompletionSessionDirective.None
				: CompletionSessionDirective.Close;
		}

		if (ShouldTriggerCompletion(inputText))
		{
			int contextOffset = caretOffset > 0 ? caretOffset - 1 : 0;

			if (!_textAnalysisService.IsValidContextForCompletion(new TextDocumentSnapshot(document), contextOffset))
				return CompletionSessionDirective.None;

			return await CreateOpenDirectiveAsync(documentUri, document, caretOffset, cancellationToken).ConfigureAwait(true);
		}

		var source = new StringTextSnapshot(document.Text);

		if (_completionManager.ShouldTriggerCompletionOnEmptyLine(source, caretOffset))
			return await CreateOpenDirectiveAsync(documentUri, document, caretOffset, cancellationToken).ConfigureAwait(true);

		return CompletionSessionDirective.None;
	}

	private static bool ShouldTriggerCompletion(string inputText)
		=> inputText == "\"";

	private Task<CompletionSessionDirective> CreateOpenDirectiveAsync(DocumentUri documentUri, TextDocument document, int caretOffset, CancellationToken cancellationToken)
	{
		string currentWord = _textAnalysisService.GetCurrentWordBeingTyped(new TextDocumentSnapshot(document), caretOffset);
		var source = new StringTextSnapshot(document.Text);
		(int startOffset, int endOffset) = _completionManager.GetCompletionWindowOffsets(source, caretOffset, currentWord);

		var wordInfo = new CompletionWordSpan(currentWord, new TextRange(startOffset, endOffset - startOffset));
		return _kernel.GetDirectiveForWordSpanAsync(documentUri, _completionProvider, source, caretOffset, wordInfo, cancellationToken: cancellationToken);
	}
}
