using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Scanning;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.CodeActions;
using Nickelony.CodeKit.LanguageFeatures.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Controllers.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.Controllers.Folding;
using Nickelony.CodeKit.LanguageFeatures.Controllers.InlayHints;
using Nickelony.CodeKit.LanguageFeatures.Controllers.InlineCompletions;
using Nickelony.CodeKit.LanguageFeatures.Controllers.InlineValues;
using Nickelony.CodeKit.LanguageFeatures.Controllers.LinkedEditing;
using Nickelony.CodeKit.LanguageFeatures.Controllers.SelectionRanges;
using Nickelony.CodeKit.LanguageFeatures.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.InlineValues;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Breadcrumbs;
using Nickelony.CodeKit.LanguageFeatures.Wpf.CodeLenses;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Diagnostics;
using Nickelony.CodeKit.LanguageFeatures.Wpf.DocumentHighlights;
using Nickelony.CodeKit.LanguageFeatures.Wpf.DocumentLinks;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Folding;
using Nickelony.CodeKit.LanguageFeatures.Wpf.InlayHints;
using Nickelony.CodeKit.LanguageFeatures.Wpf.InlineCompletions;
using Nickelony.CodeKit.LanguageFeatures.Wpf.InlineValues;
using Nickelony.CodeKit.LanguageFeatures.Wpf.LinkedEditing;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombLib.Scripting.Wpf.Features;

/// <summary>
/// The feature controllers of one editor for one document: one controller for every provider that the language gave the
/// binding and that is an editor feature, created from <see cref="LanguageFeatures"/> and disposed together.
/// </summary>
/// <remarks>
/// <para>
/// A CodeKit controller serves the one document whose URI it carries, so the session is built for a document and rebuilt when
/// the document moves to another path or another language (<see cref="ScriptEditorView.Attach"/>). The session borrows the
/// providers; the feature set that owns them is disposed by the binding, never here.
/// </para>
/// <para>
/// Not editor features, so not wired here: the document symbols (outline, breadcrumbs and sticky scroll are their own items),
/// the workspace symbols (a palette mode of the studio), the workspace diagnostics (the Problems pane), the call and type
/// hierarchies (panes) and the server contracts (document synchronization, will-save, file operations, workspace folders,
/// feature refresh), which the studio drives.
/// </para>
/// </remarks>
internal sealed class ScriptEditorSession : IDisposable
{
	// The frame that the stopped location of the inline values belongs to; TombIDE has no debugger, so there is one.
	private const int StoppedFrameId = 1;

	private readonly TextEditor _editor;
	private readonly DocumentUri _documentUri;
	private readonly LanguageFeatures _features;
	private readonly ScriptEditorServices _services;
	private readonly CommentSyntax _comments;
	private readonly ScriptEditorPresentation _presentation;

	private readonly Regex? _wordPattern;
	private readonly bool _isCaseSensitive;

	private ScriptEditorSettings _settings;
	private SemanticTokenFeature? _semanticTokens;
	private bool _isDisposed;

	public ScriptEditorSession(
		TextEditor editor,
		DocumentUri documentUri,
		LanguageFeatures features,
		CommentSyntax comments,
		ScriptEditorServices services,
		ScriptEditorSettings settings,
		ScriptEditorPresentation presentation,
		ISemanticTokenStyleResolver? semanticStyles,
		BreadcrumbBar breadcrumbBar,
		Regex? wordPattern = null,
		bool isCaseSensitive = true)
	{
		_editor = editor;
		_documentUri = documentUri;
		_features = features;
		_services = services;
		_comments = comments;
		_presentation = presentation;
		_settings = settings;
		_wordPattern = wordPattern;
		_isCaseSensitive = isCaseSensitive;

		var logger = services.Logger;

		CreateDiagnosticsFamily();
		CreateCompletion();

		if (features.SignatureHelp is { } signatureHelp)
			SignatureHelp = new SignatureHelpFeature(editor, signatureHelp, documentUri, presentation, logger);

		SetSemanticTokenStyles(semanticStyles);

		if (features.DocumentLinks is { } links)
			Links = new DocumentLinkFeature(editor, links, documentUri, services.OpenLinkAsync, logger);

		Navigation = new NavigationFeature(
			editor,
			documentUri,
			features.Definitions,
			features.TypeDefinitions,
			features.Declarations,
			features.Implementations,
			features.References,
			services.NavigateToLocationAsync,
			logger);

		if (features.Rename is { } rename)
			Rename = new RenameFeature(editor, documentUri, rename);

		if (features.DocumentSymbols is { } symbols)
			Symbols = new SymbolFeature(editor, documentUri, symbols, breadcrumbBar, services.BreadcrumbFileIconFor, logger);

		if (features.Folding is { } folding)
			Folding = FoldingControllerFactory.Create(editor.TextArea, documentUri, folding, logger: logger);

		CreateHighlights();

		if (features.SelectionRanges is { } selection)
			Selection = SelectionRangeControllerFactory.Create(editor.GetCodeEditor(), documentUri, selection);

		Formatting = new FormattingFeature(
			editor,
			documentUri,
			features.Formatting,
			features.RangeFormatting,
			features.OnTypeFormatting,
			logger);

		if (features.DocumentColors is { } colors)
			Colors = new DocumentColorFeature(editor, colors, features.ColorPresentations, documentUri, logger);

		if (features.CodeLenses is { } lenses)
		{
			CodeLenses = CodeLensControllerFactory.Create(
				editor.TextArea,
				documentUri,
				lenses,
				tryRunAsync: (command, cancellationToken) => RunLensCommandAsync(lenses, command, cancellationToken),
				logger: logger);
		}

		if (features.InlayHints is { } hints)
			InlayHints = InlayHintControllerFactory.Create(editor.TextArea, documentUri, hints, logger: logger);

		if (features.InlineCompletions is { } inlineCompletions)
		{
			InlineCompletions = InlineCompletionControllerFactory.Create(
				editor.TextArea,
				documentUri,
				inlineCompletions,
				isPopupOpen: () => Completion?.Presenter.PopupPresenter.IsPopupOpen == true,
				logger: logger);
		}

		if (features.LinkedEditing is { } linked)
			LinkedEditing = LinkedEditingControllerFactory.Create(editor, documentUri, linked, logger: logger);

		if (features.InlineValues is { } values)
		{
			InlineValues = InlineValueControllerFactory.Create(editor.TextArea, documentUri, values, logger: logger);
			editor.TextArea.Caret.PositionChanged += HandleCaretMoved;
		}

		ApplySettings(settings);
	}

	/// <summary>Gets the underlined diagnostics (and the faded and struck-through tagged ones), or <see langword="null"/> when the language publishes none.</summary>
	public DiagnosticsController? Diagnostics { get; private set; }

	/// <summary>Gets the completion popup, or <see langword="null"/> when the language completes nothing.</summary>
	public CompletionFeature? Completion { get; private set; }

	/// <summary>Gets the hover popup, or <see langword="null"/> when the language answers no hover and publishes no diagnostics.</summary>
	public HoverFeature? Hover { get; private set; }

	/// <summary>Gets the signature-help popup, or <see langword="null"/> when the language has none.</summary>
	public SignatureHelpFeature? SignatureHelp { get; }

	/// <summary>Gets the light bulb and quick fixes, or <see langword="null"/> when the language has no code actions or the application applies no edits.</summary>
	public CodeActionFeature? CodeActions { get; private set; }

	/// <summary>Gets the underlined links and their Ctrl+click, or <see langword="null"/> when the language has no links.</summary>
	public DocumentLinkFeature? Links { get; }

	/// <summary>Gets the moves to definitions and the reference search.</summary>
	public NavigationFeature Navigation { get; }

	/// <summary>Gets the rename of the name at the caret, or <see langword="null"/> when the language cannot rename.</summary>
	public RenameFeature? Rename { get; }

	/// <summary>Gets the breadcrumbs and the sticky scroll over the document symbols, or <see langword="null"/> when the language has no document symbols.</summary>
	public SymbolFeature? Symbols { get; }

	/// <summary>Gets the folding controller, or <see langword="null"/> when the language has no folding ranges.</summary>
	public FoldingController? Folding { get; }

	/// <summary>
	/// Gets the marks of the symbol at the caret that the language answers, or of the word at the caret when the language answers none and
	/// <see cref="ScriptEditorSettings.WordHighlight"/> is on; <see langword="null"/> otherwise.
	/// </summary>
	public DocumentHighlightController? Highlights { get; private set; }

	/// <summary>Gets the growing and shrinking of the selection, or <see langword="null"/> when the language has no selection ranges.</summary>
	public SelectionRangeController? Selection { get; }

	/// <summary>Gets the formatting of the document, the selection and typed lines.</summary>
	public FormattingFeature Formatting { get; }

	/// <summary>Gets the color swatches, or <see langword="null"/> when the language finds no colors.</summary>
	public DocumentColorFeature? Colors { get; }

	/// <summary>Gets the inlay hints, or <see langword="null"/> when the language has none.</summary>
	public InlayHintController? InlayHints { get; }

	/// <summary>Gets the code lenses, or <see langword="null"/> when the language has none; they are idle while the setting is off.</summary>
	public CodeLensController? CodeLenses { get; }

	/// <summary>Gets the inline completions, or <see langword="null"/> when the language has none.</summary>
	public InlineCompletionController? InlineCompletions { get; }

	/// <summary>Gets the linked editing, or <see langword="null"/> when the language has none.</summary>
	public LinkedEditingController? LinkedEditing { get; }

	/// <summary>Gets the inline values of a stopped debugger, or <see langword="null"/> when the language has none.</summary>
	public InlineValueController? InlineValues { get; }

	/// <summary>Gets the semantic-token coloring, or <see langword="null"/> when the language publishes no tokens or no style resolver is set.</summary>
	public SemanticTokenFeature? SemanticTokens => _semanticTokens;

	/// <summary>
	/// Applies the settings that switch features on and off. A feature the language does not answer stays off.
	/// </summary>
	/// <param name="settings">The settings to apply.</param>
	public void ApplySettings(ScriptEditorSettings settings)
	{
		ScriptEditorSettings previous = _settings;

		_settings = settings;

		// A switch that changes what a controller is built from builds it again; a controller that only follows a flag is told.
		if (settings.AutocompleteEnabled != previous.AutocompleteEnabled)
		{
			Completion?.Dispose();
			Completion = null;

			CreateCompletion();
		}

		if (settings.LiveErrorUnderlining != previous.LiveErrorUnderlining)
		{
			DisposeDiagnosticsFamily();
			CreateDiagnosticsFamily();
		}

		// A language with a provider of its own keeps it whatever the setting says; the word at the caret is the answer of a language with none.
		if (_features.DocumentHighlights is null && settings.WordHighlight != previous.WordHighlight)
		{
			Highlights?.Dispose();
			Highlights = null;

			CreateHighlights();
		}

		Hover?.Apply(settings);

		if (InlayHints is { } hints)
			hints.IsEnabled = settings.InlayHints;

		if (InlineCompletions is { } inlineCompletions)
			inlineCompletions.IsEnabled = settings.InlineCompletions;

		if (LinkedEditing is { } linked)
			linked.IsEnabled = settings.LinkedEditing;

		if (Colors is { } colors)
			colors.IsEnabled = settings.DocumentColors;

		Symbols?.Apply(settings);

		UpdateInlineValueContext();

		if (CodeLenses is { } lenses)
			lenses.IsEnabled = settings.CodeLenses;
	}

	/// <summary>
	/// Gives the semantic tokens the resolver that maps a token type to a style; the coloring is built again for a new resolver.
	/// </summary>
	/// <param name="styleResolver">The resolver, or <see langword="null"/> to remove the coloring.</param>
	public void SetSemanticTokenStyles(ISemanticTokenStyleResolver? styleResolver)
	{
		_semanticTokens?.Dispose();
		_semanticTokens = null;

		if (_features.SemanticTokens is { } source && styleResolver is not null)
			_semanticTokens = new SemanticTokenFeature(_editor, _documentUri, _services.IdentityPolicy, source, styleResolver);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_editor.TextArea.Caret.PositionChanged -= HandleCaretMoved;

		CodeLenses?.Dispose();
		InlineValues?.Dispose();
		LinkedEditing?.Dispose();
		InlineCompletions?.Dispose();
		InlayHints?.Dispose();
		Colors?.Dispose();
		Formatting.Dispose();
		Selection?.Dispose();
		Highlights?.Dispose();
		Folding?.Dispose();
		Symbols?.Dispose();
		Navigation.Dispose();
		Links?.Dispose();
		_semanticTokens?.Dispose();
		SignatureHelp?.Dispose();
		Hover?.Dispose();
		CodeActions?.Dispose();
		Completion?.Dispose();
		Diagnostics?.Dispose();
	}

	// The diagnostics, the quick fixes that are built over them and the hover that shows them are one family: the quick fixes and the hover
	// are built from whether there are diagnostics, so a change of that switch builds the three again, in this order.
	private void CreateDiagnosticsFamily()
	{
		if (_settings.LiveErrorUnderlining && (_features.Diagnostics is not null || _features.DiagnosticsSource is not null))
		{
			Diagnostics = DiagnosticsControllerFactory.Create(
				_editor.TextArea,
				_documentUri,
				_services.IdentityPolicy,
				provider: _features.Diagnostics,
				source: _features.DiagnosticsSource,
				logger: _services.Logger);
		}

		if (_features.CodeActions is { } codeActions && _services.ApplyEditAsync is { } applyEdit)
			CodeActions = new CodeActionFeature(_editor, codeActions, _documentUri, Diagnostics is not null, applyEdit, _services.Logger);

		// A diagnostic shows under the pointer without a hover provider, so a file that is only checked gets the popup too.
		if (_features.Hover is not null || Diagnostics is not null)
		{
			Hover = new HoverFeature(
				_editor,
				_features.Hover,
				_documentUri,
				offset => Diagnostics?.FindAt(offset),
				() => Navigation,
				_presentation,
				_settings,
				_services,
				CodeActions?.QuickFixes);
		}
	}

	private void DisposeDiagnosticsFamily()
	{
		Hover?.Dispose();
		CodeActions?.Dispose();
		Diagnostics?.Dispose();

		Hover = null;
		CodeActions = null;
		Diagnostics = null;
	}

	private void CreateHighlights()
	{
		IDocumentHighlightProvider? provider = _features.DocumentHighlights ?? (_settings.WordHighlight ? new BoundedWordHighlightProvider(_wordPattern, ignoreCase: !_isCaseSensitive) : null);

		if (provider is not null)
			Highlights = DocumentHighlightControllerFactory.Create(_editor.TextArea, _documentUri, provider, logger: _services.Logger);
	}

	private void CreateCompletion()
	{
		if (_settings.AutocompleteEnabled && _features.Completion is { } completion)
			Completion = new CompletionFeature(_editor, completion, _documentUri, _comments, _presentation, _services.Logger, _services.GetCompletionImage);
	}

	private void HandleCaretMoved(object? sender, EventArgs e)
		=> UpdateInlineValueContext();

	// The stopped location is the empty range at the start of the caret line, so typing within the line keeps the context.
	private void UpdateInlineValueContext()
	{
		if (InlineValues is not { } values)
			return;

		if (!_settings.InlineValues || _editor.Document is not { } document)
		{
			values.Context = null;

			return;
		}

		int lineStart = document.GetLineByNumber(_editor.TextArea.Caret.Line).Offset;

		values.Context = new InlineValueContext(StoppedFrameId, new TextRange(lineStart, 0));
	}

	// The commands that the application answers run there, and any other command runs on the provider that offered it.
	private async Task<bool> RunLensCommandAsync(ICodeLensProvider provider, CodeActionCommand command, CancellationToken cancellationToken)
	{
		if (_services.RunCommandAsync is { } run && await run(command, cancellationToken).ConfigureAwait(true))
			return true;

		return provider is ICodeActionCommandRunner runner && await runner.TryRunAsync(command, cancellationToken).ConfigureAwait(true);
	}
}
