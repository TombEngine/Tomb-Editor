using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views.Coordination;
using Nickelony.CodeKit.Documents.Views.Layout;
using Nickelony.CodeKit.Editor.Navigation;
using Nickelony.CodeKit.LanguageFeatures.Navigation;
using Nickelony.Toolkit.AsyncCoordination.Threading;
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
/// This is the first, small piece of the documents slice (plan 2.5): what the workbench needs to show a file in a tab. The later items of
/// phase 5 grow it (history tracker, workspace edit applier, drafts, autosave, reload, encodings, recycle bin). Every call is awaited; nothing
/// blocks the UI thread. A tab carries its <see cref="ScriptEditorView"/> as its <see cref="EditorTab.Tag"/>, and the view is disposed when
/// the layout reports the tab closed.
/// </para>
/// <para>
/// The session belongs to the UI thread.
/// </para>
/// </remarks>
internal sealed class DocumentSession : IAsyncDisposable
{
	private static readonly TimeSpan s_publishDelay = TimeSpan.FromMilliseconds(300);

	private readonly ScriptWorkspace _workspace;
	private readonly ScriptEditorServices _services;
	private readonly EditorThemeService _theme;
	private readonly ILogger _logger;
	private readonly DocumentViewCoordinator _coordinator;
	private readonly DocumentOpenOptions _openOptions;
	private readonly SemaphoreSlim _openGate = new(1, 1);

	private int _viewCount;
	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="DocumentSession"/> class.
	/// </summary>
	/// <param name="workspace">The workspace of the project, which locates the resources of the editors.</param>
	/// <param name="identity">The identity policy that the store, the layout, the history and the editors compare documents with.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="history">The navigation history of the workbench, which the editors feed.</param>
	/// <param name="closeConfirmation">Asks what becomes of the unsaved text of a tab that closes.</param>
	/// <param name="theme">The colour theme of the editors.</param>
	/// <param name="logger">The logger.</param>
	public DocumentSession(
		ScriptWorkspace workspace,
		DocumentIdentityPolicy identity,
		IUiDispatcher dispatcher,
		NavigationHistory history,
		DocumentCloseConfirmation closeConfirmation,
		EditorThemeService theme,
		ILogger<DocumentSession> logger)
	{
		_workspace = workspace;
		_theme = theme;
		_logger = logger;

		// The code pages of the Windows-1252 text files need the provider, which the runtime never registers on its own.
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

		Identity = identity;

		_openOptions = new DocumentOpenOptions
		{
			NoBomEncodings = [TextEncoding.Utf8, TextEncoding.Windows1252],
			NewFileFormat = new TextFileFormat(TextEncoding.Utf8, HasBom: false, LineTerminatorStyle.CrLf)
		};

		Store = new DocumentStore(new LocalDocumentFileSystem(), new DocumentStoreOptions { DocumentIdentity = Identity });
		_coordinator = new DocumentViewCoordinator(Store, dispatcher);

		Layout = new EditorLayout(Identity);
		Closer = new EditorTabCloser(Layout, _coordinator, (tab, cancellationToken) => closeConfirmation.ConfirmAsync(this, tab, cancellationToken), dispatcher);
		History = history;

		// The callbacks reach the navigation service through Navigation, which the service sets when it is created: the service opens documents
		// through this session, so it cannot be a constructor argument of it.
		_services = new ScriptEditorServices
		{
			DocumentIdentity = Identity,
			NavigationHistory = history,
			NavigateToLocationAsync = (location, cancellationToken) => Navigation?.NavigateToLocationAsync(location, cancellationToken) ?? Task.FromResult(false),
			OpenLinkAsync = (target, cancellationToken) => Navigation?.OpenLinkAsync(target, cancellationToken) ?? Task.FromResult(false),
			Logger = logger
		};

		Layout.TabClosed += HandleTabClosed;
		Layout.Changed += HandleLayoutChanged;
		_theme.Changed += HandleThemeChanged;
	}

	/// <summary>
	/// Occurs when the tab that is shown changed, or its view did.
	/// </summary>
	public event EventHandler? ActiveViewChanged;

	/// <summary>
	/// Gets or sets what answers the jumps that leave a document (definition in another file, document link); set by the navigation service.
	/// </summary>
	public IEditorNavigationHandler? Navigation { get; set; }

	/// <summary>
	/// Gets or sets what picks the group a file opens in when the caller names none; set by the reference group service.
	/// </summary>
	public IEditorGroupPolicy? GroupPolicy { get; set; }

	/// <summary>
	/// Gets the identity policy that every part of the session compares documents with.
	/// </summary>
	public DocumentIdentityPolicy Identity { get; }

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
	/// Gets the view of the tab that is shown in the active group, or <see langword="null"/> when no tab is open.
	/// </summary>
	public ScriptEditorView? ActiveView => ViewOf(Layout.ActiveTab);

	/// <summary>
	/// Gets the views of every open tab, in layout order.
	/// </summary>
	public IReadOnlyList<ScriptEditorView> Views => [.. Layout.Groups.SelectMany(static group => group.Tabs).Select(ViewOf).OfType<ScriptEditorView>()];

	/// <summary>
	/// Gets the view of a tab.
	/// </summary>
	/// <param name="tab">The tab, or <see langword="null"/>.</param>
	/// <returns>The view, or <see langword="null"/> when the tab is <see langword="null"/> or has none.</returns>
	public static ScriptEditorView? ViewOf(EditorTab? tab)
		=> tab?.Tag as ScriptEditorView;

	/// <summary>
	/// Gets the text a tab shows in its header.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The file name, or the title of a reference.</returns>
	public static string TitleOf(EditorTab tab)
		=> tab.Tag is ReferenceTabContent reference ? reference.Title : tab.DocumentUri.LocalPath is { } path ? Path.GetFileName(path) : tab.DocumentUri.ToString();

	/// <summary>
	/// Gets the element a tab shows.
	/// </summary>
	/// <param name="tab">The tab.</param>
	/// <returns>The editor view of the tab, or the description view of a reference.</returns>
	public static UIElement ContentOf(EditorTab tab)
		=> tab.Tag is ReferenceTabContent reference ? reference.View : ViewOf(tab) ?? throw new InvalidOperationException("The tab has no editor view.");

	/// <summary>
	/// Tells whether a document has unsaved text, in the store or in an editor that did not publish it yet.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <returns><see langword="true"/> when the document has unsaved text.</returns>
	public bool IsModified(DocumentUri documentUri)
		=> (Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot) && snapshot.IsDirty)
			|| _coordinator.GetAttachedViews(documentUri).Any(static view => view.HasPendingEdits);

	/// <summary>
	/// Opens a file in a tab, or shows the tab that has it.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <param name="group">The group that gets the tab, or <see langword="null"/> for the active group.</param>
	/// <param name="activate">Whether the tab becomes the active one.</param>
	/// <param name="preview">Whether the tab is a preview tab that the next preview replaces.</param>
	/// <param name="cancellationToken">A token that cancels the open.</param>
	/// <returns>The tab, or <see langword="null"/> when the file could not be opened (the reason is logged).</returns>
	public async Task<EditorTab?> OpenAsync(
		string path,
		EditorGroup? group = null,
		bool activate = true,
		bool preview = false,
		CancellationToken cancellationToken = default)
	{
		ObjectDisposedException.ThrowIf(_isDisposed, this);
		ArgumentException.ThrowIfNullOrWhiteSpace(path);

		var documentUri = DocumentUri.FromLocalPath(Path.GetFullPath(path));

		// A file never opens in the reference group: with no group named, it goes to the code group.
		group ??= GroupPolicy?.CodeGroup;

		// Two opens of one file never race: the second finds the tab the first made.
		await _openGate.WaitAsync(cancellationToken).ConfigureAwait(true);

		try
		{
			if (Layout.FindTab(documentUri, group) is { } existing)
			{
				if (!preview)
					Layout.KeepOpen(existing);

				if (activate)
					Layout.Activate(existing);

				return existing;
			}

			DocumentViewCoordinatorOpenResult opened = await _coordinator.OpenAsync(documentUri.LocalPath ?? path, _openOptions, cancellationToken).ConfigureAwait(true);

			if (opened.Snapshot is not { } snapshot)
			{
				_logger.LogWarning("The file {Path} could not be opened: {Outcome}.", path, opened.Outcome);

				return null;
			}

			var view = new ScriptEditorView(
				$"view-{++_viewCount}",
				PlainTextLanguage.Instance,
				_workspace.Resources,
				_services,
				publishDelay: s_publishDelay);

			_theme.Apply(view);

			DocumentViewCoordinatorOpenResult bound = await view.OpenAsync(_coordinator, snapshot.DocumentUri, LanguageFeatures.None, cancellationToken).ConfigureAwait(true);

			if (bound.Outcome is not (DocumentViewCoordinatorOpenOutcome.Opened or DocumentViewCoordinatorOpenOutcome.AlreadyOpen))
			{
				view.Dispose();
				_logger.LogWarning("The editor of {Path} could not be bound to its document: {Outcome}.", path, bound.Outcome);

				return null;
			}

			return Layout.Open(snapshot.DocumentUri, tag: view, group: group, activate: activate, isPreview: preview);
		}
		finally
		{
			_ = _openGate.Release();
		}
	}

	/// <summary>
	/// Saves a document: publishes what its editors typed and writes the file.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="cancellationToken">A token that cancels the save.</param>
	/// <returns><see langword="true"/> when the file was written.</returns>
	public async Task<bool> SaveAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
	{
		DocumentViewCoordinatorPublicationResult published = await _coordinator.PublishPendingEditsAsync(documentUri, cancellationToken).ConfigureAwait(true);

		if (published.Snapshot is not { } current)
			return false;

		DocumentViewCoordinatorDocumentResult<DocumentCommitResult> committed = await _coordinator
			.CommitAsync(new DocumentCommitRequest(current.Identity, current.OnDiskStamp), cancellationToken)
			.ConfigureAwait(true);

		return committed.StoreResult?.Outcome == DocumentCommitOutcome.Committed;
	}

	/// <summary>
	/// Renames the file of a document; the tabs, the editors and the navigation history follow it.
	/// </summary>
	/// <param name="documentUri">The document.</param>
	/// <param name="destinationPath">The new full path.</param>
	/// <param name="cancellationToken">A token that cancels the rename.</param>
	/// <returns><see langword="true"/> when the file was renamed.</returns>
	public async Task<bool> RenameAsync(DocumentUri documentUri, string destinationPath, CancellationToken cancellationToken = default)
	{
		if (!Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
			return false;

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
	/// <param name="cancellationToken">A token that cancels the release.</param>
	/// <returns>A task that completes when the document is released.</returns>
	public async Task ReleaseAsync(DocumentUri documentUri, CancellationToken cancellationToken = default)
	{
		if (Store.TryGetSnapshot(documentUri, out DocumentSnapshot? snapshot))
			_ = await _coordinator.ReleaseAsync(new DocumentReleaseRequest(snapshot.Identity), cancellationToken).ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		Layout.TabClosed -= HandleTabClosed;
		Layout.Changed -= HandleLayoutChanged;
		_theme.Changed -= HandleThemeChanged;

		// The views leave the coordinator first, then the store stops, so no refresh reaches a view that is gone.
		foreach (ScriptEditorView view in Views)
			view.Dispose();

		Closer.Dispose();

		await _coordinator.DisposeAsync().ConfigureAwait(true);
		_openGate.Dispose();
	}

	private void HandleTabClosed(object? sender, TabClosedEventArgs e)
	{
		ViewOf(e.Tab)?.Dispose();

		// A document that closes with unsaved text was dropped by the user (the close question came first), so its text goes and the next open
		// reads the file again.
		if (e.IsLastTabOfDocument && Store.TryGetSnapshot(e.Tab.DocumentUri, out DocumentSnapshot? snapshot) && snapshot.IsDirty)
			_ = ReleaseDroppedAsync(e.Tab.DocumentUri);
	}

	private async Task ReleaseDroppedAsync(DocumentUri documentUri)
	{
		try
		{
			await ReleaseAsync(documentUri).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The unsaved text of {Document} could not be dropped.", documentUri);
		}
	}

	private void HandleLayoutChanged(object? sender, EventArgs e)
		=> ActiveViewChanged?.Invoke(this, EventArgs.Empty);

	private void HandleThemeChanged(object? sender, EventArgs e)
	{
		foreach (ScriptEditorView view in Views)
			_theme.Apply(view);
	}
}
