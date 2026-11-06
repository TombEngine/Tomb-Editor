using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.CodeKit.Editor.Wpf.AutoClosing;
using Nickelony.CodeKit.Editor.Wpf.Bookmarks;
using Nickelony.CodeKit.Editor.Wpf.Comments;
using Nickelony.CodeKit.Editor.Wpf.Editing;
using Nickelony.CodeKit.Editor.Wpf.LineStatus;
using TombLib.Scripting.UI.Diagnostics;
using TombLib.Scripting.UI.Documents;
using TombLib.Scripting.UI.Editors;
using TombLib.Scripting.UI.Presentation;

namespace TombLib.Scripting.UI.Bases;

/// <summary>
/// Construction-time composition of the per-editor services created in the
/// <see cref="TextEditorBase"/> constructor.
///	<para>
/// This is not a general-purpose service locator or DI service collection.
/// Every member is 1:1 with the editor instance it was created for and depends
/// on the editor being constructed (document, text area, popup host, etc.),
/// so real DI composition is not applicable here.
///
/// The name intentionally uses "composition" rather than "collection" to reflect
/// that it is a fixed, narrow set of services rather than an extensible registry.
///
/// Ownership and lifetime:
/// the composition object (and each service) is owned by the editor
/// instance that created it and lives exactly as long as that editor; the constructor fields
/// it into <see cref="TextEditorBase"/> readonly fields, after which the composition object
/// itself is discarded.
/// </para>
/// </summary>
internal sealed class TextEditorServiceComposition
{
	private TextEditorServiceComposition(
		AutoClosingService autoClosingService,
		BookmarkTracker bookmarkCoordinator,
		IBookmarkStore bookmarkStore,
		LineCommentService commentService,
		ContentPersistenceCoordinator contentPersistenceCoordinator,
		TextDiagnosticToolTipService diagnosticToolTipService,
		TextEditorViewStateCoordinator statusCoordinator,
		EditorToolTipPresenter toolTipPresenter,
		UnsavedChangesTracker unsavedChangesTracker)
	{
		AutoClosingService = autoClosingService;
		BookmarkTracker = bookmarkCoordinator;
		BookmarkStore = bookmarkStore;
		CommentService = commentService;
		ContentPersistenceCoordinator = contentPersistenceCoordinator;
		DiagnosticToolTipService = diagnosticToolTipService;
		StatusCoordinator = statusCoordinator;
		ToolTipPresenter = toolTipPresenter;
		UnsavedChangesTracker = unsavedChangesTracker;
	}

	public AutoClosingService AutoClosingService { get; }
	public BookmarkTracker BookmarkTracker { get; }
	public IBookmarkStore BookmarkStore { get; }
	public LineCommentService CommentService { get; }
	public ContentPersistenceCoordinator ContentPersistenceCoordinator { get; }
	public TextDiagnosticToolTipService DiagnosticToolTipService { get; }
	public TextEditorViewStateCoordinator StatusCoordinator { get; }
	public EditorToolTipPresenter ToolTipPresenter { get; }
	public UnsavedChangesTracker UnsavedChangesTracker { get; }

	/// <summary>
	/// Creates the service composition for the given editor.
	/// </summary>
	/// <param name="editor">The editor the services are created for.</param>
	/// <returns>The service composition bound to the editor.</returns>
	public static TextEditorServiceComposition Create(TextEditorBase editor)
	{
		var bookmarkCoordinator = new BookmarkTracker(documentProvider: () => editor.Document);
		bookmarkCoordinator.Changed += (_, _) =>
		{
			editor.InvalidateBookmarkMargin();
			editor.SaveBookmarks();
		};

		var unsavedChangesTracker = new UnsavedChangesTracker(documentProvider: () => editor.Document);
		unsavedChangesTracker.Changed += (_, _) => editor.InvalidateChangeMarkerMargin();

		return new TextEditorServiceComposition(
			autoClosingService: new AutoClosingService(),

			bookmarkCoordinator: bookmarkCoordinator,

			bookmarkStore: new BookmarkSidecarStore(".bkmrk"),

			commentService: new LineCommentService(),

			contentPersistenceCoordinator: new ContentPersistenceCoordinator(
				contentProvider: () => editor.Content,
				suppressedProvider: () => editor.ProcessingMode == EditorProcessingMode.Suppressed,
				useDelayedScheduling: true),

			diagnosticToolTipService: new TextDiagnosticToolTipService(
				onDiagnosticsChanged: () => editor.InvalidateDiagnosticLayer()),

			statusCoordinator: new TextEditorViewStateCoordinator(
				textArea: editor.TextArea,
				raiseStatusChanged: editor.RaiseStatusChanged,
				raiseZoomChanged: editor.RaiseZoomChanged),

			toolTipPresenter: new EditorToolTipPresenter(editor),

			unsavedChangesTracker: unsavedChangesTracker);
	}
}
