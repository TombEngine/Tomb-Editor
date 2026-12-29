using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Documents.Views.Editing;
using Nickelony.CodeKit.Documents.Views.History;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.FindReplace;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Hover;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.EditorGroups;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TextFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Features.Explorer;
using TombIDE.ScriptingStudio.Features.ScriptCatalog;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Localization;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The documents of one opened project: the document store, the coordinator that keeps the editors in step with it, the editor layout
/// (groups and tabs) and the closer, plus the editor view of each tab.
/// </summary>
/// <remarks>
/// <para>
/// The documents slice. Besides the store and the tabs it owns the one <see cref="DocumentHistoryTracker"/> (an
/// <see cref="EditorUndoRecorder"/> mirrors the undo stack of every editor into it) and the one <see cref="WorkspaceEditApplier"/> (an edit over
/// open and closed files is one undo step). Drafts, autosave, reload and the encodings join the session in their own files and services. Every
/// call is awaited; nothing blocks the UI thread. A tab carries its <see cref="ScriptEditorView"/> as its <see cref="EditorTab.Tag"/>, and the
/// view is disposed when the layout reports the tab closed.
/// </para>
/// <para>
/// The session belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed partial class DocumentSession : IAsyncDisposable
{
	private static readonly TimeSpan s_publishDelay = TimeSpan.FromMilliseconds(300);

	private readonly ScriptWorkspace _workspace;
	private readonly LanguageBindingRegistry _languages;
	private readonly StudioEditorRegistry _editors;
	private readonly ScriptEditorServices _services;
	private readonly EditorThemeService _theme;
	private readonly EditorSettingsService _editorSettings;
	private readonly ControlStrings _controlStrings;
	private readonly ILogger _logger;
	private readonly DocumentViewCoordinator _coordinator;
	private readonly DocumentOpenOptions _openOptions;
	private readonly DocumentPrompts _prompts;
	private readonly NewFileFormatPolicy _formats;
	private readonly WorkspaceEditApplier _applier;
	private readonly Dictionary<ScriptEditorView, EditorUndoRecorder> _recorders = [];
	private readonly Dictionary<ScriptEditorView, ActiveBinding?> _viewBindings = [];
	private readonly SemaphoreSlim _openGate = new(1, 1);
	private readonly SemaphoreSlim _renameGate = new(1, 1);
	private readonly IBookmarkStore _bookmarks;
	private readonly IUiDispatcher _dispatcher;
	private readonly List<Func<string, bool>> _readOnlyPolicies = [];
	private readonly HashSet<DocumentTextViewBase> _conflictQuestions = [];

	private int _viewCount;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="DocumentSession"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project, which locates the resources of the editors.</param>
	/// <param name="languages">The language bindings of the project: which language and which features a file opens with.</param>
	/// <param name="editors">The custom editors of the language modules.</param>
	/// <param name="access">What the language features read of the documents; this session attaches itself to it.</param>
	/// <param name="identityPolicy">The identity policy that the store, the layout, the history and the editors compare documents with.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="history">The navigation history of the workbench, which the editors feed.</param>
	/// <param name="closeConfirmation">Asks what becomes of the unsaved text of a tab that closes.</param>
	/// <param name="prompts">The other questions of the documents (an edit that wants confirmation, the editor commands).</param>
	/// <param name="formats">Picks the format of a file that does not exist yet.</param>
	/// <param name="fileSystem">Reads and writes the files of the documents.</param>
	/// <param name="recycleBin">Takes the files and folders that are deleted.</param>
	/// <param name="bookmarks">Keeps the bookmarks of every file of the project.</param>
	/// <param name="theme">The color theme of the editors.</param>
	/// <param name="controlStrings">Fills the texts of the library controls (the find bar).</param>
	/// <param name="logger">The logger.</param>
	public DocumentSession(
		ScriptWorkspace workspace,
		LanguageBindingRegistry languages,
		StudioEditorRegistry editors,
		DocumentAccess access,
		DocumentIdentityPolicy identityPolicy,
		IUiDispatcher dispatcher,
		NavigationHistory history,
		DocumentCloseConfirmation closeConfirmation,
		DocumentPrompts prompts,
		NewFileFormatPolicy formats,
		IDocumentFileSystem fileSystem,
		IRecycleBin recycleBin,
		IBookmarkStore bookmarks,
		EditorThemeService theme,
		EditorSettingsService editorSettings,
		ControlStrings controlStrings,
		ILogger<DocumentSession> logger)
	{
		_workspace = workspace;
		_bookmarks = bookmarks;
		_dispatcher = dispatcher;
		_languages = languages;
		_editors = editors;
		_prompts = prompts;
		_formats = formats;
		_theme = theme;
		_editorSettings = editorSettings;
		_controlStrings = controlStrings;
		_logger = logger;

		// The code pages of the Windows-1252 text files need the provider, which the runtime never registers on its own.
		DocumentFormats.RegisterCodePages();

		IdentityPolicy = identityPolicy;

		// Strict UTF-8 first, then Windows-1252; each file keeps the format it was detected in (encoding, byte-order mark, line terminators) when it
		// is saved. The format of a new file depends on the language of the path (OpenOptionsFor). The selector is part of the options that every part of the
		// session opens with (the tabs, the applier, the draft restorer, the history), and the document runs it again when it reloads or adopts the disk text.
		_openOptions = new DocumentOpenOptions
		{
			NoBomEncodings = DocumentFormats.Candidates,
			NewFileFormat = DocumentFormats.NewText,
			SelectNoBomEncodings = SelectNoBomEncodings
		};

		// A delete goes to the recycle bin, as in WinForms: the user can bring the file back.
		Store = new DocumentStore(new RecycleBinDocumentFileSystem(fileSystem, recycleBin), new DocumentStoreOptions { IdentityPolicy = IdentityPolicy });
		_coordinator = new DocumentViewCoordinator(Store, dispatcher);

		// One history for the project: the recorders of the editors mirror their undo stacks into it, and an edit over several files is one group.
		Undo = new DocumentHistoryTracker(_coordinator, reportFault: exception => logger.LogWarning(exception, "A fault of the undo history was contained."), openOptions: _openOptions);

		// An edit that names a missing file is an issue (a save never brings a file into existence). The documents no tab shows are written to their
		// files by the apply (the silent actions of the shell have no editor to keep them in); a document a tab shows stays unsaved, because
		// the user who sees it decides.
		_applier = new WorkspaceEditApplier(
			_coordinator,
			new WorkspaceEditApplierOptions
			{
				OpenOptions = _openOptions with { CreateIfMissing = false },
				SaveUnattachedDocuments = true,
				ConfirmAnnotatedEditAsync = prompts.ConfirmAnnotatedEditAsync,
				Histories = Undo
			});

		Layout = new EditorLayout(IdentityPolicy);
		Closer = new EditorTabCloser(Layout, IsModified, (tab, cancellationToken) => closeConfirmation.ConfirmAsync(this, tab, cancellationToken), dispatcher);
		History = history;

		// The callbacks reach the navigation service through Navigation, which the service sets when it is created: the service opens documents
		// through this session, so it cannot be a constructor argument of it.
		_services = new ScriptEditorServices
		{
			IdentityPolicy = IdentityPolicy,
			NavigationHistory = history,
			BookmarkStore = bookmarks,
			ApplyEditAsync = async edit => (await ApplyEditAsync(edit).ConfigureAwait(true)).Succeeded,
			ConfirmAsync = prompts.ConfirmAsync,
			Labels = prompts.CreateEditorLabels(),
			NavigateToLocationAsync = NavigateToLocationAsync,
			OpenLinkAsync = (target, cancellationToken) => Navigation?.OpenLinkAsync(target, cancellationToken) ?? Task.FromResult(false),
			GetCompletionImage = static item => StudioIcons.Get(SymbolIcons.For(item.Kind)),
			BreadcrumbIconFor = static symbol => StudioIcons.Get(SymbolIcons.For(symbol.Kind)),
			BreadcrumbFileIconFor = static documentUri => new FileIconImage { FilePath = documentUri.LocalPath },
			CreateHoverLink = (documentUri, information) => HoverLinkFactory?.Invoke(documentUri, information),
			OpenHoverLinkAsync = (link, cancellationToken) => HoverLinkOpener?.Invoke(link, cancellationToken) ?? Task.FromResult(false),
			GetHoverActionShortcut = action => HoverActionShortcut?.Invoke(action),
			FindReferencesAtAsync = (documentUri, offset, cancellationToken) => FindReferencesAtHandler?.Invoke(documentUri, offset, cancellationToken) ?? Task.CompletedTask,
			ResolveGrammar = ResolveFenceGrammar,
			Logger = logger
		};

		Layout.TabClosed += HandleTabClosed;
		Layout.Changed += HandleLayoutChanged;

		// A rename or a save as gives a document another file: its tabs and its places in the history follow it, whoever asked for it.
		_coordinator.AttachedDocumentChanged += HandleAttachedDocumentChanged;
		_theme.Changed += HandleThemeChanged;
		_editorSettings.Changed += HandleEditorSettingsChanged;

		// The language features read the open buffers and the text of the project files through the session.
		access.Attach(this);
	}

	/// <summary>
	/// Occurs when the tab that is shown changed, or its view did.
	/// </summary>
	public event EventHandler? ActiveViewChanged;

	/// <summary>
	/// Occurs when a document was written to its file: by the user, by the autosaver or by an automation.
	/// </summary>
	public event EventHandler<DocumentSavedEventArgs>? Saved;

	/// <summary>
	/// Occurs when the user saves a document, before the text of its editors is published and written, so a pass over the text (the trim of trailing whitespace, the final
	/// newline) is part of the same save. An autosave and an automation do not raise it: they never change the text of the user.
	/// </summary>
	public event EventHandler<DocumentSavingEventArgs>? Saving;

	/// <summary>
	/// Occurs after an editor view was created and bound to its document and language features, so a language module can add what only its files have
	/// (a margin, a renderer).
	/// </summary>
	public event EventHandler<DocumentViewEventArgs>? ViewOpened;

	/// <summary>
	/// Occurs before an editor view is disposed, so what a module added to it can be taken away.
	/// </summary>
	public event EventHandler<DocumentViewEventArgs>? ViewClosing;

	/// <summary>
	/// Occurs when the unsaved text of a document was dropped on purpose (the user answered "don't save", or reverted): a draft of that text must not come back.
	/// </summary>
	public event EventHandler<DocumentDroppedEventArgs>? TextDropped;

	/// <summary>
	/// Gets or sets what answers the jumps that leave a document (definition in another file, document link); set by the navigation service.
	/// </summary>
	public IEditorNavigationHandler? Navigation { get; set; }

	/// <summary>
	/// Gets or sets what adds a link to the hover card of a symbol (the Script Catalog offers "Open in Script Catalog"); the editors ask it each time a hover shows.
	/// </summary>
	public Func<DocumentUri, HoverInformation, ScriptHoverLink?>? HoverLinkFactory { get; set; }

	/// <summary>
	/// Gets or sets what opens a link that <see cref="HoverLinkFactory"/> made. A definition that names such a link instead of a file (the Script Catalog entry of
	/// a command) is opened the same way.
	/// </summary>
	public Func<Uri, CancellationToken, Task<bool>>? HoverLinkOpener { get; set; }

	/// <summary>
	/// Gets or sets what gives the keys of the command that a link of the hover card stands for (the text of the shortcut, such as <c>F12</c>), or <see langword="null"/> for none; the editors
	/// ask it each time a hover shows.
	/// </summary>
	public Func<ScriptHoverAction, string?>? HoverActionShortcut { get; set; }

	/// <summary>
	/// Gets or sets what lists the references to the item at an offset of a document, for the link of the hover card that finds them; set by the references slice.
	/// </summary>
	public Func<DocumentUri, int, CancellationToken, Task>? FindReferencesAtHandler { get; set; }

	/// <summary>
	/// Gets or sets what a slice adds to the features of a language before an editor takes them (the Script Catalog answers the definition of an item that the
	/// language only describes); the editors that are open keep the features they have until they are attached again.
	/// </summary>
	public Func<ActiveBinding, LanguageFeatures, LanguageFeatures>? FeaturesDecorator { get; set; }

	// The features of the binding with what the slices add, or none for a file that no binding owns.
	private LanguageFeatures FeaturesOf(ActiveBinding? binding)
	{
		if (binding is null)
			return LanguageFeatures.None;

		LanguageFeatures features = binding.GetFeatures().Features;

		return FeaturesDecorator?.Invoke(binding, features) ?? features;
	}

	// A location that names the link of the Script Catalog is opened by the link opener; every other location, whatever its scheme, is a place in a file.
	internal Task<bool> NavigateToLocationAsync(DefinitionLocation location, CancellationToken cancellationToken)
	{
		if (HoverLinkOpener is { } opener && location.DocumentUri is { LocalPath: null } target && Uri.TryCreate(target.ToString(), UriKind.Absolute, out Uri? link)
			&& string.Equals(link.Scheme, ReferenceDescriptionService.LinkScheme, StringComparison.OrdinalIgnoreCase))
			return opener(link, cancellationToken);

		return Navigation?.NavigateToLocationAsync(location, cancellationToken) ?? Task.FromResult(false);
	}

	/// <summary>
	/// Finds the binding that owns a file.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The binding, or <see langword="null"/> when no binding owns the file.</returns>
	public ActiveBinding? BindingOfPath(string path)
		=> _languages.FindBinding(path);

	/// <summary>
	/// Gets or sets what picks the group a file opens in when the caller names none; set by the reference group service.
	/// </summary>
	public IEditorGroupPolicy? GroupPolicy { get; set; }

	/// <summary>
	/// Gets the identity policy that every part of the session compares documents with.
	/// </summary>
	public DocumentIdentityPolicy IdentityPolicy { get; }

	/// <summary>
	/// Gets the options that every document of the session is opened with: the encodings to try for a file with no byte-order mark, and the format of a new file.
	/// </summary>
	public DocumentOpenOptions OpenOptions => _openOptions;

	/// <summary>
	/// Gets the options a file is opened with: <see cref="OpenOptions"/>, and the format a new file at this path gets (Windows-1252 for IrisScript and
	/// GameFlow files, UTF-8 for the rest; a file that exists keeps its detected format).
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The options.</returns>
	public DocumentOpenOptions OpenOptionsFor(string path)
		=> _openOptions with { NewFileFormat = _formats.For(path) };

	// A script file of the game that holds nothing but ASCII is Windows-1252: the first accented letter the user types must be saved
	// as the game reads it, and strict UTF-8 first would have taken the file for UTF-8 and saved that letter as two bytes. Everything else (a file with a
	// byte-order mark never gets here, a file with other bytes, a Lua file) keeps the default detection.
	private IReadOnlyList<TextEncoding>? SelectNoBomEncodings(DocumentEncodingContext context)
		=> context.DocumentUri.LocalPath is { } path && _formats.IsGameScript(path) && Ascii.IsValid(context.Bytes.Span) ? [TextEncoding.Windows1252] : null;

	/// <summary>
	/// Gets the document store.
	/// </summary>
	public DocumentStore Store { get; }

	/// <summary>
	/// Gets the coordinator of the store and the editor views.
	/// </summary>
	public IDocumentViewCoordinator Coordinator => _coordinator;

	/// <summary>
	/// Gets the layout of the editor groups and tabs.
	/// </summary>
	public EditorLayout Layout { get; }

	/// <summary>
	/// Gets the closer, which applies the close rules and asks about unsaved text.
	/// </summary>
	public EditorTabCloser Closer { get; }

	/// <summary>
	/// Gets the navigation history that the editors report to.
	/// </summary>
	public NavigationHistory History { get; }

	/// <summary>
	/// Gets the undo histories of the documents, one for each document that an editor shows.
	/// </summary>
	public DocumentHistoryTracker Undo { get; }

	/// <summary>
	/// Gets the view of the tab that is shown in the active group, or <see langword="null"/> when no tab is open.
	/// </summary>
	public ScriptEditorView? ActiveView => GetView(Layout.ActiveTab);

	/// <summary>
	/// Gets the editor of the active tab, whatever its kind, or <see langword="null"/> when no tab is shown.
	/// </summary>
	internal IStudioEditor? ActiveEditor => EditorOf(Layout.ActiveTab);

	/// <summary>
	/// Gets the views of every open tab, in layout order.
	/// </summary>
	public IReadOnlyList<ScriptEditorView> Views => [.. Layout.Groups.SelectMany(static group => group.Tabs).Select(GetView).OfType<ScriptEditorView>()];

	/// <summary>
	/// Gets the view of a tab.
	/// </summary>
	/// <param name="tab">The tab, or <see langword="null"/>.</param>
	/// <returns>The view, or <see langword="null"/> when the tab is <see langword="null"/> or has none.</returns>
	public static ScriptEditorView? GetView(EditorTab? tab)
		=> (tab?.Tag as IStudioEditor)?.TextView;

	/// <summary>
	/// Gets the editor of a tab, whatever its kind.
	/// </summary>
	/// <param name="tab">The tab, or <see langword="null"/>.</param>
	/// <returns>The editor, or <see langword="null"/> when the tab is <see langword="null"/> or shows a reference.</returns>
	public static IStudioEditor? EditorOf(EditorTab? tab)
		=> tab?.Tag as IStudioEditor;

	/// <summary>
	/// Gets the language binding that serves the file of a view.
	/// </summary>
	/// <param name="view">The editor view.</param>
	/// <returns>The binding, or <see langword="null"/> for a plain-text file or a view this session did not create.</returns>
	public ActiveBinding? BindingOf(ScriptEditorView view)
		=> _viewBindings.GetValueOrDefault(view);

	/// <summary>
	/// Gets the text a tab shows in its header.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The file name, or the title of a reference.</returns>
	public static string GetTitle(EditorTab tab)
		=> tab.Tag is ReferenceTabContent reference ? reference.Title : tab.DocumentUri.LocalPath is { } path ? Path.GetFileName(path) : tab.DocumentUri.ToString();

	/// <summary>
	/// Gets what the tooltip of a tab shows: the path of the file relative to the script folder, which tells two files of the same name apart, or the full path of a
	/// file outside the script folder.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The path, or <see langword="null"/> for a tab that shows no file.</returns>
	public string? GetTabToolTip(EditorTab tab)
	{
		if (tab.Tag is ReferenceTabContent || tab.DocumentUri.LocalPath is not { } path)
			return null;

		string relative = Path.GetRelativePath(_workspace.ScriptFolder, path);

		return relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative;
	}

	/// <summary>
	/// Gets the text the header of a tab shows: the file name, and for a designer the suffix of its editor, so the code tab and the designer tab of one file read differently.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The title with its suffix.</returns>
	public static string GetTabTitle(EditorTab tab)
		=> EditorOf(tab)?.TabSuffix is { Length: > 0 } suffix ? $"{GetTitle(tab)} {suffix}" : GetTitle(tab);

	/// <summary>
	/// Gets the icon of a tab: the icon of the Explorer for the file, none for a reference.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The image, or <see langword="null"/> for a reference.</returns>
	public static ImageSource? GetIcon(EditorTab tab)
		=> tab.Tag is ReferenceTabContent ? null : ExplorerIcons.GetFileIcon(tab.DocumentUri.LocalPath ?? tab.DocumentUri.ToString());

	/// <summary>
	/// Gets the element a tab shows.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The editor view of the tab, or the description view of a reference.</returns>
	public static UIElement GetContent(EditorTab tab)
		=> tab.Tag is ReferenceTabContent reference ? reference.View : EditorOf(tab)?.Element ?? throw new InvalidOperationException("The tab has no editor.");

	/// <summary>
	/// Tells whether a document has unsaved text, in the store or in an editor that did not publish it yet.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns><see langword="true"/> when the document has unsaved text.</returns>
	public bool IsModified(DocumentUri documentUri)
		=> _coordinator.IsDocumentDirty(documentUri) || HoldsOpenInput(documentUri);

	/// <summary>
	/// Determines whether a document, and every editor of it, has one of some texts, so that nothing else is typed in it.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="texts">The texts.</param>
	/// <returns><see langword="true"/> when there is no other text; <see langword="false"/> also for a document with an editor that shows no text.</returns>
	public bool HasOnlyText(DocumentUri documentUri, params string[] texts)
		=> !HoldsOpenInput(documentUri)
			&& Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot)
			&& texts.Contains(snapshot.Content, StringComparer.Ordinal)
			&& Layout.FindTabs(documentUri).All(tab => GetView(tab) is { } view && texts.Contains(view.Editor.Text, StringComparer.Ordinal));

	/// <summary>
	/// Hands over what every editor of a document holds: the text of every view goes to the store, so the store has the text that the user typed. This one flush is the way to the text of a
	/// document (the readers that must not change what the user sees go through it; a cell of a designer that is still being edited is only looked at, see <see cref="IStudioEditor.HasPendingEdits"/>),
	/// and a test scans the sources for a flush that does not go through it.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the hand-over.</param>
	/// <returns>What the hand-over did; the snapshot is <see langword="null"/> when an editor could not hand its text over.</returns>
	public Task<DocumentViewCoordinatorPublicationResult> PublishPendingEditsAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
		=> _coordinator.PublishPendingEditsAsync(documentUri, cancellationToken);

	/// <summary>
	/// Hands over the text of every open document, with the text of the cells that are being edited put into the document first (the drafts are written from the store, and a cell that the user
	/// has not left would be missing from them). The cells are not changed.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the hand-over.</param>
	/// <returns>A task that completes when every document handed over.</returns>
	public async Task PublishAllPendingEditsAsync(CancellationToken cancellationToken = default)
	{
		foreach (DocumentUri documentUri in Layout.Groups.SelectMany(static group => group.Tabs).Where(static tab => tab.Tag is IStudioEditor).Select(static tab => tab.DocumentUri).Distinct(IdentityPolicy.Comparer).ToList())
		{
			foreach (EditorTab tab in Layout.FindTabs(documentUri))
				EditorOf(tab)?.PushInput();

			_ = await PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);
		}
	}

	// A box that is open in an editor of the document holds text that the document does not have yet (an open box with the text of its row holds none).
	private bool HoldsOpenInput(DocumentUri documentUri)
		=> Layout.FindTabs(documentUri).Any(static tab => EditorOf(tab) is { HasPendingEdits: true });

	// A save that the user started writes the text of the cells that are being edited: each is committed and left, as Enter does. Only the editors of this document are touched.
	private void CommitInput(DocumentUri documentUri)
	{
		foreach (EditorTab tab in Layout.FindTabs(documentUri))
			EditorOf(tab)?.CommitInput();
	}

	/// <summary>
	/// Drops what the editors of a document hold in a box that is open (a cell that is being edited): "Don't save" must stick, so nothing later (a stop step, a draft) can write it.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	public void CancelInput(DocumentUri documentUri)
	{
		foreach (EditorTab tab in Layout.FindTabs(documentUri))
			EditorOf(tab)?.CancelInput();
	}

	/// <summary>
	/// Opens a file in a tab, or shows the tab that has it.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="group">The group that gets the tab, or <see langword="null"/> for the active group.</param>
	/// <param name="activate">Whether the tab becomes the active one.</param>
	/// <param name="preview">Whether the tab is a preview tab that the next preview replaces.</param>
	/// <param name="editorId">The id of the editor kind to open the file with (the "Open With" choice, or a restored tab), or <see langword="null"/> for the default of the file: a custom editor of its language, else the text editor.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns>The tab, or <see langword="null"/> when the file could not be opened (the reason is logged).</returns>
	public async Task<EditorTab?> OpenAsync(
		string path,
		EditorGroup? group = null,
		bool activate = true,
		bool preview = false,
		string? editorId = null,
		CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		// A file of the script folder is known by one spelling, the one of the workspace, whoever opens it (the Open dialog, a drag from Explorer, a location of a language server, an agent),
		// so the tab that one of them made is the tab that the others find. A file elsewhere keeps the spelling of the user.
		path = InWorkspaceSpelling(Path.GetFullPath(path));

		var documentUri = DocumentUri.FromLocalPath(path);

		// A file never opens in the reference group: with no group named, it goes to the code group.
		group ??= GroupPolicy?.CodeGroup;

		// Two opens of one file never race: the second finds the tab the first made.
		await _openGate.WaitAsync(cancellationToken).ConfigureAwait(true);

		// The group that a new editor of the file opens beside, when the group of the file shows it with another editor already.
		EditorGroup? beside = null;

		try
		{
			EditorTab? existing = Layout.FindTab(documentUri, group);

			// An editor of another kind than the one asked for (the text editor beside the string table of the same file): it is found where it is open already,
			// or opens in a group of its own beside the tab that shows the file, because a group shows a file once.
			if (existing is not null && editorId is not null && EditorOf(existing)?.EditorId != editorId)
			{
				EditorTab? sameKind = Layout.FindTabs(documentUri).FirstOrDefault(tab => EditorOf(tab)?.EditorId == editorId);

				if (sameKind is not null)
				{
					if (activate)
						Layout.Activate(sameKind);

					return sameKind;
				}

				beside = existing.Group;
				existing = null;
			}

			if (existing is not null)
			{
				if (!preview)
					Layout.KeepOpen(existing);

				if (activate)
					Layout.Activate(existing);

				return existing;
			}

			DocumentViewCoordinatorOpenResult opened = await _coordinator.OpenAsync(documentUri.LocalPath ?? path, OpenOptionsFor(documentUri.LocalPath ?? path), cancellationToken).ConfigureAwait(true);

			if (opened.Snapshot is not { } snapshot)
			{
				_logger.LogWarning("The file {Path} could not be opened: {Outcome}.", path, opened.Outcome);

				return null;
			}

			// The first binding of the profile that owns the file gives the language and its features; a file no active binding owns is plain text.
			ActiveBinding? binding = _languages.FindBinding(snapshot.DocumentUri.LocalPath ?? path);

			// A custom editor: the one that was asked for (Open With, a restored tab), else the default of the file. One that cannot show the file leaves it to the text editor.
			string fileName = Path.GetFileName(path);
			IStudioEditorFactory? factory = editorId is null ? _editors.FindDefault(binding, fileName, snapshot.Text) : _editors.Find(editorId);

			if (factory is not null && await factory.CreateAsync(new EditorCreationContext(this, snapshot, binding), cancellationToken).ConfigureAwait(true) is { } custom)
				return Place(snapshot.DocumentUri, custom);

			IScriptLanguage language = binding?.Language ?? PlainTextLanguage.Instance;
			LanguageFeatures features = FeaturesOf(binding);

			var view = new ScriptEditorView(
				$"view-{++_viewCount}",
				language,
				_workspace.Resources,
				_services,
				_editorSettings.Current,
				publishDelay: s_publishDelay);

			_theme.Apply(view);

			// The find bar speaks the language of the studio, and the key bindings of the catalog (Ctrl+F, Ctrl+H, F3, Shift+F3) route to it: the user can rebind them.
			view.FindBar.Labels = _controlStrings.Fill(FindBarLabels.Default);
			view.FindBar.HandleEditorKeys = false;

			// The key bindings of the editor tier apply while this view (the find bar included) has the keyboard focus.
			TombLib.Workbench.Wpf.Input.EditorKeyScope.SetIsEditor(view, true);

			DocumentViewCoordinatorOpenResult bound = await view.OpenAsync(_coordinator, snapshot.DocumentUri, features, cancellationToken).ConfigureAwait(true);

			if (bound.Outcome is not (DocumentViewCoordinatorOpenOutcome.Opened or DocumentViewCoordinatorOpenOutcome.AlreadyOpen))
			{
				view.Dispose();
				_logger.LogWarning("The editor of {Path} could not be bound to its document: {Outcome}.", path, bound.Outcome);

				return null;
			}

			// The editor records its undo stack into the history of the document; it is disposed with the view.
			_recorders[view] = new EditorUndoRecorder(view.DocumentView, Undo);
			_viewBindings[view] = binding;

			// Typing that overlaps a change of another writer is held back by the view until the user says which text wins.
			view.DocumentView.ConflictChanged += HandleViewConflictChanged;

			ViewOpened?.Invoke(this, new DocumentViewEventArgs(view, binding));

			return Place(snapshot.DocumentUri, CreateTextEditor(view));
		}
		finally
		{
			_ = _openGate.Release();
		}

		EditorTab Place(DocumentUri uri, IStudioEditor editor)
			=> beside is null
				? Layout.Open(uri, tag: editor, group: group, activate: activate, isPreview: preview)
				: Layout.OpenBeside(uri, beside, EditorSplitDirection.Right, tag: editor, activate: activate, isPreview: preview);
	}

	/// <summary>
	/// Gives the views that show a file of a binding the feature set that the binding has now, after the binding recreated it (the restart of its server).
	/// </summary>
	/// <param name="binding">The binding.</param>
	public void RebindViews(ActiveBinding binding)
	{
		foreach (ScriptEditorView view in Views)
		{
			if (_viewBindings.TryGetValue(view, out ActiveBinding? current) && ReferenceEquals(current, binding) && view.DocumentUri is { } documentUri)
				view.Attach(documentUri, FeaturesOf(binding), binding.Language);
		}
	}

	/// <summary>
	/// Gives the spelling that the session knows a path by: the one of the workspace for a file below the script folder, and the path as it is for any other.
	/// </summary>
	/// <param name="path">The path, which need not exist.</param>
	/// <returns>The path to key a tab by.</returns>
	public string InWorkspaceSpelling(string path)
		=> ScriptFolderPaths.InWorkspaceSpelling(_workspace.ScriptFolder, path);

	/// <summary>
	/// Renames the file of a document; the tabs, the editors and the navigation history follow it.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="destinationPath">The new full path.</param>
	/// <param name="cancellationToken">A token that cancels the rename.</param>
	/// <returns><see langword="true"/> when the file was renamed.</returns>
	public Task<bool> RenameAsync(DocumentUri documentUri, string destinationPath, CancellationToken cancellationToken = default)
		=> UnderRenameGateAsync(() => RenameCoreAsync(documentUri, destinationPath, cancellationToken), cancellationToken);

	private async Task<bool> RenameCoreAsync(DocumentUri documentUri, string destinationPath, CancellationToken cancellationToken)
	{
		if (!Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
			return false;

		// The tab follows the file to the spelling of the workspace, so the next open of the file by either spelling finds it.
		destinationPath = InWorkspaceSpelling(destinationPath);

		var renamed = await _coordinator
			.RenameAsync(new DocumentRenameRequest(snapshot.Identity, snapshot.OnDiskStamp, destinationPath), cancellationToken)
			.ConfigureAwait(true);

		if (renamed.StoreResult.Outcome != DocumentRenameOutcome.Renamed)
			return false;

		// The places of the history name the document by its URI, so they follow the file.
		History.HandleDocumentRenamed(documentUri, DocumentUri.FromLocalPath(Path.GetFullPath(destinationPath)));

		return true;
	}

	/// <summary>
	/// Drops a document from the store with its unsaved text, so the next open reads the file again.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the close.</param>
	/// <returns>A task whose result is <see langword="false"/> when a file operation of the store held the document for every try, so it stays tracked; <see langword="true"/> otherwise.</returns>
	public async Task<bool> CloseAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
	{
		// A file operation can hold the document at that moment (the reload that the watcher starts for a file that was just written), and the store then keeps it tracked: the close is
		// asked again for a moment, and a document that stays held is logged and reported to the caller, not forgotten.
		RetryResult result = await StoreRetries.RunAsync(
			static () => true,
			async token =>
			{
				if (!Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
					return RetryAnswer.Done;

				DocumentViewCoordinatorDocumentResult<DocumentCloseResult> closed = await _coordinator.CloseAsync(new DocumentCloseRequest(snapshot.Identity), token).ConfigureAwait(true);

				return closed.StoreResult?.Outcome == DocumentCloseOutcome.OperationInProgress ? RetryAnswer.Busy : RetryAnswer.Done;
			},
			Task.Delay,
			cancellationToken).ConfigureAwait(true);

		if (result != RetryResult.GaveUp)
			return true;

		_logger.LogWarning("The document {Document} is still held by a file operation after {Count} tries, so it stays tracked.", documentUri, StoreRetries.MaxAttempts);

		return false;
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		Layout.TabClosed -= HandleTabClosed;
		Layout.Changed -= HandleLayoutChanged;
		_coordinator.AttachedDocumentChanged -= HandleAttachedDocumentChanged;
		_theme.Changed -= HandleThemeChanged;
		_editorSettings.Changed -= HandleEditorSettingsChanged;

		// The recorders and the views leave the coordinator first, then the store stops, so no refresh reaches a view that is gone.
		foreach (EditorTab tab in Layout.Groups.SelectMany(static group => group.Tabs).ToList())
			DisposeEditor(EditorOf(tab));

		Closer.Dispose();
		Undo.Dispose();

		await _coordinator.DisposeAsync().ConfigureAwait(true);
		_openGate.Dispose();
		_renameGate.Dispose();
	}

	// The grammar of the language that the fenced code of a popup names (lua), among the languages of the workspace, so the code is colored as the editor of that language colors it.
	internal string? ResolveFenceGrammar(string name)
		=> _languages.Bindings.Select(static binding => binding.Language).FirstOrDefault(language => language.IsNamed(name))?.Assets.ResolveGrammar(_workspace.Resources);

	private void HandleTabClosed(object? sender, TabClosedEventArgs e)
	{
		// The text of a cell that the user was typing goes into the document before its designer closes, when another tab of the document stays (the last tab was asked about, and the
		// answer decided).
		if (!e.IsLastTabOfDocument)
			EditorOf(e.Tab)?.PushInput();

		DisposeEditor(EditorOf(e.Tab));

		// A document that closes with unsaved text was dropped by the user (the close question came first), so its text goes and the next open
		// reads the file again.
		if (e.IsLastTabOfDocument && Store.TryGetSnapshot(e.Tab.DocumentUri, out DocumentSnapshot? snapshot) && snapshot.IsDirty)
			_ = CloseDroppedAsync(e.Tab.DocumentUri);
	}

	// A text editor goes through the recorder and the view; any other editor disposes itself.
	private void DisposeEditor(IStudioEditor? editor)
	{
		if (editor?.TextView is { } view)
			DisposeView(view);
		else
			editor?.Dispose();
	}

	// The recorder goes before the view: it reads the editor and the document view.
	private void DisposeView(ScriptEditorView view)
	{
		ViewClosing?.Invoke(this, new DocumentViewEventArgs(view, _viewBindings.GetValueOrDefault(view)));

		if (_recorders.Remove(view, out EditorUndoRecorder? recorder))
			recorder.Dispose();

		_ = _viewBindings.Remove(view);

		view.DocumentView.ConflictChanged -= HandleViewConflictChanged;
		_ = _conflictQuestions.Remove(view.DocumentView);

		view.Dispose();
	}

	// The view raises the change inside the acknowledgment of the coordinator, so the question is posted.
	private void HandleViewConflictChanged(object? sender, EventArgs e)
	{
		if (sender is DocumentTextViewBase { HasConflict: true } view)
			_dispatcher.Post(() => _ = ResolveViewConflictAsync(view));
	}

	/// <summary>
	/// Asks the user which text wins where the typing of a view overlaps a change of another writer, and ends the conflict that way. A view holds its typing back while a
	/// conflict stands, so without the answer the document could not be saved.
	/// </summary>
	/// <param name="view">The view that reported the conflict.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns>A task that completes when the question was answered, or when there was nothing to ask.</returns>
	internal async Task ResolveViewConflictAsync(DocumentTextViewBase view, CancellationToken cancellationToken = default)
	{
		if (_isDisposed || !view.HasConflict || view.DocumentUri is not { } documentUri || !_conflictQuestions.Add(view))
			return;

		try
		{
			ViewConflictChoice choice = await _prompts.AskViewConflictAsync(NameOf(documentUri), cancellationToken).ConfigureAwait(true);

			// A discard or a close may have ended the conflict while the question was open.
			if (_isDisposed || !view.HasConflict)
				return;

			switch (choice)
			{
				case ViewConflictChoice.KeepMine:
					view.KeepViewText();
					break;

				case ViewConflictChoice.UseOther:
					view.TakeStoreText();
					break;
			}
		}
		catch (OperationCanceledException)
		{
			// The question was canceled; the typing stays held back.
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The conflict between the typing in {Document} and another change could not be settled.", documentUri);
		}
		finally
		{
			_ = _conflictQuestions.Remove(view);
		}
	}

	private async Task CloseDroppedAsync(DocumentUri documentUri)
	{
		try
		{
			// The store closes only a document without unsaved changes (DocumentCloseOutcome.UnsavedChanges), so the text is discarded first: a close alone
			// left the dirty document tracked, and the exit of TombIDE asked about its text again. The discard tells that the text is dropped.
			if (!await DiscardAsync(documentUri).ConfigureAwait(true))
				_logger.LogWarning("The unsaved text of {Document} could not be discarded, so the document stays tracked.", documentUri);

			_ = await CloseAsync(documentUri).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The unsaved text of {Document} could not be dropped.", documentUri);
		}
	}

	private void HandleAttachedDocumentChanged(object? sender, AttachedDocumentChangedEventArgs e)
	{
		// The user who types in a preview tab means to keep it, and the next preview would otherwise close it with the text (VS Code does the same).
		if (e.Kind == AttachedDocumentChangeKind.Edited)
			KeepEditedPreviewTabs(e.Snapshot.DocumentUri);

		// The close is raised inside the operation of the coordinator, so the tabs go after it.
		if (e.Kind == AttachedDocumentChangeKind.Closed)
			_dispatcher.Post(() => RemoveTabsWithoutDocument(e.Snapshot.DocumentUri));

		if (e.Kind != AttachedDocumentChangeKind.Renamed || e.OldDocumentUri is not { } oldUri || IdentityPolicy.Comparer.Equals(oldUri, e.Snapshot.DocumentUri))
			return;

		// The calls are idempotent: the explicit rename of the session did them already.
		if (Layout.FindTab(oldUri) is not null)
			Layout.RenameDocument(oldUri, e.Snapshot.DocumentUri);

		RebindLanguage(e.Snapshot.DocumentUri);

		History.HandleDocumentRenamed(oldUri, e.Snapshot.DocumentUri);
	}

	// The undo of the creation of a file deletes the file and closes its document while its tab is open. Such a tab still takes typing, but nothing knows the text any more: it has no unsaved
	// mark, it cannot be saved, and it would close without a question. A document that closed with its last tab has no tab here.
	private void RemoveTabsWithoutDocument(DocumentUri documentUri)
	{
		if (_isDisposed || Store.TryGetSnapshot(documentUri, out _))
			return;

		foreach (EditorTab tab in Layout.FindTabs(documentUri).ToList())
			Layout.Remove(tab);
	}

	private void KeepEditedPreviewTabs(DocumentUri documentUri)
	{
		foreach (EditorTab tab in Layout.Groups.SelectMany(static group => group.Tabs).Where(tab => tab.IsPreview && IdentityPolicy.Comparer.Equals(tab.DocumentUri, documentUri)).ToList())
			Layout.KeepOpen(tab);
	}

	// A rename can move a file into another binding (a `.txt` renamed to `.lua`): the view then takes the language and the features of the new owner.
	private void RebindLanguage(DocumentUri documentUri)
	{
		if (documentUri.LocalPath is not { } path)
			return;

		ActiveBinding? binding = _languages.FindBinding(path);

		foreach (ScriptEditorView view in Views.Where(view => view.DocumentUri is { } viewUri && IdentityPolicy.Comparer.Equals(viewUri, documentUri)))
		{
			if (_viewBindings.TryGetValue(view, out ActiveBinding? current) && ReferenceEquals(current, binding))
				continue;

			view.Attach(documentUri, FeaturesOf(binding), binding?.Language ?? PlainTextLanguage.Instance);
			_viewBindings[view] = binding;
		}

		// Whether the file has a designer depends on its name and its binding, so the strip above the text asks again.
		RefreshSwitchHosts(documentUri);
	}

	private void HandleLayoutChanged(object? sender, EventArgs e)
		=> ActiveViewChanged?.Invoke(this, EventArgs.Empty);

	// A change of an editor setting (the Options window, a hand edit of a file) reaches the open editors at once.
	private void HandleEditorSettingsChanged(object? sender, EventArgs e)
	{
		foreach (ScriptEditorView view in Views)
			_editorSettings.Apply(view);
	}

	private void HandleThemeChanged(object? sender, EventArgs e)
	{
		foreach (ScriptEditorView view in Views)
			_theme.Apply(view);
	}
}
