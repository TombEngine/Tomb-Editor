using ICSharpCode.AvalonEdit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Languages;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using Nickelony.CodeKit.LanguageFeatures.DocumentColors;
using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.LanguageFeatures.Formatting;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Rename;
using Nickelony.CodeKit.LanguageFeatures.Wpf.SemanticTokens;
using Nickelony.CodeKit.Markdown;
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

	private ScriptEditorSession? _session;
	private ScriptEditorSettings _settings;
	private ISemanticTokenStyleResolver? _semanticTokenStyles;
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

		_services = services ?? new ScriptEditorServices();
		_settings = settings ?? ScriptEditorSettings.Default;
		_presentation = new ScriptEditorPresentation(_services.Labels);
		_logger = _services.Logger ?? NullLogger.Instance;

		Editor = new TextEditor();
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
			IsPasteReindentEnabled = _settings.PasteReindent
		};

		// The margins belong to the editor for its whole life, so the folding margin that a session installs lands after them.
		_bookmarks = new BookmarkFeature(Editor, DocumentView, _services.BookmarkStore, _services.ConfirmAsync, _services.Labels.ClearBookmarksPrompt, _logger);
		_changeMarkers = new ChangeMarkerFeature(Editor, DocumentView);

		Grid layout = new();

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
	/// Gets or sets the resolver that maps a semantic token type to a style, which the theme provides. Without it the semantic
	/// tokens of the language are not painted; setting it builds the coloring again.
	/// </summary>
	public ISemanticTokenStyleResolver? SemanticTokenStyles
	{
		get => _semanticTokenStyles;
		set
		{
			_semanticTokenStyles = value;
			_session?.SetSemanticTokenStyles(value);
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

	internal ScriptEditorSession? Session => _session;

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
			_semanticTokenStyles);

		if (_session.Colors is { } colors)
			colors.ColorActivated += HandleColorActivated;

		_bookmarks.Bind(documentUri);
	}

	/// <summary>
	/// Applies the settings that switch features on and off; a feature that is off asks its provider nothing.
	/// </summary>
	/// <param name="settings">The new settings.</param>
	public void ApplySettings(ScriptEditorSettings settings)
	{
		_settings = settings;
		Behaviors.IsPasteReindentEnabled = settings.PasteReindent;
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
	}

	private void HandleColorActivated(object? sender, DocumentColor color)
		=> ColorActivated?.Invoke(this, color);
}
