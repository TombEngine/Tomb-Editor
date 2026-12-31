using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Editing;
using ICSharpCode.AvalonEdit.Folding;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.LineEditing;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using Nickelony.CodeKit.Editor.Wpf.Gutter;
using Nickelony.CodeKit.Editor.Wpf.Navigation;
using Nickelony.CodeKit.Editor.Wpf.Overview;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using Nickelony.CodeKit.LanguageFeatures.Controllers.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.DocumentSymbols;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.SignatureHelp;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Wpf.Breadcrumbs;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.Markdown;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombLib.Scripting.Editing;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Editing;
using TombLib.Scripting.Wpf.Features;
using TombLib.Scripting.Wpf.Highlighting;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Theming.Wpf;

namespace TombLib.Scripting.Wpf.Editor;

/// <summary>
/// The editor of one script document: an AvalonEdit <see cref="TextEditor"/>, the CodeKit document view that keeps it in step
/// with the document store, the controllers of every editor feature the language answers, the find bar, and the editing
/// behaviors of the language configuration. One class serves every language, plain text included; a language only supplies its
/// assets and its providers.
/// </summary>
/// <remarks>
/// <para>
/// A view is built for a language and a document. <see cref="OpenAsync"/> is the one call that binds it: it gives the view the
/// document URI and the providers of the binding (<see cref="LanguageFeatures"/>), creates the controllers from them, and opens the
/// document in the coordinator of the document store with the view's <see cref="DocumentView"/>, so that the controllers and the
/// store always name the same document. The binding owns the providers and disposes them; the view only borrows them.
/// </para>
/// <para>
/// A rename of the document in the store moves the view with it: the view follows its document view's new URI and builds its
/// controllers again (a CodeKit controller serves one document), so the studio makes no call for it. Only a rename that changes the
/// language needs one, <see cref="Attach"/> with the new language and the new providers. <see cref="Dispose"/> leaves the coordinator
/// first, then removes the controllers and the document view, so the coordinator never refreshes a view that is half gone; the studio
/// disposes the view before it disposes the feature set of the binding.
/// </para>
/// <para>
/// The view is a WPF control and needs the UI thread. It implements <see cref="IScriptEditorCommands"/>, the operations the studio's
/// commands call; each takes no arguments and returns what happened, and none opens a dialog. The studio's command handlers hold that
/// interface, not this class.
/// </para>
/// </remarks>
public sealed class ScriptEditorView : UserControl, IScriptEditorCommands, IDisposable
{
	private readonly ScriptEditorServices _services;
	private readonly IScriptResourceLocator _resources;
	private readonly ScriptEditorPresentation _presentation;
	private readonly ILogger _logger;

	private readonly IDisposable _gutter;
	private readonly BookmarkFeature _bookmarks;
	private readonly ChangeMarkerFeature _changeMarkers;
	private readonly OverviewFeature _overview;
	private readonly AdornmentsFeature _adornments;
	private readonly SyntaxHighlightingFeature _highlighting;

	private IDocumentViewCoordinator? _coordinator;
	private LanguageFeatures? _features;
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
	/// <see cref="OpenAsync"/> or <see cref="Attach"/> is called.
	/// </summary>
	/// <param name="viewId">The identity of the document view, unique among the views of the document store.</param>
	/// <param name="language">The language of the document; <see cref="PlainTextLanguage"/> for a file no language claims.</param>
	/// <param name="resources">Resolves the files that the assets of the language name.</param>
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
		_resources = resources;
		_themedTokenStyles = CreateThemedTokenStyles(language);

		_services = services ?? new ScriptEditorServices { IdentityPolicy = new() };
		_settings = settings ?? ScriptEditorSettings.Default;
		_presentation = new ScriptEditorPresentation(_services.Labels);
		_logger = _services.Logger ?? NullLogger.Instance;

		Editor = new TextEditor();

		// The editor, its text area and its text view take their colors from the keys of the theme.
		EditorSurface.ApplyStyle(Editor);

		// The code takes the rendering of the code editor: aliased with the window on Classic, or anti-aliased in the choice "Smooth in the script editor". Only the text editor takes it, so the
		// other parts of the view (the breadcrumbs, the find bar, the overview ruler) keep the rendering of the window. Where the theme service does not write the keys (a host without one) the
		// editor keeps the rendering of the window too.
		Editor.SetResourceReference(TextOptions.TextRenderingModeProperty, TextRenderingKeys.EditorRenderingMode);
		Editor.SetResourceReference(TextOptions.TextFormattingModeProperty, TextRenderingKeys.EditorFormattingMode);

		// The line numbers come first, so the margins that the features add land in front of them.
		Editor.FontSize = _settings.FontSize;
		Editor.ShowLineNumbers = _settings.ShowLineNumbers;

		// Padded line numbers with the caret line marked, no dotted separator, and a padded edge before the text; scrolling past the last line as a code editor does.
		_gutter = EditorGutter.Apply(Editor);
		Editor.Options.AllowScrollBelowDocument = true;

		ApplyAppearance(_settings);

		DocumentView = new EditorDocumentView(viewId, Editor, publishDelay);
		FindBar = new FindBar(Editor)
		{
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0, 0, 24, 0)
		};

		ScriptLanguageConfigurationResult configuration = ReadConfiguration(language);

		Behaviors = new ScriptEditingBehaviors(Editor, configuration.Configuration);
		Behaviors.ZoomChanged += HandleZoomChanged;

		ApplyBehaviors(_settings);

		// The grammar colors the bottom layer of the text view; a theme gives it its colors (Theme), the semantic tokens paint over it.
		_highlighting = new SyntaxHighlightingFeature(Editor, _logger);
		_highlighting.SetGrammar(language.Assets.ResolveGrammar(resources));

		// The code of the Markdown in the popups takes the highlighter of the editor.
		_presentation.CodeBlocks = new PopupCodeHighlighting(ResolveFenceGrammar, () => _highlighting.TokenTheme, _logger).Install;

		// What the editor draws over the text for the reader of code: guides, bracket colors, boxes for invisible characters.
		_adornments = new AdornmentsFeature(Editor, configuration.Configuration, _settings, language.HasNestedBrackets);

		// The lines inside a multi-line string keep their whitespace when the indentation is converted; the grammar knows which they are.
		Indentation = new ScriptIndentation(Editor, () => _highlighting.Session?.GetLineNumbersInsideStrings());

		// The margins belong to the editor for its whole life, so the folding margin that a session installs lands after them.
		_bookmarks = new BookmarkFeature(Editor, DocumentView, _services.BookmarkStore, _services.ConfirmAsync, _services.Labels.ClearBookmarksPrompt, _services.Labels.ClearBookmarksCaption, _logger);
		_changeMarkers = new ChangeMarkerFeature(Editor, DocumentView);

		// The code scroll map: a strip in a column beside the editor. The minimap takes the colors of the tokens of the grammar.
		_overview = new OverviewFeature(Editor, FindBar.Controller, _changeMarkers.Source, _bookmarks.Source);
		_overview.Apply(_settings.OverviewRuler, _settings.Minimap, _settings.MinimapOptions);
		_overview.FollowColors(_highlighting.Session);

		_highlighting.SessionChanged += HandleHighlightingSessionChanged;

		// The bar stays out of the way until a session with symbols shows it.
		Breadcrumbs = new BreadcrumbBar { FontSize = 12.0, Visibility = Visibility.Collapsed, IconFactory = _services.BreadcrumbIconFor };

		Grid layout = new();

		layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		layout.RowDefinitions.Add(new RowDefinition());
		layout.ColumnDefinitions.Add(new ColumnDefinition());
		layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		Grid.SetColumnSpan(Breadcrumbs, 2);
		Grid.SetRow(Editor, 1);
		Grid.SetRow(FindBar, 1);
		Grid.SetRow(_overview.Ruler, 1);
		Grid.SetColumn(_overview.Ruler, 1);

		layout.Children.Add(Breadcrumbs);
		layout.Children.Add(Editor);
		layout.Children.Add(FindBar);
		layout.Children.Add(_overview.Ruler);

		Content = layout;

		DocumentView.DocumentRenamed += HandleDocumentRenamed;
	}

	/// <summary>
	/// Occurs when the user clicks the swatch of a color; the application shows its color picker for the color.
	/// </summary>
	public event EventHandler<DocumentColor>? ColorActivated;

	/// <inheritdoc/>
	public event EventHandler? ZoomChanged;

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
	/// and the store's refreshes replace only the lines that differ. <see cref="OpenAsync"/> opens the document with this view in the
	/// coordinator; a studio that needs the open result of another kind (a new untitled document, a path to open) passes it to
	/// the coordinator itself and calls <see cref="Attach"/> first with the URI that the coordinator will open.
	/// </summary>
	public EditorDocumentView DocumentView { get; }

	/// <summary>
	/// Gets the find and replace bar. The application sets its labels from its localization service and, when its key bindings
	/// route Ctrl+F, Ctrl+H and F3, turns off <see cref="FindBar.HandleEditorKeys"/>.
	/// </summary>
	public FindBar FindBar { get; }

	/// <summary>
	/// Gets the editing behaviors of the language configuration: comments, line editing, auto-closing, indentation and zoom.
	/// </summary>
	public ScriptEditingBehaviors Behaviors { get; }

	/// <summary>
	/// Gets the indentation of the document: what the Tab key inserts, how wide a level is, where that comes from, and the commands that
	/// detect it from the text or convert the text. <see cref="OpenAsync"/> seeds it.
	/// </summary>
	public ScriptIndentation Indentation { get; }

	/// <summary>
	/// Gets the strip beside the editor that shows the whole document with the marks of the diagnostics, the find matches, the selection, the caret line,
	/// the bookmarks and the changed lines, and the minimap. It is collapsed while <see cref="ScriptEditorSettings.OverviewRuler"/> is off.
	/// </summary>
	public OverviewRuler Overview => _overview.Ruler;

	/// <summary>
	/// Gets the URI of the document the view is attached to, or <see langword="null"/> before <see cref="OpenAsync"/> or
	/// <see cref="Attach"/>. It follows a rename of the document in the store.
	/// </summary>
	public DocumentUri? DocumentUri { get; private set; }

	/// <summary>
	/// Gets the providers of the language binding that the view was attached with, or <see langword="null"/> before <see cref="OpenAsync"/> or
	/// <see cref="Attach"/>. The binding owns them; the application reads them to tell a binding about what the view cannot see (a file that
	/// changed on disk, <c>IIrisScriptProjectNotifications</c> on the document synchronization target).
	/// </summary>
	public LanguageFeatures? Features => _features;

	/// <summary>
	/// Gets the settings that switch features on and off.
	/// </summary>
	public ScriptEditorSettings Settings => _settings;

	/// <summary>
	/// Gets or sets the color theme whose TextMate rules color the text of the grammar of the language; <see langword="null"/>
	/// leaves the text in the color of the editor. A new theme recolors the text at once, without tokenizing it again. The theme
	/// colors of the editor itself (background, selection, margins) are the application's: it writes them to the resources with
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

	/// <inheritdoc/>
	public IReadOnlyList<int> BookmarkedLines => _bookmarks.Lines;

	/// <inheritdoc/>
	public IReadOnlyList<int> ChangedLines => _changeMarkers.Lines;

	/// <inheritdoc/>
	public int ZoomLevel => Behaviors.ZoomLevel;

	/// <summary>
	/// Gets the bar above the editor that shows the path of the caret through the symbols of the language (file, section, command).
	/// It is collapsed while the language has no document symbols or <see cref="ScriptEditorSettings.Breadcrumbs"/> is off. The
	/// application sets its colors and font from its theme.
	/// </summary>
	public BreadcrumbBar Breadcrumbs { get; }

	/// <summary>
	/// Gets the observer that reports the caret, the edits and the focus of this editor to the navigation history of the workbench
	/// (<see cref="ScriptEditorServices.NavigationHistory"/>), or <see langword="null"/> while the application supplied no history
	/// or the view is not attached. The workbench reads the place the user is at from it (<see cref="NavigationHistoryObserver.CaptureLocation"/>),
	/// reports a tab that became the active one (<see cref="NavigationHistoryObserver.HandleActivated"/>), and lets only the first
	/// view of a document report its text changes (<see cref="NavigationHistoryObserver.ReportTextChanges"/>).
	/// </summary>
	public NavigationHistoryObserver? NavigationObserver => _navigation;

	internal ScriptEditorSession? Session => _session;

	internal SyntaxHighlightingFeature Highlighting => _highlighting;

	/// <summary>
	/// Gets the look and the texts that the popups of the editor share, which a test renders Markdown with.
	/// </summary>
	internal ScriptEditorPresentation Presentation => _presentation;

	internal AdornmentsFeature Adornments => _adornments;

	internal OverviewFeature OverviewTracks => _overview;

	/// <summary>
	/// Colors a text with the syntax highlighting of this editor, so a hint outside the editor (the argument hint of the status bar) reads like the code.
	/// </summary>
	/// <param name="text">The text of one line.</param>
	/// <returns>The colored parts; empty while the language has no readable grammar.</returns>
	public IReadOnlyList<ScriptTextColor> GetSyntaxColors(string text)
		=> _highlighting.Colorize(text);

	internal BookmarkFeature Bookmarks => _bookmarks;

	/// <summary>
	/// Binds the view to a document and to the coordinator of the document store in one call: gives the view the document URI and the
	/// providers of its language binding (the controllers are created from them, as <see cref="Attach"/> does), then opens the
	/// document in the coordinator with <see cref="DocumentView"/>. The controllers and the store therefore name the same document,
	/// and the view leaves the coordinator again when it is disposed.
	/// </summary>
	/// <param name="coordinator">The coordinator of the document store; it must have the document of <paramref name="documentUri"/> open.</param>
	/// <param name="documentUri">The URI of the document, as the store knows it.</param>
	/// <param name="features">The providers of the binding; the binding owns them, the view only borrows them.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns>
	/// What the coordinator did. When the outcome is not <see cref="DocumentViewCoordinatorOpenOutcome.Opened"/> or
	/// <see cref="DocumentViewCoordinatorOpenOutcome.AlreadyOpen"/> the view shows no document and the caller disposes it.
	/// </returns>
	/// <exception cref="InvalidOperationException">The view is open in a coordinator already.</exception>
	/// <exception cref="ObjectDisposedException">The view is disposed.</exception>
	public async Task<DocumentViewCoordinatorOpenResult> OpenAsync(
		IDocumentViewCoordinator coordinator,
		DocumentUri documentUri,
		LanguageFeatures features,
		CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		if (_coordinator is not null)
			throw new InvalidOperationException("The view is open in a coordinator already.");

		Attach(documentUri, features);

		DocumentViewCoordinatorOpenResult result = await coordinator.AttachViewAsync(documentUri, DocumentView, cancellationToken).ConfigureAwait(true);

		if (result.Outcome is not (DocumentViewCoordinatorOpenOutcome.Opened or DocumentViewCoordinatorOpenOutcome.AlreadyOpen))
			return result;

		// The view was disposed while the coordinator opened the document: it leaves again at once.
		if (_isDisposed)
		{
			coordinator.DetachView(DocumentView);

			return result;
		}

		_coordinator = coordinator;

		// The text is in the editor now, so what it shows can be read.
		Indentation.Seed(documentUri.LocalPath, _settings);

		return result;
	}

	/// <summary>
	/// Gives the view the document it shows and the providers of its language binding, and creates a controller for every
	/// provider that is an editor feature. A second call replaces the controllers: the studio calls it when a file is renamed to
	/// another language (a rename that keeps the language needs no call, the view follows it). Use <see cref="OpenAsync"/> to bind a
	/// view to a coordinator; call this directly only for a view that shows a document the studio opens through the coordinator itself,
	/// and then before it does, with the URI it opens, because the controllers carry that URI in every request.
	/// </summary>
	/// <param name="documentUri">
	/// The URI of the document; once the document view is open, it must be the URI of that document (a debug build asserts it).
	/// </param>
	/// <param name="features">The providers of the binding; the binding owns them, the view only borrows them.</param>
	/// <param name="language">
	/// The language of the document after a rename to another language, or <see langword="null"/> to keep the current one. Its
	/// language configuration and grammar replace those of the old language.
	/// </param>
	/// <exception cref="ObjectDisposedException">The view is disposed.</exception>
	public void Attach(DocumentUri documentUri, LanguageFeatures features, IScriptLanguage? language = null)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);

		Debug.Assert(
			DocumentView.DocumentUri is not { } opened || _services.IdentityPolicy.Comparer.Equals(opened, documentUri),
			"The controllers of the view must carry the URI that its document view was opened with.");

		if (language is not null)
			ApplyLanguage(language);

		_session?.Dispose();

		_features = features;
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
			Breadcrumbs,
			Behaviors.Configuration.WordPattern,
			ScriptLanguage.IsCaseSensitive);

		_adornments.MoveBracketsToEnd();

		if (_session.Colors is { } colors)
			colors.ColorActivated += HandleColorActivated;

		_overview.FollowDiagnostics(_session.Diagnostics);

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
	/// Applies the settings: the look of the text, the typing aids and the features of the language. Every one takes effect at
	/// once; a feature that is off asks its provider nothing.
	/// </summary>
	/// <param name="settings">The new settings.</param>
	public void ApplySettings(ScriptEditorSettings settings)
	{
		ScriptEditorSettings previous = _settings;

		_settings = settings;

		ApplyAppearance(settings);

		if (previous.ShowLineNumbers != settings.ShowLineNumbers)
			ShowLineNumbers(settings.ShowLineNumbers);

		ApplyBehaviors(settings);

		// A new default reaches a document whose indentation the user did not choose; a choice stays.
		if (Indentation.Source != ScriptIndentationSource.Chosen
			&& (previous.InsertSpaces != settings.InsertSpaces || previous.TabSize != settings.TabSize || previous.DetectIndentation != settings.DetectIndentation))
		{
			Indentation.Seed(DocumentUri?.LocalPath, settings);
		}

		_session?.ApplySettings(settings);

		// The settings can build the diagnostics controller again (live underlining), so the ruler follows the one that is there now.
		_overview.Apply(settings.OverviewRuler, settings.Minimap, settings.MinimapOptions);
		_overview.FollowDiagnostics(_session?.Diagnostics);

		_adornments.Apply(settings);
		_adornments.MoveBracketsToEnd();
	}

	// Completion, signature help and quick fixes.

	/// <inheritdoc/>
	public Task<bool> RequestCompletionAsync()
		=> _session?.Completion?.RequestAsync() ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> ShowHoverAsync()
		=> _session?.Hover?.ShowAtCaretAsync() ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> RequestSignatureHelpAsync()
		=> _session?.SignatureHelp?.RequestAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Asks the language for the signature at the caret without showing a popup, for a status bar that keeps the argument hint in view.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>The signature and the parameter under the caret, or <see langword="null"/> when the language has no signature help or the caret is not in a call.</returns>
	public async Task<SignatureHelpInformation?> GetSignatureHelpAsync(CancellationToken cancellationToken = default)
	{
		if (_features?.SignatureHelp is not { } provider || DocumentUri is not { } documentUri)
			return null;

		string text = Editor.Text;

		return await provider.GetSignatureHelpAsync(new SignatureHelpRequest(documentUri, text, Math.Min(Editor.CaretOffset, text.Length)), cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public Task<bool> OpenCodeActionsAsync()
		=> _session?.CodeActions?.OpenMenuAsync() ?? Task.FromResult(false);

	// Navigation.

	/// <inheritdoc/>
	public Task<bool> GoToDefinitionAsync()
		=> _session?.Navigation.GoToDefinitionAsync() ?? Task.FromResult(false);

	/// <summary>
	/// Goes to the definition of the item at an offset, with the call that a Ctrl+click on the item makes (the caret does not have to be there).
	/// </summary>
	/// <param name="offset">The offset of the item.</param>
	/// <returns><see langword="true"/> when the caret or the application moved to a definition.</returns>
	public Task<bool> GoToDefinitionAtAsync(int offset)
		=> _session?.Navigation.GoToDefinitionAtAsync(offset) ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> GoToTypeDefinitionAsync()
		=> _session?.Navigation.GoToTypeDefinitionAsync() ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<bool> GoToDeclarationAsync()
		=> _session?.Navigation.GoToDeclarationAsync() ?? Task.FromResult(false);

	/// <inheritdoc/>
	public Task<ImplementationResult> GoToImplementationAsync()
		=> _session?.Navigation.GoToImplementationAsync() ?? Task.FromResult(ImplementationResult.None);

	/// <inheritdoc/>
	public Task<IReadOnlyList<ReferenceLocation>> FindReferencesAsync()
		=> _session?.Navigation.FindReferencesAsync() ?? Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);

	/// <summary>
	/// Finds every reference to the name at an offset, which the references pane lists for the item under the pointer.
	/// </summary>
	/// <param name="offset">The offset of the name.</param>
	/// <returns>The references; empty when the language has no reference provider.</returns>
	public Task<IReadOnlyList<ReferenceLocation>> FindReferencesAtAsync(int offset)
		=> _session?.Navigation.FindReferencesAtAsync(offset) ?? Task.FromResult<IReadOnlyList<ReferenceLocation>>([]);

	/// <inheritdoc/>
	public Task<bool> OpenLinkAtCaretAsync()
		=> _session?.Links?.OpenAtCaretAsync() ?? Task.FromResult(false);

	/// <remarks>
	/// The navigation service of the workbench calls it for back, forward, last edit and a jump into this document; a location that
	/// names another document is applied to this editor all the same, so the caller opens the right view first.
	/// </remarks>
	/// <inheritdoc/>
	public void ShowLocation(NavigationLocation location, bool focus = true)
		=> Editor.GetCodeEditor().ApplyLocation(location, focus ? EditorFocusMode.Focus : EditorFocusMode.LeaveUnchanged);

	/// <inheritdoc/>
	public Task<bool> ExpandSelectionAsync()
		=> _session?.Selection?.ExpandAsync() ?? Task.FromResult(false);

	/// <inheritdoc/>
	public bool ShrinkSelection()
		=> _session?.Selection?.Shrink() ?? false;

	// Rename and formatting.

	/// <inheritdoc/>
	public Task<RenamePreparationResult> PrepareRenameAsync()
		=> _session?.Rename?.PrepareAsync() ?? Task.FromResult(RenamePreparationResult.Unsupported());

	/// <inheritdoc/>
	public Task<RenameResult> GetRenameEditsAsync(string newName)
		=> _session?.Rename?.GetEditsAsync(newName) ?? Task.FromResult(RenameResult.Unsupported());

	/// <inheritdoc/>
	public Task<FormattingOutcome> FormatDocumentAsync()
		=> _session?.Formatting.FormatAsync() ?? Task.FromResult(FormattingOutcome.NothingToApply);

	/// <inheritdoc/>
	public Task<FormattingOutcome> FormatSelectionAsync()
		=> _session?.Formatting.FormatSelectionAsync() ?? Task.FromResult(FormattingOutcome.NothingToApply);

	/// <inheritdoc/>
	public void TrimTrailingWhitespace()
		=> Behaviors.TrimTrailingWhitespace();

	/// <summary>
	/// Applies the pass that a save makes over the text: the final newline and the trim of trailing whitespace, in one undo step. The trim spares the line of the caret, the lines
	/// of the carets of the other editors of the document, and the lines inside a multi-line string of the language.
	/// </summary>
	/// <param name="options">What the pass changes.</param>
	/// <param name="otherCaretOffsets">The offsets of the carets of the other editors of the document, or <see langword="null"/> for none.</param>
	/// <returns><see langword="true"/> when the text changed; always <see langword="false"/> for a read-only editor.</returns>
	public bool ApplySavePass(SavePassOptions options, IReadOnlyList<int>? otherCaretOffsets = null)
		=> !Editor.IsReadOnly && Behaviors.ApplySavePass(options, otherCaretOffsets, _highlighting.Session?.GetLineNumbersInsideStrings());

	// Colors.

	/// <inheritdoc/>
	public DocumentColor? FindColorAtCaret()
		=> _session?.Colors?.FindAtCaret();

	/// <inheritdoc/>
	public Task<IReadOnlyList<ColorPresentation>> GetColorPresentationsAsync(
		DocumentColor color,
		RgbColor? replacement = null,
		CancellationToken cancellationToken = default)
		=> _session?.Colors?.GetPresentationsAsync(color, replacement, cancellationToken) ?? Task.FromResult<IReadOnlyList<ColorPresentation>>([]);

	/// <inheritdoc/>
	public bool ApplyColorPresentation(ColorPresentation presentation)
		=> _session?.Colors?.TryApply(presentation) ?? false;

	// Comments, line editing and zoom (the behaviors of the language configuration).

	/// <inheritdoc/>
	public void CommentLines()
		=> Behaviors.CommentLines();

	/// <inheritdoc/>
	public void UncommentLines()
		=> Behaviors.UncommentLines();

	/// <inheritdoc/>
	public void ToggleLineComment()
		=> Behaviors.ToggleLineComment();

	/// <inheritdoc/>
	public void ToggleBlockComment()
		=> Behaviors.ToggleBlockComment();

	/// <inheritdoc/>
	/// <remarks>A read-only editor keeps its text: the answer is <see langword="false"/>.</remarks>
	public bool EditLines(LineEditKind kind)
		=> !Editor.IsReadOnly && Behaviors.EditLines(kind);

	/// <inheritdoc/>
	public bool MoveToMatchingBracket()
		=> Behaviors.MoveToMatchingBracket();

	/// <inheritdoc/>
	public void ZoomIn()
		=> Behaviors.ZoomIn();

	/// <inheritdoc/>
	public void ZoomOut()
		=> Behaviors.ZoomOut();

	/// <inheritdoc/>
	public void ResetZoom()
		=> Behaviors.ResetZoom();

	// Bookmarks.

	/// <inheritdoc/>
	public void ToggleBookmark()
		=> _bookmarks.Toggle();

	/// <inheritdoc/>
	public bool GoToNextBookmark()
		=> _bookmarks.GoToNext();

	/// <inheritdoc/>
	public bool GoToPreviousBookmark()
		=> _bookmarks.GoToPrevious();

	/// <remarks>
	/// The question is asked through <see cref="ScriptEditorServices.ConfirmAsync"/>, with the text of
	/// <see cref="ScriptEditorLabels.ClearBookmarksPrompt"/> and the caption <see cref="ScriptEditorLabels.ClearBookmarksCaption"/>.
	/// </remarks>
	/// <inheritdoc/>
	public Task<bool> ClearBookmarksAsync()
		=> _bookmarks.ClearAsync();

	/// <remarks>
	/// The view does this when it is attached and when the document view reports the text of the file; the studio calls it when it
	/// changes the store behind the editor's back.
	/// </remarks>
	/// <inheritdoc/>
	public Task RestoreBookmarksAsync()
		=> _bookmarks.RestoreAsync();

	// Find.

	/// <inheritdoc/>
	public void OpenFindBar(bool showReplace = false)
		=> FindBar.Open(showReplace);

	/// <summary>
	/// Gets the innermost block of the text that holds an offset, which a find can be limited to: the section or the function of the document symbols of the language, else
	/// the fold that holds the offset.
	/// </summary>
	/// <param name="offset">The offset in the text.</param>
	/// <returns>The block with its name, or <see langword="null"/> when the language has no symbols or folds there.</returns>
	/// <remarks>
	/// A symbol is a block when it spans more than one line, so a variable or a command of one line is no scope. The symbols are those of the last pass of the language
	/// service, and a range that an edit made longer than the text is cut to the text.
	/// </remarks>
	public FindBlock? GetBlockAt(int offset)
	{
		int length = Editor.Document?.TextLength ?? 0;

		// The offsets of a snapshot that an edit has overtaken address text that is gone, so only a snapshot of the text on show is read; the folds answer otherwise.
		if (_session?.Symbols?.Symbols is { IsSnapshotCurrent: true, Snapshot: { } snapshot } && InnermostSymbolBlock(snapshot.Symbols, offset, snapshot.LineMap, length) is { } block)
			return block;

		return FoldBlockAt(offset);
	}

	/// <summary>
	/// Asks the document symbols now, through the controller that the breadcrumbs and the sticky scroll share, so a panel reads the one answer instead of asking the provider again.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the request.</param>
	/// <returns>
	/// The snapshot when it answers the text on show; <see langword="null"/> when the language has no symbols, the provider gave no answer, or an edit overtook the answer
	/// (a panel then keeps what it shows).
	/// </returns>
	public async Task<DocumentSymbolSnapshot?> RefreshSymbolsAsync(CancellationToken cancellationToken = default)
	{
		if (_session?.Symbols?.Symbols is not { } controller)
			return null;

		await controller.RefreshAsync(cancellationToken).ConfigureAwait(true);

		return controller.IsSnapshotCurrent ? controller.Snapshot : null;
	}

	// A section or a module of a script runs to the next one, so the comments and the blank lines after its last statement belong to it; a function ends where the language says.
	private static FindBlock? InnermostSymbolBlock(IReadOnlyList<DocumentSymbol> symbols, int offset, TextLineMap lines, int textLength)
	{
		for (int i = 0; i < symbols.Count; i++)
		{
			DocumentSymbol symbol = symbols[i];

			if (symbol.Range is not { } declared)
				continue;

			int end = declared.EndOffset;

			if (symbol.Kind == DocumentSymbolKind.Section || symbol.Kind == DocumentSymbolKind.Module)
				end = i + 1 < symbols.Count && symbols[i + 1].Range is { } next ? Math.Max(end, next.Offset) : Math.Max(end, textLength);

			if (offset < declared.Offset || offset > end)
				continue;

			if (InnermostSymbolBlock(symbol.Children, offset, lines, textLength) is { } inner)
				return inner;

			var range = TextRange.FromBounds(declared.Offset, end);

			if (lines.GetPosition(range.Offset).Line != lines.GetPosition(range.EndOffset).Line)
				return new FindBlock(symbol.Name, range);
		}

		return null;
	}

	// The fold that holds the offset and starts last is the innermost one; a fold has a title only when the language gives it one, so its first line names it otherwise.
	private FindBlock? FoldBlockAt(int offset)
	{
		if (Editor.TextArea.TextView.Services.GetService(typeof(FoldingManager)) is not FoldingManager folds || Editor.Document is not { } document)
			return null;

		FoldingSection? fold = folds.GetFoldingsContaining(offset).LastOrDefault(static section => section.Length > 0);

		if (fold is null)
			return null;

		string name = document.GetText(document.GetLineByOffset(fold.StartOffset)).Trim();

		return new FindBlock(name.Length > 0 ? name : fold.Title ?? string.Empty, new TextRange(fold.StartOffset, fold.Length));
	}

	/// <summary>
	/// Scrolls until a line can be seen, and unfolds what hides it. The caret and the selection stay where they are.
	/// </summary>
	/// <param name="lineNumber">The number of the line, from 1 on. One that the text does not have becomes the nearest one.</param>
	public void ShowLine(int lineNumber)
	{
		if (Editor.Document is not { } document)
			return;

		var line = document.GetLineByNumber(Math.Clamp(lineNumber, 1, document.LineCount));

		if (Editor.TextArea.TextView.Services.GetService(typeof(FoldingManager)) is FoldingManager folds)
		{
			// The first line of a fold is seen while it is folded.
			foreach (FoldingSection fold in folds.GetFoldingsContaining(line.Offset).Where(fold => fold.IsFolded && fold.StartOffset < line.Offset))
				fold.IsFolded = false;
		}

		// An editor that became visible only now has no size yet.
		UpdateLayout();
		Editor.ScrollToLine(line.LineNumber);
	}

	/// <summary>
	/// Finds the lines that the editor shows now. A line at the edge counts when at least half of it can be seen.
	/// </summary>
	/// <returns>The numbers of the first and the last line, from 1 on, or <see langword="null"/> while the view is not shown.</returns>
	public (int First, int Last)? GetVisibleLines()
	{
		ICSharpCode.AvalonEdit.Rendering.TextView text = Editor.TextArea.TextView;
		double top = text.VerticalOffset + (text.DefaultLineHeight / 2.0);
		double bottom = Math.Max(top, text.VerticalOffset + text.ActualHeight - (text.DefaultLineHeight / 2.0));

		return IsLoaded && text.GetDocumentLineByVisualTop(top) is { } first && text.GetDocumentLineByVisualTop(bottom) is { } last
			? (first.LineNumber, last.LineNumber)
			: null;
	}

	/// <summary>
	/// Removes the view: it leaves the coordinator it was opened in, then removes the controllers, the margins and the document view.
	/// Leaving first means the coordinator never refreshes or acknowledges a view whose controllers are going. Dispose the view
	/// before the feature set of its binding, which owns the providers that the controllers borrow.
	/// </summary>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		DocumentView.DocumentRenamed -= HandleDocumentRenamed;
		Behaviors.ZoomChanged -= HandleZoomChanged;

		LeaveCoordinator();

		_overview.Dispose();
		_adornments.Dispose();

		_session?.Dispose();
		_session = null;

		_navigation?.Dispose();
		_highlighting.SessionChanged -= HandleHighlightingSessionChanged;
		_highlighting.Dispose();
		_changeMarkers.Dispose();
		_bookmarks.Dispose();
		_gutter.Dispose();
		Behaviors.Dispose();
		DocumentView.Dispose();
	}

	private static ScriptSemanticTokenStyleResolver CreateThemedTokenStyles(IScriptLanguage language)
		=> new(language.Id.Value, language.Assets.GrammarScopeName ?? string.Empty, language.SemanticTokenScopes);

	private ScriptLanguageConfigurationResult ReadConfiguration(IScriptLanguage language)
	{
		ScriptLanguageConfigurationResult configuration = ScriptLanguageConfigurationReader.Read(language.Assets, _resources);

		if (configuration.Issue is { } issue)
			_logger.LogWarning("The editor of {Language} uses the default language configuration: {Issue}", language.DisplayName, issue);

		return configuration;
	}

	// The grammar of the language that a fence names: an untagged fence is code of the document (VS Code does the same in a hover), and a tag names the language of the editor
	// or one that the application knows.
	private string? ResolveFenceGrammar(string fence)
		=> fence.Length == 0 || ScriptLanguage.IsNamed(fence) ? ScriptLanguage.Assets.ResolveGrammar(_resources) : _services.ResolveGrammar?.Invoke(fence);

	private void ApplyLanguage(IScriptLanguage language)
	{
		ScriptLanguage = language;
		ScriptLanguageConfigurationResult configuration = ReadConfiguration(language);

		Behaviors.Apply(configuration.Configuration);
		_adornments.ApplyConfiguration(configuration.Configuration, language.HasNestedBrackets);

		// The session is built again by the Attach that calls this, so the new resolver only has to replace the old one.
		ScriptSemanticTokenStyleResolver previousTokenStyles = _themedTokenStyles;

		_themedTokenStyles = CreateThemedTokenStyles(language);
		_themedTokenStyles.Theme = _theme;

		if (ReferenceEquals(_appliedTokenStyles, previousTokenStyles))
			_appliedTokenStyles = _themedTokenStyles;

		_highlighting.SetGrammar(language.Assets.ResolveGrammar(_resources));
	}

	// What the text looks like, apart from the font size (the behaviors own it, because the zoom scales it) and the line numbers.
	private void ApplyAppearance(ScriptEditorSettings settings)
	{
		if (Editor.FontFamily.Source != settings.FontFamily)
			Editor.FontFamily = new FontFamily(settings.FontFamily);

		Editor.WordWrap = settings.WordWrap;
		Editor.Options.HighlightCurrentLine = settings.HighlightCurrentLine;
		Editor.Options.ShowSpaces = settings.ShowVisualSpaces;
		Editor.Options.ShowTabs = settings.ShowVisualTabs;
		Editor.Document.UndoStack.SizeLimit = settings.UndoStackSize;
	}

	// The text editor puts a line number margin that comes on later at the left end, in front of the flags of the bookmarks.
	private void ShowLineNumbers(bool show)
	{
		Editor.ShowLineNumbers = show;

		if (show)
			MoveLineNumbersBehindBookmarks();
	}

	private void ApplyBehaviors(ScriptEditorSettings settings)
	{
		Behaviors.SetBaseFontSize(settings.FontSize);
		Behaviors.IsPasteReindentEnabled = settings.PasteReindent;
		Behaviors.IsWheelZoomEnabled = settings.WheelZoom;
		Behaviors.AutoClosing = new ScriptAutoClosingSwitches(
			settings.AutoCloseParentheses,
			settings.AutoCloseBraces,
			settings.AutoCloseBrackets,
			settings.AutoCloseQuotes);
	}

	// The gutter reads flags, line numbers, change bars, chevrons; a line number margin that is switched on later would sit left of the flags.
	// The margin of the engine can still have its dotted line behind it, or already be the padded one of the gutter without it: only a dotted line that is
	// really there follows the numbers, and the gutter reshapes the list once the move is done.
	private void MoveLineNumbersBehindBookmarks()
	{
		var margins = Editor.TextArea.LeftMargins;

		if (margins.OfType<LineNumberMargin>().FirstOrDefault() is not { } numbers)
			return;

		int index = margins.IndexOf(numbers);
		int bookmarks = margins.IndexOf(_bookmarks.Margin);

		if (bookmarks < 0 || index > bookmarks)
			return;

		var separator = index + 1 < margins.Count && DottedLineMargin.IsDottedLineMargin(margins[index + 1]) ? margins[index + 1] : null;

		if (separator is not null)
			margins.RemoveAt(index + 1);

		margins.RemoveAt(index);

		int at = margins.IndexOf(_bookmarks.Margin) + 1;

		margins.Insert(at, numbers);

		if (separator is not null)
			margins.Insert(at + 1, separator);
	}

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

		// The new coloring added its transformer to the text view, which would run after the brackets.
		_adornments.MoveBracketsToEnd();
	}

	// The document view raises this inside the acknowledgment of a rename, when it has the new URI. The controllers carry one URI for
	// their whole life, so they are built again for the new one with the providers of the same binding; a rename to another
	// language is the studio's Attach on top of this.
	private void HandleDocumentRenamed(object? sender, EventArgs e)
	{
		if (_isDisposed || _features is not { } features || DocumentView.DocumentUri is not { } renamed)
			return;

		if (DocumentUri is { } current && _services.IdentityPolicy.Comparer.Equals(current, renamed))
			return;

		Attach(renamed, features);
	}

	private void LeaveCoordinator()
	{
		if (_coordinator is not { } coordinator)
			return;

		_coordinator = null;

		coordinator.DetachView(DocumentView);
	}

	private void HandleHighlightingSessionChanged(object? sender, EventArgs e)
	{
		_overview.FollowColors(_highlighting.Session);

		// The session adds its own colorizer to the text view, which would run after the brackets.
		_adornments.MoveBracketsToEnd();
	}

	private void HandleZoomChanged(object? sender, EventArgs e)
		=> ZoomChanged?.Invoke(this, EventArgs.Empty);

	private void HandleColorActivated(object? sender, DocumentColor color)
		=> ColorActivated?.Invoke(this, color);
}
