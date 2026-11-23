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

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The code actions of one editor: the light bulb in the margin with its menu, and the quick fixes that the hover popup of a
/// diagnostic offers. Both take the edit of an action to the application, which applies it to every document it names.
/// </summary>
internal sealed class CodeActionFeature : IDisposable
{
	private static readonly CodeActionPresentationOptions s_presentation = new()
	{
		MenuOptions = CodeActionMenuOptions.Default with { RefreshesOpenMenu = true }
	};

	private readonly TextEditor _editor;
	private readonly Func<WorkspaceEdit, Task<bool>> _applyEditAsync;
	private readonly DocumentUri _documentUri;
	private readonly ILogger? _logger;
	private readonly CodeActionController _controller;
	private readonly CodeActionPresenter _presenter;
	private readonly DiagnosticQuickFixController? _quickFixController;
	private readonly CodeActionPresenter? _quickFixPresenter;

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
			new CodeActionControllerHooks(BuildRequest, ExecuteActionAsync: ApplyAsync),
			logger: logger);

		_presenter = new CodeActionPresenter(editor.TextArea, _controller, s_presentation);
		editor.TextArea.LeftMargins.Insert(0, _presenter.Margin);

		if (!offersQuickFixes)
			return;

		_quickFixController = DiagnosticQuickFixControllerFactory.Create(
			editor.GetCodeEditor(),
			provider,
			documentUri,
			executeActionAsync: ApplyAsync,
			logger);

		// The light-bulb margin of this presenter stays out of the editor: this controller serves the hover, and the menu opens at the popup.
		_quickFixPresenter = new CodeActionPresenter(editor.TextArea, _quickFixController.Controller, s_presentation);

		QuickFixes = new HoverQuickFixHooks(
			HasQuickFixesAsync: _quickFixController.RequestAsync,
			OpenQuickFixes: (_, anchor) => _quickFixPresenter.TryOpenMenu(anchor));
	}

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

	private CodeActionRequest BuildRequest(CodeActionEditorContext selection)
		=> new(_documentUri, selection.GetText(), selection.Range);

	// An action that carries no edit changes nothing: a command that a server runs itself goes through the completion and lens paths.
	private async Task ApplyAsync(CodeAction action, CancellationToken cancellationToken)
	{
		if (action.Edit is not { } edit)
			return;

		if (!await _applyEditAsync(edit).ConfigureAwait(true))
			_logger?.LogWarning("The edit of the code action '{Title}' for {Document} was refused or only partly applied.", action.Title, _documentUri);
	}
}
