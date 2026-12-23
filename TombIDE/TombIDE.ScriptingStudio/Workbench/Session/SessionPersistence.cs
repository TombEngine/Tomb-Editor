using ICSharpCode.AvalonEdit.Document;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.EditorGroups;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.State;
using TombIDE.ScriptingStudio.Workbench.Layouts;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Workbench.Session;

/// <summary>
/// Remembers what the user had open in a project and puts it back: the open tabs with the caret and the first visible
/// line of each, the pinned and active tabs, and the arrangement of the dock with the name of the layout in force. It is a startup step
/// (restore) and a stop step (save).
/// </summary>
/// <remarks>
/// <para>
/// Restore: the saved tabs open (a path that is missing, outside the project or inside <c>.tide</c> opens nothing, see
/// <see cref="ProjectStateService.TryResolveKey"/>), then the saved arrangement is applied. When no tab was restored (first open, no file, an
/// empty list, every path missing or rejected) the main script file of the project opens, as in WinForms; a missing main file opens nothing
/// and logs a warning. A file of another version or with damaged text is read as no state and the next save replaces it; a file that cannot
/// be read at all is never written over.
/// </para>
/// <para>
/// Save: after every change of the arrangement (a tab opened, closed, moved or pinned, a panel docked or resized, a layout switched), once
/// the changes pause, and a last time when the studio stops. The state is captured on the UI thread and written in the order it was captured.
/// Nothing is saved before the restore finished, so a studio that stopped early never replaces the state with an empty one. The scroll of a
/// tab that was never shown stays as it was restored, because its editor has no layout to read it from.
/// </para>
/// </remarks>
internal sealed class SessionPersistence(
	ProjectStateService state,
	DocumentSession documents,
	StudioLayoutService layouts,
	ReferenceGroupService references,
	IScriptingStudioProjectSource source,
	IUiDispatcher dispatcher,
	ILogger<SessionPersistence> logger) : IStudioStartupStep, IStudioStopStep, IDisposable, IAsyncDisposable
{
	private static readonly TimeSpan s_saveDelay = TimeSpan.FromMilliseconds(500);

	// The first visible line of a restored view whose editor has not been laid out yet, so a save does not read its zero scroll as the line.
	private readonly Dictionary<ScriptEditorView, int> _pendingFirstLines = [];

	private readonly WriteChain _writes = new(logger);
	private IDisposable? _timer;
	private bool _isRestored;
	private bool _isStopped;
	private bool _mayWriteTabs = true;
	private bool _mayWriteLayout = true;

	/// <summary>
	/// Gets a value indicating whether the restore finished and the session writes its state.
	/// </summary>
	public bool IsRestored => _isRestored;

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Session;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		if (layouts.Dock is not { } dock)
		{
			logger.LogWarning("The workbench has no dock, so the session of the project is neither restored nor saved.");

			return;
		}

		ProjectStateRead<TabsState> tabsRead = await state.ReadStateAsync<TabsState>(TabsState.FileName, cancellationToken).ConfigureAwait(true);
		ProjectStateRead<LayoutState> layoutRead = await state.ReadStateAsync<LayoutState>(LayoutState.FileName, cancellationToken).ConfigureAwait(true);

		_mayWriteTabs = tabsRead.MayWrite;
		_mayWriteLayout = layoutRead.MayWrite;

		TabsState? tabs = tabsRead.Value is { Version: TabsState.CurrentVersion } current && IsWellFormed(current) ? current : null;
		LayoutState? layout = layoutRead.Value is { Version: LayoutState.CurrentVersion } saved && saved.Panels is not null && saved.Editors is not null ? saved : null;

		int restored = tabs is null ? 0 : await OpenTabsAsync(tabs, cancellationToken).ConfigureAwait(true);

		if (restored == 0)
			_ = await OpenMainScriptAsync(cancellationToken).ConfigureAwait(true);

		ApplyLayout(layout);
		references.Restore(layout?.ReferenceGroup);
		ActivateTab(tabs);

		_isRestored = true;

		dock.ArrangementChanged += HandleChanged;
		layouts.Changed += HandleChanged;

		// What the restore itself arranged is the state now, so the first save follows it.
		RequestSave();
	}

	/// <inheritdoc/>
	public async Task StopAsync(CancellationToken cancellationToken)
	{
		_timer?.Dispose();
		_timer = null;

		if (layouts.Dock is { } dock)
		{
			dock.ArrangementChanged -= HandleChanged;
			layouts.Changed -= HandleChanged;
		}

		// The state is read from the live window, so it is captured before the window goes; the write is awaited last.
		SaveNow();

		_isStopped = true;

		await _writes.Completion.ConfigureAwait(true);
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_timer?.Dispose();
		_timer = null;
	}

	/// <summary>
	/// Waits for the saves that are under way, so a disposal that ran no stop step (a crash of the test host, a studio that was not stopped) does not leave the second half of a save
	/// (the layout after the tabs) to be asked for behind the disposal of the state service, which would refuse it.
	/// </summary>
	/// <returns>A task that completes when the writes that were asked for have ended.</returns>
	public async ValueTask DisposeAsync()
	{
		Dispose();

		// No new save starts from here, and the state is not captured again: this is a disposal, not a stop.
		_isStopped = true;

		await _writes.Completion.ConfigureAwait(true);
	}

	private static bool IsWellFormed(TabsState tabs)
		=> tabs.Tabs is not null && tabs.Tabs.All(static tab => tab is not null && !string.IsNullOrWhiteSpace(tab.Key));

	private async Task<int> OpenTabsAsync(TabsState tabs, CancellationToken cancellationToken)
	{
		int opened = 0;
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (TabState saved in tabs.Tabs)
		{
			// A key that leaves the project, names .tide or points at a network path resolves to nothing: a .tide can arrive in someone else's archive.
			if (!state.TryResolveKey(saved.Key, out string path) || !seen.Add(path + "|" + (saved.EditorId ?? TextStudioEditor.Id)) || !File.Exists(path))
				continue;

			EditorTab? tab = await documents.OpenAsync(path, activate: false, editorId: saved.EditorId, cancellationToken: cancellationToken).ConfigureAwait(true);

			if (tab is null)
				continue;

			opened++;

			if (DocumentSession.GetView(tab) is { } view)
				Restore(view, saved);

			if (saved.Pinned)
				documents.Layout.Pin(tab);
		}

		return opened;
	}

	private async Task<bool> OpenMainScriptAsync(CancellationToken cancellationToken)
	{
		string? main = source.MainScriptFile;

		if (string.IsNullOrWhiteSpace(main) || !File.Exists(main))
		{
			logger.LogWarning("The main script file of the project ({File}) does not exist, so no file was opened.", main);

			return false;
		}

		return await documents.OpenAsync(main, cancellationToken: cancellationToken).ConfigureAwait(true) is not null;
	}

	private void ApplyLayout(LayoutState? layout)
	{
		// The arrangement the project saved wins over what its layout holds. When that layout is gone, the arrangement stands under the default one, so it is never kept in another layout of the user.
		string name = layout is null ? layouts.Layouts.StartName : layout.ActiveLayout ?? StudioLayoutPresets.DefaultName;

		if ((layouts.PutInForce(name) ?? layouts.PutInForce(StudioLayoutPresets.DefaultName)) is not { } named)
			return;

		if (layout is not null)
		{
			if (!layouts.Apply(layout.Editors, layout.Panels, "the layout of the project"))
				_ = layouts.Apply(named);
		}
		else
		{
			_ = layouts.Apply(named);
		}
	}

	private void ActivateTab(TabsState? tabs)
	{
		if (tabs?.Active is not { } key || !state.TryResolveKey(key, out string path))
			return;

		// The tab of the file is keyed by the spelling of the workspace.
		var uri = Nickelony.Toolkit.LocalPaths.DocumentUri.FromLocalPath(documents.InWorkspaceSpelling(path));

		// A file can be open as a table and as code: the saved editor picks the one that was active, and an older file takes the first.
		EditorTab? tab = tabs.ActiveEditorId is { } editorId
			? documents.Layout.FindTabs(uri).FirstOrDefault(candidate => DocumentSession.EditorOf(candidate)?.EditorId == editorId)
			: null;

		tab ??= documents.Layout.FindTab(uri);

		if (tab is not null)
			documents.Layout.Activate(tab);
	}

	private void Restore(ScriptEditorView view, TabState saved)
	{
		TextDocument document = view.Editor.Document;
		DocumentLine line = document.GetLineByNumber(Math.Clamp(saved.CaretLine, 1, document.LineCount));

		view.Editor.CaretOffset = line.Offset + Math.Clamp(saved.CaretColumn - 1, 0, line.Length);

		int first = Math.Clamp(saved.FirstVisibleLine, 1, document.LineCount);

		if (first <= 1)
			return;

		// The scroll needs the layout of the editor, which exists once the tab has been shown.
		_pendingFirstLines[view] = first;

		if (view.IsLoaded)
		{
			ApplyScroll(view);

			return;
		}

		void OnLoaded(object? sender, RoutedEventArgs e)
		{
			view.Loaded -= OnLoaded;
			dispatcher.Post(() => ApplyScroll(view), UiDispatcherPriority.Background);
		}

		view.Loaded += OnLoaded;
	}

	private void ApplyScroll(ScriptEditorView view)
	{
		if (!_pendingFirstLines.Remove(view, out int first))
			return;

		var textView = view.Editor.TextArea.TextView;

		if (first > view.Editor.Document.LineCount)
			return;

		view.Editor.ScrollToVerticalOffset(textView.GetVisualTopByDocumentLine(first));
	}

	private void HandleChanged(object? sender, EventArgs e)
		=> RequestSave();

	// The changes of a burst (a drag, a layout switch) become one write.
	private void RequestSave()
	{
		if (!_isRestored || _isStopped || _timer is not null)
			return;

		_timer = dispatcher.Schedule(s_saveDelay, () =>
		{
			dispatcher.Post(() =>
			{
				_timer = null;
				SaveNow();
			});
		});
	}

	internal void SaveNow()
	{
		if (!_isRestored || _isStopped || layouts.Capture() is not { } captured)
			return;

		(EditorLayoutState editors, string panels) = captured;
		TabsState tabs = CaptureTabs();
		var layout = new LayoutState(LayoutState.CurrentVersion, layouts.ActiveName, panels, editors, references.Capture());

		_ = _writes.Append(() => WriteAsync(tabs, layout));
	}

	private TabsState CaptureTabs()
	{
		var tabs = new List<TabState>();
		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (EditorTab tab in documents.Layout.Groups.SelectMany(static group => group.Tabs))
		{
			if (tab.DocumentUri.LocalPath is not { } path || !state.TryGetKey(path, out string key) || DocumentSession.EditorOf(tab) is not { } editor || !seen.Add(key + "|" + editor.EditorId))
				continue;

			// An editor that is no text editor has no caret to keep: its tab is listed with its kind, so it comes back as the same editor.
			if (editor.TextView is not { } view)
			{
				tabs.Add(new TabState(key, 1, 1, 1, tab.IsPinned, editor.EditorId));

				continue;
			}

			TextLocation caret = view.Editor.TextArea.Caret.Location;
			int first = _pendingFirstLines.TryGetValue(view, out int pending) ? pending : FirstVisibleLine(view);

			tabs.Add(new TabState(key, caret.Line, caret.Column, first, tab.IsPinned, editor.EditorId));
		}

		string? active = documents.Layout.ActiveTab is { } activeTab && activeTab.DocumentUri.LocalPath is { } activePath && state.TryGetKey(activePath, out string activeKey)
			? activeKey
			: null;

		string? activeEditorId = active is not null && documents.Layout.ActiveTab is { } current ? DocumentSession.EditorOf(current)?.EditorId : null;

		return new TabsState(TabsState.CurrentVersion, tabs, active, activeEditorId);
	}

	private static int FirstVisibleLine(ScriptEditorView view)
	{
		var textView = view.Editor.TextArea.TextView;

		return view.IsLoaded && textView.GetDocumentLineByVisualTop(textView.VerticalOffset + (textView.DefaultLineHeight / 2.0)) is { } line ? line.LineNumber : 1;
	}

	private async Task WriteAsync(TabsState tabs, LayoutState layout)
	{
		if (_mayWriteTabs)
			_ = await state.WriteAsync(TabsState.FileName, tabs).ConfigureAwait(true);

		if (_mayWriteLayout)
			_ = await state.WriteAsync(LayoutState.FileName, layout).ConfigureAwait(true);
	}
}
