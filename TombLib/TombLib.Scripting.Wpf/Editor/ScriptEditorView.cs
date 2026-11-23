using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using Nickelony.CodeKit.Editor.Wpf.Navigation;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Breadcrumbs;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.Markdown;
using Nickelony.CodeKit.Themes;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editing;
using TombLib.Scripting.Wpf.Features;
using TombLib.Scripting.Wpf.Highlighting;
using TombLib.Scripting.Wpf.Theming;

namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// The editor of one script document: an AvalonEdit <see cref="TextEditor"/>, the CodeKit document view that keeps it in step
/// with the document store, the controllers of every editor feature the language answers, the find bar, and the editing
/// behaviours of the language configuration. One class serves every language; a language only supplies its assets and its
/// providers.
/// </summary>
/// <remarks>
/// <para>
/// A view is built for a language and a document: <see cref="Attach"/> gives it the document URI and the providers of the
/// binding (<see cref="LanguageFeatures"/>) and creates the controllers from them. The binding owns the providers and disposes
/// them; the view only borrows them, and <see cref="Dispose"/> removes the controllers. A rename of the file to another path or
/// another language calls <see cref="Attach"/> again, because a CodeKit controller serves one document.
/// </para>
/// <para>
/// The view is a WPF control and needs the UI thread. Its public methods are the operations the studio's commands call; each
/// takes no arguments and returns what happened, so a command catalog can bind it directly, and none opens a dialog.
/// </para>
/// </remarks>
public sealed class ScriptEditorView : UserControl, IDisposable
{
	private readonly ScriptEditorServices _services;
	private readonly ScriptEditorPresentation _presentation;
	private readonly ILogger _logger;

	private readonly BookmarkFeature _bookmarks;
	private readonly ChangeMarkerFeature _changeMarkers;
	private readonly SyntaxHighlightingFeature _highlighting;

	private NavigationHistoryObserver? _navigation;
	private ColorTheme? _theme;
	private ScriptEditorSession? _session;
	private ScriptEditorSettings _settings;
	private ISemanticTokenStyleResolver? _semanticTokenStyles;
	private ScriptSemanticTokenStyleResolver _themedTokenStyles;
	private ISemanticTokenStyleResolver? _appliedTokenStyles;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEditorView"/> class for a language. The view has no feature until
	/// <see cref="Attach"/> is called.
	/// </summary>
	/// <param name="viewId">The identity of the document view, unique among the views of the document store.</param>
	/// <param name="language">The language of the document.</param>
	/// <param name="resources">Resolves the language configuration file of the language.</param>
	/// <param name="services">What the editor needs from the application, or <see langword="null"/> for none.</param>
	/// <param name="settings">The settings the editor starts with, or <see langword="null"/> for the defaults.</param>
	/// <param name="publishDelay">
	/// How long typing waits before the document view publishes it to the store, or <see langword="null"/> to publish only when the
	/// coordinator asks.
	/// </param>
	public ScriptEditorView(
		string viewId,
		IScriptLanguage language,
		IScriptResourceLocator resources,
		ScriptEditorServices? services = null,
		ScriptEditorSettings? settings = null,
		TimeSpan? publishDelay = null)
	{
		ScriptLanguage = language;
		_themedTokenStyles = CreateThemedTokenStyles(language);

		_services = services ?? new ScriptEditorServices();
		_settings = settings ?? ScriptEditorSettings.Default;
		_presentation = new ScriptEditorPresentation(_services.Labels);
		_logger = _services.Logger ?? NullLogger.Instance;

		Editor = new TextEditor();

		// The editor, its text area and its text view take their colours from the keys of the theme.
		EditorSurface.ApplyStyle(Editor);

		DocumentView = new EditorDocumentView(viewId, Editor, publishDelay);
		FindBar = new FindBar(Editor)
		{
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 0, 24, 0)
		};

		ScriptLanguageConfigurationResult configuration = ScriptLanguageConfigurationReader.Read(language.Assets, resources);

		if (configuration.Issue is { } issue)
			_logger.LogWarning("The editor of {Language} uses the default language configuration: {Issue}", language.DisplayName, issue);

		Behaviors = new ScriptEditingBehaviors(Editor, configuration.Configuration)
		{
			IsPasteReindentEnabled = _settings.PasteReindent,
			IsWheelZoomEnabled = _settings.WheelZoom
		};

		// The grammar colours the bottom layer of the text view; a theme gives it its colours (Theme), the semantic tokens paint over it.
		_highlighting = new SyntaxHighlightingFeature(Editor, _logger);
		_highlighting.SetGrammar(language.Assets.Grammar.Resolve(resources));

		// The margins belong to the editor for its whole life, so the folding margin that a session installs lands after them.
		_bookmarks = new BookmarkFeature(Editor, DocumentView, _services.BookmarkStore, _services.ConfirmAsync, _services.Labels.ClearBookmarksPrompt, _logger);
		_changeMarkers = new ChangeMarkerFeature(Editor, DocumentView);

		// The bar stays out of the way until a session with symbols shows it.
		Breadcrumbs = new BreadcrumbBar { FontSize = 12.0, Visibility = Visibility.Collapsed };

		Grid layout = new();

		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		layout.RowDefinitions.Add(new RowDefinition());

		Grid.SetRow(Editor, 1);
		Grid.SetRow(FindBar, 1);

		layout.Children.Add(Breadcrumbs);
		layout.Children.Add(Editor);
		layout.Children.Add(FindBar);

		Content = layout;
	}

	/// <summary>
	/// Occurs when the user clicks the swatch of a color; the application shows its color picker for the color.
	/// </summary>
	public event EventHandler<DocumentColor>? ColorActivated;

	/// <summary>
	/// Gets the language of the document.
	/// </summary>
	public IScriptLanguage ScriptLanguage { get; private set; }

	/// <summary>
	/// Gets the AvalonEdit control that holds the text.
	/// </summary>
	public TextEditor Editor { get; }

	/// <summary>
	/// Gets the CodeKit document view that keeps the editor in step with the document store: typing is published to the store,
	/// and the store's refreshes replace only the lines that differ. The studio opens the document with this view through its
	/// coordinator.
	/// </summary>
	public EditorDocumentView DocumentView { get; }

	/// <summary>
	/// Gets the find and replace bar. The application sets its labels from its localization service and, when its key bindings
	/// route Ctrl+F, Ctrl+H and F3, turns off <see cref="FindBar.HandlesEditorKeys"/>.
	/// </summary>
	public FindBar FindBar { get; }

	/// <summary>
	/// Gets the editing behaviours of the language configuration: comments, line editing, auto-closing, indentation and zoom.
	/// </summary>
	public ScriptEditingBehaviors Behaviors { get; }

	/// <summary>
	/// Gets the URI of the document the view is attached to, or <see langword="null"/> before <see cref="Attach"/>.
	/// </summary>
	public DocumentUri? DocumentUri { get; private set; }

	/// <summary>
	/// Gets the settings that switch features on and off.
	/// </summary>
	public ScriptEditorSettings Settings => _settings;

	/// <summary>
	/// Gets or sets the colour theme whose TextMate rules colour the text of the grammar of the language; <see langword="null"/>
	/// leaves the text in the colour of the editor. A new theme recolours the text at once, without tokenizing it again. The theme
	/// colours of the editor itself (background, selection, margins) are the application's: it writes them to the resources with
	/// <c>EditorThemeColorApplier</c>.
	/// </summary>
	public ColorTheme? Theme
	{
		get => _theme;
		set
		{
			_theme = value;
			_highlighting.TokenTheme = value?.TokenTheme ?? new();
			_themedTokenStyles.Theme = value;

			UpdateTokenStyles();
		}
	}

	/// <summary>
	/// Gets or sets the resolver that replaces the styles of the theme for the semantic tokens of the language, or
	/// <see langword="null"/> (the default) for the styles of <see cref="Theme"/> (<see cref="ScriptSemanticTokenStyleResolver"/>).
	/// Without a resolver and without a theme the semantic tokens are not painted; setting it builds the coloring again.
	/// </summary>
	public ISemanticTokenStyleResolver? SemanticTokenStyles
	{
		get => _semanticTokenStyles;
		set
		{
			_semanticTokenStyles = value;

			UpdateTokenStyles();
		}
	}

	/// <summary>
	/// Gets or sets the theme that the Markdown of the hover, signature help and completion popups is rendered with. A popup that
	/// is already open keeps the old one.
	/// </summary>
	public MarkdownRenderTheme MarkdownTheme
	{
		get => _presentation.MarkdownTheme;
		set => _presentation.MarkdownTheme = value;
	}

	/// <summary>
	/// Gets the one-based numbers of the bookmarked lines, in ascending order.
	/// </summary>
	public IReadOnlyList<int> BookmarkedLines => _bookmarks.Lines;

	/// <summary>
	/// Gets the one-based numbers of the lines that differ from the text of the file, in ascending order. Every line counts as
	/// changed until the document view has the saved text of an opened document.
	/// </summary>
	public IReadOnlyList<int> ChangedLines => _changeMarkers.Lines;

	/// <summary>
	/// Gets the bar above the editor that shows the path of the caret through the symbols of the language (file, section, command).
	/// It is collapsed while the language has no document symbols or <see cref="ScriptEditorSettings.Breadcrumbs"/> is off. The
	/// application sets its colors and font from its theme.
	/// </summary>
	public BreadcrumbBar Breadcrumbs { get; }

	/// <summary>
	/// Gets the observer that reports the caret, the edits and the focus of this editor to the navigation history of the workbench
	/// (<see cref="ScriptEditorServices.NavigationHistory"/>), or <see langword="null"/> while the application supplied no history
	/// or the view is not attached. The workbench reads the place the user is at from it (<see cref="NavigationHistoryObserver.CreateLocation"/>),
	/// reports a tab that became the active one (<see cref="NavigationHistoryObserver.HandleActivated"/>), and lets only the first
	/// view of a document report its text changes (<see cref="NavigationHistoryObserver.ReportsTextChanges"/>).
	/// </summary>
	public NavigationHistoryObserver? NavigationObserver => _navigation;


	internal ScriptEditorSession? Session => _session;

	internal SyntaxHighlightingFeature Highlighting => _highlighting;

	internal BookmarkFeature Bookmarks => _bookmarks;

	/// <summary>
	/// Gives the view the document it shows and the providers of its language binding, and creates a controller for every
	/// provider that is an editor feature. A second call replaces the controllers (a file renamed to another path, or to another
	/// language).
	/// </summary>
	/// <param name="documentUri">The URI of the document; the controllers carry it in every request.</param>
	/// <param name="features">The providers of the binding; the binding owns them, the view only borrows them.</param>
	/// <param name="language">
	/// The language of the document after a rename to another language, or <see langword="null"/> to keep the current one. Its
	/// language configuration replaces the editing behaviours.
	/// </param>
	/// <param name="resources">
	/// Resolves the language configuration file of <paramref name="language"/>; required with it.
	/// </param>
	/// <exception cref="ObjectDisposedException">The view is disposed.</exception>
	public void Attach(DocumentUri documentUri, LanguageFeatures features, IScriptLanguage? language = null, IScriptResourceLocator? resources = null)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		if (language is not null)
		{
			ArgumentNullException.ThrowIfNull(resources);
			ApplyLanguage(language, resources);
		}

		_session?.Dispose();

		DocumentUri = documentUri;
		_session = new ScriptEditorSession(
			Editor,
			documentUri,
			features,
			Behaviors.Configuration.Comments,
			_services,
			_settings,
			_presentation,
			_appliedTokenStyles,
			Breadcrumbs);

		if (_session.Colors is { } colors)
			colors.ColorActivated += HandleColorActivated;

		_bookmarks.Bind(documentUri);

		// The history of the workbench follows the document through a rename; the observer lives as long as the editor.
		if (_services.NavigationHistory is { } history)
		{
			if (_navigation is null)
				_navigation = new NavigationHistoryObserver(Editor, documentUri, history);
			else
				_navigation.DocumentUri = documentUri;
		}
	}

	/// <summary>
	/// Applies the settings that switch features on and off; a feature that is off asks its provider nothing.
	/// </summary>
	/// <param name="settings">The new settings.</param>
	public void ApplySettings(ScriptEditorSettings settings)
	{
		_settings = settings;
		Behaviors.IsPasteReindentEnabled = settings.PasteReindent;
		Behaviors.IsWheelZoomEnabled = settings.WheelZoom;
		_session?.ApplySettings(settings);
	}

	// Completion, signature help and quick fixes.

	/// <summary>
	/// Asks the language for completions at the caret and shows the list (Ctrl+Space).
	/// </summary>
	/// <returns><see langword="true"/> when a list was shown.</returns>
	public Task<bool> RequestCompletionAsync()
		=> _session?.Completion?.RequestAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Shows the hover at the caret with the diagnostic there, the keyboard way to what the pointer shows after a rest (Ctrl+K Ctrl+I).
	/// </summary>
	/// <returns><see langword="true"/> when a hover or a diagnostic was shown.</returns>
	public Task<bool> ShowHoverAsync()
		=> _session?.Hover?.ShowAtCaretAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Asks the language for the signature of the call at the caret and shows it (Ctrl+Shift+Space).
	/// </summary>
	/// <returns><see langword="true"/> when a signature was shown.</returns>
	public Task<bool> RequestSignatureHelpAsync()
		=> _session?.SignatureHelp?.RequestAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Opens the code actions menu at the caret (Ctrl+.).
	/// </summary>
	/// <returns><see langword="true"/> when a menu was opened.</returns>
	public Task<bool> OpenCodeActionsAsync()
		=> _session?.CodeActions?.OpenMenuAsync() ?? Task.FromResult(false);

	// Navigation.

	/// <summary>
	/// Moves to the definition of the name at the caret (F12).
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a definition.</returns>
	public Task<bool> GoToDefinitionAsync()
		=> _session?.Navigation.GoToDefinitionAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Moves to the type definition of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a type definition.</returns>
	public Task<bool> GoToTypeDefinitionAsync()
		=> _session?.Navigation.GoToTypeDefinitionAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Moves to the declaration of the name at the caret.
	/// </summary>
	/// <returns><see langword="true"/> when the caret or the application moved to a declaration.</returns>
	public Task<bool> GoToDeclarationAsync()
		=> _session?.Navigation.GoToDeclarationAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Finds the implementations of the name at the caret and moves to the one it names.
	/// </summary>
	/// <returns>The implementations that were found; empty when there are none.</returns>
	public Task<IReadOnlyList<DefinitionLocation>> GoToImplementationAsync()
		=> _session?.Navigation.GoToImplementationAsync() ?? Task.FromResult<IReadOnlyList<DefinitionLocation>>([]);

	/// <summary>
	/// Finds every reference to the name at the caret (Shift+F12), for the references pane of the application.
	/// </summary>
	/// <returns>The references; empty when the language has no reference provider.</returns>
	public Task<IReadOnlyList<ReferenceLocation>> FindReferencesAsync()
		=> _session?.Navigation.FindReferencesAsync() ?? Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);

	/// <summary>
	/// Opens the link under the caret, as a Ctrl+click on it does (the F5 "Open link" command of the old studio).
	/// </summary>
	/// <returns><see langword="true"/> when a link was under the caret and was opened.</returns>
	public Task<bool> OpenLinkAtCaretAsync()
		=> _session?.Links?.OpenAtCaretAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Shows a place of this document: selects the range of the location, puts the caret on it and scrolls it into view. The
	/// navigation service of the workbench calls it for back, forward, last edit and a jump into this document; a location that
	/// names another document is applied to this editor all the same, so the caller opens the right view first.
	/// </summary>
	/// <param name="location">The place to show.</param>
	/// <param name="focus">Whether the editor takes the keyboard focus.</param>
	public void ShowLocation(NavigationLocation location, bool focus = true)
		=> Editor.GetCodeEditor().ApplyLocation(location, focus ? EditorFocusMode.Focus : EditorFocusMode.LeaveUnchanged);

	/// <summary>
	/// Grows the selection to the next larger syntactic range (Shift+Alt+Right).
	/// </summary>
	/// <returns><see langword="true"/> when the selection grew.</returns>
	public Task<bool> ExpandSelectionAsync()
		=> _session?.Selection?.ExpandAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Shrinks the selection back to the range it had before the last expansion (Shift+Alt+Left).
	/// </summary>
	/// <returns><see langword="true"/> when the selection shrank.</returns>
	public bool ShrinkSelection()
		=> _session?.Selection?.Shrink() ?? false;

	// Rename and formatting.

	/// <summary>
	/// Asks whether the name at the caret can be renamed; the application then asks the user for the new name.
	/// </summary>
	/// <returns>The answer of the language; unsupported when the language cannot rename.</returns>
	public Task<RenamePreparationResult> PrepareRenameAsync()
		=> _session?.Rename?.PrepareAsync() ?? Task.FromResult(RenamePreparationResult.Unsupported());

	/// <summary>
	/// Asks for the edits that rename the name at the caret; the application applies them to every document they name.
	/// </summary>
	/// <param name="newName">The new name.</param>
	/// <returns>The edits, or <see langword="null"/> when the language has none.</returns>
	public Task<WorkspaceEdit?> GetRenameEditsAsync(string newName)
		=> _session?.Rename?.GetEditsAsync(newName) ?? Task.FromResult<WorkspaceEdit?>(null);

	/// <summary>
	/// Formats the whole document with the formatter of the language, in one undo step.
	/// </summary>
	/// <returns>What the formatter did.</returns>
	public Task<FormattingOutcome> FormatDocumentAsync()
		=> _session?.Formatting.FormatAsync() ?? Task.FromResult(FormattingOutcome.NothingToApply);

	/// <summary>
	/// Formats the selected text with the formatter of the language, in one undo step.
	/// </summary>
	/// <returns>What the formatter did.</returns>
	public Task<FormattingOutcome> FormatSelectionAsync()
		=> _session?.Formatting.FormatSelectionAsync() ?? Task.FromResult(FormattingOutcome.NothingToApply);

	// Colors.

	/// <summary>
	/// Finds the color whose text holds the caret, for the command that changes a color from the keyboard.
	/// </summary>
	/// <returns>The color, or <see langword="null"/>.</returns>
	public DocumentColor? FindColorAtCaret()
		=> _session?.Colors?.FindAtCaret();

	/// <summary>
	/// Lists the ways to write a color as text.
	/// </summary>
	/// <param name="color">The color to write.</param>
	/// <param name="replacement">The color the user picked, or <see langword="null"/> to write the color as it is.</param>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The presentations; empty when the language cannot write the color.</returns>
	public Task<IReadOnlyList<ColorPresentation>> GetColorPresentationsAsync(
		DocumentColor color,
		RgbColor? replacement = null,
		CancellationToken cancellationToken = default)
		=> _session?.Colors?.GetPresentationsAsync(color, replacement, cancellationToken) ?? Task.FromResult<IReadOnlyList<ColorPresentation>>([]);

	/// <summary>
	/// Writes a presentation that <see cref="GetColorPresentationsAsync"/> returned into the document.
	/// </summary>
	/// <param name="presentation">The presentation to write.</param>
	/// <returns><see langword="true"/> when the text was changed.</returns>
	public bool ApplyColorPresentation(ColorPresentation presentation)
		=> _session?.Colors?.TryApply(presentation) ?? false;

	// Bookmarks.

	/// <summary>
	/// Adds a bookmark to the caret line, or removes the one that is there (Ctrl+B).
	/// </summary>
	public void ToggleBookmark()
		=> _bookmarks.Toggle();

	/// <summary>
	/// Moves the caret to the next bookmarked line, wrapping to the first one at the end of the document (Ctrl+.).
	/// </summary>
	/// <returns><see langword="true"/> when the document has a bookmark and the caret moved to it.</returns>
	public bool GoToNextBookmark()
		=> _bookmarks.GoToNext();

	/// <summary>
	/// Moves the caret to the previous bookmarked line, wrapping to the last one at the start of the document (Ctrl+,).
	/// </summary>
	/// <returns><see langword="true"/> when the document has a bookmark and the caret moved to it.</returns>
	public bool GoToPreviousBookmark()
		=> _bookmarks.GoToPrevious();

	/// <summary>
	/// Clears every bookmark of the document after the user agreed, through <see cref="ScriptEditorServices.ConfirmAsync"/>
	/// (Ctrl+Shift+B). Without that callback nothing is cleared.
	/// </summary>
	/// <returns><see langword="true"/> when the bookmarks were cleared.</returns>
	public Task<bool> ClearBookmarksAsync()
		=> _bookmarks.ClearAsync();

	/// <summary>
	/// Reads the stored bookmarks of the document again and puts them on the lines of the text. The view does this when it is
	/// attached and when the document view reports the text of the file; the studio calls it when it changes the store behind
	/// the editor's back.
	/// </summary>
	/// <returns>A task that completes when the bookmarks were applied or dropped.</returns>
	public Task RestoreBookmarksAsync()
		=> _bookmarks.RestoreAsync();

	// Find.

	/// <summary>
	/// Opens the find bar, seeded with the selection (Ctrl+F), or the find and replace bar (Ctrl+H).
	/// </summary>
	/// <param name="showReplace">Whether the replace row is shown.</param>
	public void OpenFindBar(bool showReplace = false)
		=> FindBar.Open(showReplace);

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_session?.Dispose();
		_session = null;

		_navigation?.Dispose();
		_highlighting.Dispose();
		_changeMarkers.Dispose();
		_bookmarks.Dispose();
		Behaviors.Dispose();
		DocumentView.Dispose();
	}

	private void ApplyLanguage(IScriptLanguage language, IScriptResourceLocator resources)
	{
		ScriptLanguageConfigurationResult configuration = ScriptLanguageConfigurationReader.Read(language.Assets, resources);

		if (configuration.Issue is { } issue)
			_logger.LogWarning("The editor of {Language} uses the default language configuration: {Issue}", language.DisplayName, issue);

		ScriptLanguage = language;
		Behaviors.Apply(configuration.Configuration);

		// The session is built again by the Attach that calls this, so the new resolver only has to replace the old one.
		ScriptSemanticTokenStyleResolver previousTokenStyles = _themedTokenStyles;

		_themedTokenStyles = CreateThemedTokenStyles(language);
		_themedTokenStyles.Theme = _theme;

		if (ReferenceEquals(_appliedTokenStyles, previousTokenStyles))
			_appliedTokenStyles = _themedTokenStyles;

		_highlighting.SetGrammar(language.Assets.Grammar.Resolve(resources));
	}

	private static ScriptSemanticTokenStyleResolver CreateThemedTokenStyles(IScriptLanguage language)
		=> new(language.Id.Value, language.Assets.GrammarScopeName, language.SemanticTokenScopes);

	// The resolver that the application set wins; otherwise the theme styles the tokens, and without a theme nothing does.
	// Another resolver builds the coloring again; the same one only needs the lines drawn again for a new theme.
	private void UpdateTokenStyles()
	{
		ISemanticTokenStyleResolver? styles = _semanticTokenStyles ?? (_theme is null ? null : _themedTokenStyles);

		if (ReferenceEquals(styles, _appliedTokenStyles))
		{
			_session?.SemanticTokens?.Redraw();

			return;
		}

		_appliedTokenStyles = styles;
		_session?.SetSemanticTokenStyles(styles);
	}

	private void HandleColorActivated(object? sender, DocumentColor color)
		=> ColorActivated?.Invoke(this, color);
}
