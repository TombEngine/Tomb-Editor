using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Controllers.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Wpf.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Hover;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The code actions of one editor: the light bulb in the margin with its menu, and the quick fixes that the hover popup of a
/// diagnostic offers. Both take the edit of an action to the application, which applies it to every document it names.
/// </summary>
internal sealed class CodeActionFeature : IDisposable
{
	private static readonly CodeActionPresentationOptions s_presentation = new()
	{
		MenuOptions = CodeActionMenuOptions.Default with { RefreshOpenMenu = true }
	};

	private readonly TextEditor _editor;
	private readonly Func<WorkspaceEdit, Task<bool>> _applyEditAsync;
	private readonly DocumentUri _documentUri;
	private readonly CodeActionController _controller;
	private readonly CodeActionPresenter _presenter;
	private readonly DiagnosticQuickFixController? _quickFixController;
	private readonly CodeActionPresenter? _quickFixPresenter;
	private readonly ILogger? _logger;

	public CodeActionFeature(
		TextEditor editor,
		ICodeActionProvider provider,
		DocumentUri documentUri,
		bool offersQuickFixes,
		Func<WorkspaceEdit, Task<bool>> applyEditAsync,
		ILogger? logger)
	{
		_editor = editor;
		_documentUri = documentUri;
		_applyEditAsync = applyEditAsync;
		_logger = logger;

		_controller = CodeActionControllerFactory.Create(
			editor.GetCodeEditor(),
			provider,
			new CodeActionControllerHooks(BuildRequest, ApplyEditAsync: ApplyAsync),
			logger: logger);

		_presenter = new CodeActionPresenter(editor.TextArea, _controller, s_presentation);
		editor.TextArea.LeftMargins.Insert(0, _presenter.Margin);

		if (!offersQuickFixes)
			return;

		_quickFixController = DiagnosticQuickFixControllerFactory.Create(
			editor.GetCodeEditor(),
			documentUri,
			provider,
			applyEditAsync: ApplyAsync,
			logger);

		// The light-bulb margin of this presenter stays out of the editor: this controller serves the hover, and the menu opens at the popup.
		_quickFixPresenter = new CodeActionPresenter(editor.TextArea, _quickFixController.Controller, s_presentation);

		QuickFixes = new HoverQuickFixHooks(
			HasQuickFixesAsync: _quickFixController.RequestAsync,
			TryOpenQuickFixes: (_, anchor) => PostQuickFixMenu(_quickFixPresenter, anchor));
	}

	/// <summary>
	/// Gets a value that tells whether the menu of the quick fixes of the hover popup is open.
	/// </summary>
	internal bool IsQuickFixMenuOpen => _quickFixPresenter?.IsMenuOpen ?? false;

	/// <summary>
	/// Gets the hooks that give the hover popup of a diagnostic its quick-fix row, or <see langword="null"/> when the feature
	/// offers no quick fixes (the language publishes no diagnostics).
	/// </summary>
	public HoverQuickFixHooks? QuickFixes { get; }

	/// <summary>
	/// Asks the provider for the actions at the caret and opens the menu.
	/// </summary>
	/// <returns><see langword="true"/> when a menu was opened.</returns>
	public async Task<bool> OpenMenuAsync()
	{
		await _controller.RequestAsync();

		return _presenter.TryOpenMenu();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_editor.TextArea.LeftMargins.Remove(_presenter.Margin);

		_quickFixPresenter?.Dispose();
		_quickFixController?.Dispose();
		_presenter.Dispose();
		_controller.Dispose();
	}

	// The link of the hover popup asks for the menu inside its own click, and the popup, a window of its own, closes inside that click: a menu that opens there loses the mouse capture and the
	// activation to the closing popup and closes with it, so only the light bulb, which is clicked in the editor itself, opened it. The menu opens once the click has ended and the popup is gone.
	// The presenter that calls the hook ignores its answer (it exists so that a method such as TryOpenMenu(Point) binds to the hook), and the menu opens later than the call returns, so there is
	// no truthful answer to give; true says that the opening was queued.
	private bool PostQuickFixMenu(CodeActionPresenter presenter, Point anchor)
	{
		_ = _editor.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
		{
			// This runs outside the containment of the library, which wraps the hook but not what the hook queues, so a fault must end here: it would otherwise reach the dispatcher of the application.
			try
			{
				_ = presenter.TryOpenMenu(anchor);
			}
			catch (Exception exception)
			{
				_logger?.LogWarning(exception, "The quick fix menu of {Document} could not open at {Anchor} after the hover popup closed.", _documentUri, anchor);
			}
		});

		return true;
	}

	private CodeActionRequest BuildRequest(CodeActionEditorContext selection)
		=> new(_documentUri, selection.GetText(), selection.Range);

	// The library runs the edit of an action here and logs a refusal (CodeActionRunOutcome.EditRefused) itself; a command that a server runs goes through the completion and lens paths.
	private Task<bool> ApplyAsync(WorkspaceEdit edit, CancellationToken cancellationToken)
		=> _applyEditAsync(edit);
}
