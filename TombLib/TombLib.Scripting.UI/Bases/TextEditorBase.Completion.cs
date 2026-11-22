using Nickelony.CodeKit.LanguageFeatures.Completion;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Completion;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Completion;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.AsyncCoordination.Requests;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using TombLib.Scripting.Completion;
using TombLib.Scripting.UI.Completion;

namespace TombLib.Scripting.UI.Bases;

public abstract partial class TextEditorBase
{
	private readonly RequestLifetime _completionRequests = new();

	private ICompletionProvider? _completionProvider;
	private CompletionControllerHooks? _completionControllerHooks;
	private CompletionControllerOptions? _completionControllerOptions;
	private CompletionSessionKernel? _completionKernel;
	private CompletionController? _completionController;
	private DocumentUri? _completionControllerDocumentUri;

	/// <summary>
	/// Gets the presenter that shows completion decisions in the completion window and its tooltip.
	/// </summary>
	protected CompletionPresenter CompletionPresenter { get; }

	/// <summary>
	/// Gets the completion controller that requests items from the provider given to <see cref="InitializeCompletion"/>, or
	/// <see langword="null"/> when the editor computes its completion decisions itself.
	/// </summary>
	protected CompletionController? CompletionController => _completionController;

	/// <summary>
	/// Gets the open completion window, which the presenter's window hook records when it creates one.
	/// </summary>
	internal CompletionPopup? ActiveCompletionWindow => _completionWindowCoordinator.IsPopupOpen ? _activeCompletionWindow : null;

	/// <summary>
	/// Gets whether the completion window is currently open.
	/// </summary>
	protected bool IsCompletionWindowOpen => _completionWindowCoordinator.IsPopupOpen;

	/// <summary>
	/// Initializes provider-driven completion for the language: the controller opens completion on typed characters and requests items
	/// from the provider. The controller serves the current <see cref="LanguageDocumentUri"/> and is rebuilt when that identifier changes.
	/// </summary>
	/// <param name="provider">The provider that answers completion requests.</param>
	/// <param name="hooks">The optional hooks that report the scope at the caret and the host context version.</param>
	/// <param name="options">The optional controller options, such as the typing trigger policy.</param>
	/// <param name="kernel">The optional kernel that turns the provider items into a decision.</param>
	protected void InitializeCompletion(
		ICompletionProvider provider,
		CompletionControllerHooks? hooks = null,
		CompletionControllerOptions? options = null,
		CompletionSessionKernel? kernel = null)
	{
		EnsureNotDisposed();
		ArgumentNullException.ThrowIfNull(provider);

		_completionProvider = provider;
		_completionControllerHooks = hooks;
		_completionControllerOptions = options;
		_completionKernel = kernel;

		RebuildCompletionController();
	}

	private void RebuildCompletionController()
	{
		if (_completionProvider is null)
			return;

		DocumentUri documentUri = LanguageDocumentUri;

		if (_completionController is not null && _completionControllerDocumentUri == documentUri)
			return;

		_completionController?.Dispose();

		_completionController = CompletionControllerFactory.Create(
			TextArea,
			documentUri,
			_completionProvider,
			CompletionPresenter,
			_completionControllerHooks,
			_completionControllerOptions,
			_completionKernel);

		_completionControllerDocumentUri = documentUri;
	}

	/// <summary>
	/// Runs a completion request whose decision the editor computes itself and shows it through <see cref="CompletionPresenter"/>.
	/// A newer request supersedes the one in flight, and a canceled or superseded decision is discarded.
	/// </summary>
	/// <param name="computeDirectiveAsync">The callback that computes the decision for this request.</param>
	/// <returns><see langword="true"/> when the decision opened or refreshed the completion window; otherwise <see langword="false"/>.</returns>
	protected async Task<bool> RequestCompletionDirectiveAsync(Func<CancellationToken, Task<CompletionSessionDirective>> computeDirectiveAsync)
	{
		EnsureNotDisposed();
		ArgumentNullException.ThrowIfNull(computeDirectiveAsync);

		bool applied = false;

		RequestOutcome outcome = await _completionRequests.RunAsync(
			computeDirectiveAsync,
			static (compute, cancellationToken) => compute(cancellationToken),
			directive => applied = CompletionPresenter.ApplyDirective(directive),
			onFailure: exception => s_logger.Warn(exception, "Completion request failed."))
			.ConfigureAwait(true);

		return outcome == RequestOutcome.Completed && applied;
	}

	/// <summary>
	/// Cancels the completion request in flight and rejects the result of every request that has not been applied yet.
	/// </summary>
	protected void CancelCompletionRequests()
		=> _completionRequests.CancelAndInvalidate();

	/// <summary>
	/// Handles Ctrl+Space to trigger completion when completion is enabled.
	/// </summary>
	/// <param name="e">The text composition event to inspect.</param>
	/// <param name="onTriggered">The action invoked when completion should be triggered.</param>
	/// <returns><see langword="true"/> if the input was handled as a completion trigger; otherwise <see langword="false"/>.</returns>
	protected bool TryHandleCtrlSpaceCompletion(TextCompositionEventArgs e, Action onTriggered)
	{
		EnsureNotDisposed();

		if (!IntelliSenseEnabled || !CompletionEnabled || !EditorCompletionTriggerHelper.IsCtrlSpaceInput(e.Text, Keyboard.Modifiers.HasFlag(ModifierKeys.Control)))
			return false;

		if (!IsCompletionWindowOpen)
			onTriggered();

		e.Handled = true;
		return true;
	}

	/// <summary>
	/// Rebases the open completion items onto the current document version and session generation.
	/// </summary>
	/// <param name="requestDocumentVersion">The logical document version of the request.</param>
	/// <param name="requestGeneration">The session generation of the request.</param>
	protected void RebaseOpenCompletionItems(int requestDocumentVersion, int requestGeneration)
	{
		CompletionPopup? completionWindow = ActiveCompletionWindow;

		if (completionWindow?.CompletionList?.CompletionData is null)
			return;

		for (int i = 0; i < completionWindow.CompletionList.CompletionData.Count; i++)
		{
			if (completionWindow.CompletionList.CompletionData[i] is CompletionData completionData)
				completionData.RebaseForCurrentDocument(requestDocumentVersion, requestGeneration);
		}
	}
}
