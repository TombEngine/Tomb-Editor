using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.DragAndDrop;
using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.FileWatching;
using Nickelony.Toolkit.LocalPaths;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Files;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Localization;
using TombIDE.ScriptingStudio.State;
using TombLib.Scripting;
using TombLib.Scripting.State;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The File Explorer of the script folder (plan T29, D4, phase 7): a tree of the files and folders that the language bindings of the engine own, with the
/// file operations of the toolbar, the context menu, the keys, drag and drop and the clipboard.
/// </summary>
/// <remarks>
/// <para>
/// The tree is a <see cref="TreeListController{TItem, TKey}"/> over a <see cref="FileTreeSource"/> of the script folder. Show All Files off lists only the files
/// that a binding of the workspace owns (and the folders that hold them); on, every file below the script root is listed, and the ones no binding owns are
/// dimmed and open as plain text. The project state folder (<c>.tide</c>) is never listed in either mode, which is the one shared exclusion of T46. A
/// folder that was read once follows the disk (the watcher). Opening a file (Enter, a double-click) goes through the document session.
/// </para>
/// <para>
/// Create, rename, move, copy and delete run through <see cref="ExplorerFileOperations"/> (awaited, with the open documents following, a delete to the
/// recycle bin, an undo history of the explorer). Whether Show All Files is on and which folders are open are kept per project in <c>explorer.json</c>.
/// </para>
/// </remarks>
internal sealed partial class ExplorerViewModel : ObservableObject, IDisposable
{
	private static readonly TimeSpan s_saveDelay = TimeSpan.FromMilliseconds(400);

	private readonly LanguageBindingRegistry _bindings;
	private readonly DocumentSession _documents;
	private readonly ExplorerFileOperations _operations;
	private readonly ProjectStateService _state;
	private readonly IFileShell _shell;
	private readonly string _projectRoot;
	private readonly IUiDispatcher _dispatcher;
	private readonly ILocalizationService _localization;
	private readonly ILogger _logger;
	private readonly IDisposable _follow;
	private readonly DragHub _hub = new();
	private readonly FileTreeEntryFilter _filter;
	private readonly Func<FileMoveRequest, CancellationToken, Task<bool>> _confirmMoveAsync;

	private FileClipboardService? _clipboard;
	private IDisposable? _saveTimer;
	private bool _isRestoring = true;
	private bool _isLoaded;
	private bool _isDisposed;

	[ObservableProperty]
	private bool _showAllFiles;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(EmptyText))]
	private bool _isEmpty;

	[ObservableProperty]
	[NotifyPropertyChangedFor(nameof(EmptyText))]
	private string _filterText = string.Empty;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExplorerViewModel"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose script folder is the root of the tree.</param>
	/// <param name="bindings">The language bindings, which decide what is listed.</param>
	/// <param name="documents">The documents, which open a file that is activated.</param>
	/// <param name="operations">The file operations.</param>
	/// <param name="state">The state of the project, which keeps the choices of the explorer.</param>
	/// <param name="shell">The shell of the system.</param>
	/// <param name="strings">The texts of the tree control.</param>
	/// <param name="localization">The localization service.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger.</param>
	/// <param name="decorations">The decoration source (problem badges), or <see langword="null"/> for none.</param>
	public ExplorerViewModel(
		ScriptWorkspace workspace,
		LanguageBindingRegistry bindings,
		DocumentSession documents,
		ExplorerFileOperations operations,
		ProjectStateService state,
		IFileShell shell,
		ControlStrings strings,
		ILocalizationService localization,
		IUiDispatcher dispatcher,
		ILogger<ExplorerViewModel> logger,
		ExplorerProblemBadges? decorations = null)
	{
		_bindings = bindings;
		_documents = documents;
		_operations = operations;
		_state = state;
		_shell = shell;
		_projectRoot = Path.GetFullPath(workspace.ProjectRoot);
		_dispatcher = dispatcher;
		_localization = localization;
		_logger = logger;

		RootPath = Path.GetFullPath(workspace.ScriptFolder);

		_filter = new FileTreeEntryFilter(Decide);

		Source = new FileTreeSource(RootPath, operations.FileSystem, new FileTreeSourceOptions { EntryFilter = _filter });

		// The tree reloads the folders that its own operations change.
		_follow = Source.Follow(operations.Service);

		// The files the engine needs are confirmed before a move (a drag, and a paste of a cut through the same delegate) and before a rename.
		_confirmMoveAsync = (request, cancellationToken) => operations.ConfirmMoveAsync(request.SourcePaths, cancellationToken);

		var policy = new FileTreePolicy(operations.Service, Source)
		{
			ConfirmMoveAsync = _confirmMoveAsync,
			ConfirmRenameAsync = (request, cancellationToken) => operations.ConfirmRenameAsync(request.FilePath, cancellationToken)
		};

		Controller = new TreeListController<FileTreeItem, string>(
			Source,
			new TreeListControllerHooks<FileTreeItem> { DescribeItem = Describe },
			policy,
			decorations,
			strings.Fill(TreeListControllerOptions.Default),
			dispatcher: dispatcher,
			reportFault: exception => logger.LogWarning(exception, "The File Explorer contained a fault."));

		Coordinator = new TreeListDragCoordinator<FileTreeItem, string>(
			Controller,
			_hub,
			sourcePolicy: policy,
			dropPolicy: policy,
			options: new TreeListDragCoordinatorOptions { Drag = strings.Fill(DragOptions.Default) },
			reportFault: exception => logger.LogWarning(exception, "The File Explorer contained a fault in a drag."));

		Controller.ItemsActivated += HandleItemsActivated;
		Controller.DeleteRequested += HandleDeleteRequested;
		Controller.ClipboardRequested += HandleClipboardRequested;
		Controller.StateChanged += HandleControllerStateChanged;

		// The watcher is optional: a folder that cannot be watched is read again by Refresh. The tree has no live updates then, and the log says so.
		Source.FileWatchFailed += HandleFileWatchFailed;

		FileWatcherStartOutcome watching = Source.StartWatching();

		if (watching is not (FileWatcherStartOutcome.Started or FileWatcherStartOutcome.AlreadyRunning))
			_logger.LogWarning("The File Explorer does not follow {Folder} ({Outcome}), so changes made outside the studio show after a refresh.", RootPath, watching);

		_ = RestoreAsync();
	}

	/// <summary>
	/// Occurs when the tree should be shown (a command that acts on it was run while its pane is hidden).
	/// </summary>
	public event EventHandler? ShowRequested;

	/// <summary>
	/// Gets the text of the empty state: the folder has nothing to list, or the filter hides everything.
	/// </summary>
	public string EmptyText => _localization[FilterText.Length > 0 ? "~TombIDE.Explorer.NoMatch" : "~TombIDE.Explorer.Empty"];

	/// <summary>
	/// Gets the entry filter of the tree, which the file mode of the palette uses too, so a file that the explorer never lists (the state folder of the project) is not
	/// offered either.
	/// </summary>
	public FileTreeEntryFilter EntryFilter => _filter;

	/// <summary>
	/// Gets the folder the tree shows.
	/// </summary>
	public string RootPath { get; }

	/// <summary>
	/// Gets the source of the tree.
	/// </summary>
	public FileTreeSource Source { get; }

	/// <summary>
	/// Gets the controller of the tree, which the view draws.
	/// </summary>
	public TreeListController<FileTreeItem, string> Controller { get; }

	/// <summary>
	/// Gets the drag coordinator of the tree.
	/// </summary>
	public TreeListDragCoordinator<FileTreeItem, string> Coordinator { get; }

	/// <summary>
	/// Gets the file operations of the explorer.
	/// </summary>
	public ExplorerFileOperations Operations => _operations;

	/// <summary>
	/// Gets the path of the item that was selected last, or <see langword="null"/> when nothing is selected.
	/// </summary>
	public string? SelectedPath => Controller.SelectedKeys.Count > 0 ? Controller.SelectedKeys[^1] : null;

	/// <summary>
	/// Gets the paths of the selected items, without an item whose folder is selected too.
	/// </summary>
	public IReadOnlyList<string> SelectedRootPaths => [.. Controller.GetSelectedRoots().Select(static row => row.Key)];

	/// <summary>
	/// Gets the folder a new item goes into: the selected folder, the folder of the selected file, or the root.
	/// </summary>
	public string SelectedFolder
	{
		get
		{
			IReadOnlyList<TreeListRowSnapshot<FileTreeItem, string>> selected = Controller.GetSelectedRows();

			if (selected.Count == 0)
				return RootPath;

			TreeListRowSnapshot<FileTreeItem, string> last = selected[^1];

			return last.Item.IsDirectory ? last.Key : Path.GetDirectoryName(last.Key) ?? RootPath;
		}
	}

	/// <summary>
	/// Gives the explorer the clipboard of the system, which only the view can build (it belongs to its control).
	/// </summary>
	/// <param name="clipboard">The clipboard that cut, copy and paste read and fill.</param>
	public void UseClipboard(IFileClipboard clipboard)
	{
		_clipboard = new FileClipboardService(_operations.Service, Source, clipboard) { ConfirmMoveAsync = _confirmMoveAsync };
	}

	/// <summary>
	/// Reads the folders again.
	/// </summary>
	public void Refresh()
		=> Source.Refresh();

	/// <summary>
	/// Collapses every open folder.
	/// </summary>
	public void CollapseAll()
	{
		foreach (TreeListRow row in Controller.GetRows(0, Controller.RowCount))
		{
			if (row.IsExpanded && row.Key is string key)
				Controller.Collapse(key);
		}
	}

	/// <summary>
	/// Tells whether the tree lists a file, by the rules of the current mode.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> when the file is listed (dimmed or not).</returns>
	public bool IsListed(string path)
		=> GetVisibility(path, isDirectory: false) != FileTreeEntryVisibility.Hidden;

	/// <summary>
	/// Opens the box of a new file or folder in the selected folder.
	/// </summary>
	/// <param name="isFolder">Whether the item is a folder.</param>
	/// <returns><see langword="true"/> when the box opened.</returns>
	public Task<bool> BeginCreateAsync(bool isFolder)
	{
		ShowRequested?.Invoke(this, EventArgs.Empty);

		return Source.KeyComparer.Equals(SelectedFolder, Source.RootFolderPath)
			? Controller.BeginCreateInRootAsync(isFolder)
			: Controller.BeginCreateAsync(SelectedFolder, isFolder);
	}

	/// <summary>
	/// Starts the inline rename of the selected item.
	/// </summary>
	/// <returns><see langword="true"/> when the box opened.</returns>
	public bool BeginRename()
		=> Controller.BeginRename();

	/// <summary>
	/// Deletes the selected items after the question.
	/// </summary>
	/// <returns><see langword="true"/> when they were deleted.</returns>
	public Task<bool> DeleteSelectedAsync()
		=> _operations.DeleteAsync(SelectedRootPaths);

	/// <summary>
	/// Cuts, copies or pastes through the clipboard of the system.
	/// </summary>
	/// <param name="kind">What to do.</param>
	/// <returns>A task that completes when it is done.</returns>
	public async Task RunClipboardAsync(TreeListClipboardKind kind)
	{
		if (_clipboard is not { } clipboard)
			return;

		try
		{
			switch (kind)
			{
				case TreeListClipboardKind.Cut:
					await clipboard.CutAsync(SelectedRootPaths, CancellationToken.None).ConfigureAwait(true);
					break;

				case TreeListClipboardKind.Copy:
					await clipboard.CopyAsync(SelectedRootPaths, CancellationToken.None).ConfigureAwait(true);
					break;

				default:
					await PasteAsync(clipboard).ConfigureAwait(true);
					break;
			}
		}
		catch (Exception exception) when (exception is IOException or InvalidOperationException)
		{
			_logger.LogWarning(exception, "The clipboard operation {Kind} of the File Explorer failed.", kind);
		}
	}

	/// <summary>
	/// Undoes the last operation of the explorer.
	/// </summary>
	/// <returns>The result of the undo.</returns>
	public async Task<UndoResult> UndoAsync()
		=> await _operations.Service.History.UndoAsync().ConfigureAwait(true);

	/// <summary>
	/// Does the last undone operation again.
	/// </summary>
	/// <returns>The result of the redo.</returns>
	public async Task<UndoResult> RedoAsync()
		=> await _operations.Service.History.RedoAsync().ConfigureAwait(true);

	/// <summary>
	/// Opens the folders above a file and selects its row.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> when the file is below the script folder and the tree shows it now.</returns>
	public async Task<bool> RevealAsync(string path)
	{
		string full = Path.GetFullPath(path);

		if (!Contains(full) || ProjectStateFolder.IsExcludedRelativePath(Path.GetRelativePath(RootPath, full)) || !File.Exists(full) && !Directory.Exists(full))
			return false;

		// A file of a folder that the profile leaves out is in no mode of the tree, so Show All Files would not bring it back: nothing is revealed and the mode stays.
		if (IsLeftOut(full, Directory.Exists(full)))
			return false;

		// A file the current mode hides is shown by the other mode, as the VS Code explorer clears its filter to reveal.
		if (!IsListed(full) && !ShowAllFiles)
			ShowAllFiles = true;

		ShowRequested?.Invoke(this, EventArgs.Empty);

		int row = await Controller.RevealAsync(Source.GetAncestorKeys(full), full).ConfigureAwait(true);

		return row >= 0;
	}

	/// <summary>
	/// Reveals the file of the active tab.
	/// </summary>
	/// <returns><see langword="true"/> when the tree shows the file now.</returns>
	public Task<bool> RevealActiveFileAsync()
		=> ActiveFilePath is { } path ? RevealAsync(path) : Task.FromResult(false);

	/// <summary>
	/// Gets the full path of the file of the active tab, or <see langword="null"/> when there is none.
	/// </summary>
	public string? ActiveFilePath
		=> _documents.Layout.ActiveTab?.DocumentUri.LocalPath;

	/// <summary>
	/// Shows the selected item (or, with none selected, the file of the active tab) in Explorer of Windows.
	/// </summary>
	/// <returns><see langword="true"/> when there was an item to show.</returns>
	public bool OpenContainingFolder()
	{
		string? path = SelectedPath ?? ActiveFilePath;

		if (path is null)
			return false;

		_shell.OpenContainingFolder(path);

		return true;
	}

	/// <summary>
	/// Shows the folder of the project in Explorer of Windows.
	/// </summary>
	public void OpenProjectFolder()
	{
		_logger.LogInformation("Showing the project folder in the file explorer: {Path}", _projectRoot);

		_shell.Open(_projectRoot);
	}

	/// <summary>
	/// Writes the choices of the explorer now (the studio stops, or a test waits for the file).
	/// </summary>
	/// <returns>A task that completes when the file was written.</returns>
	public Task SaveStateAsync()
	{
		_saveTimer?.Dispose();
		_saveTimer = null;

		return _isRestoring ? Task.CompletedTask : _state.WriteAsync(ExplorerState.FileName, CaptureState());
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_saveTimer?.Dispose();

		Controller.ItemsActivated -= HandleItemsActivated;
		Controller.DeleteRequested -= HandleDeleteRequested;
		Controller.ClipboardRequested -= HandleClipboardRequested;
		Controller.StateChanged -= HandleControllerStateChanged;
		Source.FileWatchFailed -= HandleFileWatchFailed;

		_follow.Dispose();
		Coordinator.Dispose();
		Controller.Dispose();
		Source.Dispose();
	}

	partial void OnShowAllFilesChanged(bool value)
	{
		// The filter reloads every folder that is listed, so the open ones keep their rows (a refresh of the tree reads the root only).
		_filter.Invalidate();

		ScheduleSave();
	}

	// A file the engine needs says so in its tooltip (T33): renaming, moving or deleting it asks first.
	private TreeListItemDescriptor Describe(FileTreeItem item)
	{
		TreeListItemDescriptor descriptor = item.Describe();

		return !item.IsDirectory && _operations.IsRequiredFile(item.FilePath)
			? descriptor with { Tooltip = descriptor.Tooltip + Environment.NewLine + _localization["~TombIDE.Explorer.RequiredTip"] }
			: descriptor;
	}

	// Below the script folder: the folder itself is not.
	private bool Contains(string path)
		=> LocalPath.TryNormalize(path, out string normalizedPath)
			&& LocalPath.TryNormalize(RootPath, out string normalizedRoot)
			&& LocalPath.TryGetRelativePath(normalizedPath, normalizedRoot, LocalPathComparisonPolicy.CaseInsensitive, out string relative)
			&& relative.Length > 0;

	private FileTreeEntryVisibility Decide(FileTreeEntry entry, string relativePath)
		=> GetVisibility(entry.FilePath, entry.IsDirectory);

	private bool IsLeftOut(string path, bool isDirectory)
		=> (isDirectory ? path : Path.GetDirectoryName(path)) is { } folder && _bindings.Matcher.IsFolderExcluded(folder);

	private FileTreeEntryVisibility GetVisibility(string path, bool isDirectory)
	{
		string relative = Path.GetRelativePath(RootPath, path);

		// The state folder of the project is never listed, even when the script folder is the project folder (T46).
		if (ProjectStateFolder.IsExcludedRelativePath(relative))
			return FileTreeEntryVisibility.Hidden;

		// A folder that the profile leaves out in full (the Engine folder of a TombEngine project, which WinForms removed from its tree), and what is in it, is never listed, in either mode.
		if (IsLeftOut(path, isDirectory))
			return FileTreeEntryVisibility.Hidden;

		// A folder is listed so the files below it can be found; the engine may bind a root below the script folder.
		if (isDirectory)
			return FileTreeEntryVisibility.Shown;

		if (_bindings.Matcher.FindBinding(path) is not null)
			return FileTreeEntryVisibility.Shown;

		return ShowAllFiles ? FileTreeEntryVisibility.Dimmed : FileTreeEntryVisibility.Hidden;
	}

	private async Task PasteAsync(FileClipboardService clipboard)
	{
		FileOperationResult? result = await clipboard.PasteAsync(SelectedPath, CancellationToken.None).ConfigureAwait(true);

		if (result is null)
			return;

		if (!await _operations.ReportAsync(result).ConfigureAwait(true))
			return;

		if (result.CreatedPaths.Count > 0)
		{
			_ = await RevealAsync(result.CreatedPaths[0]).ConfigureAwait(true);

			Controller.SelectKeys(result.CreatedPaths);
		}
	}

	// A watcher that failed and was not replaced leaves the tree without live updates; nobody else would know.
	private void HandleFileWatchFailed(object? sender, FileWatchFailedEventArgs e)
	{
		if (e.RestartOutcome is FileWatcherStartOutcome.Started or FileWatcherStartOutcome.AlreadyRunning)
			_logger.LogInformation(e.Error, "The watcher of the File Explorer failed and was replaced.");
		else
			_logger.LogWarning(e.Error, "The watcher of the File Explorer failed and was not replaced ({Outcome}), so changes made outside the studio show after a refresh.", e.RestartOutcome?.ToString() ?? "no restart left");
	}

	private void HandleItemsActivated(object? sender, ItemsActivatedEventArgs<string> e)
		=> _ = OpenAsync(e);

	private void HandleDeleteRequested(object? sender, DeleteRequestedEventArgs<string> e)
		=> _ = DeleteAsync(e.Keys);

	private void HandleClipboardRequested(object? sender, ClipboardRequestedEventArgs<string> e)
		=> _ = RunClipboardAsync(e.Kind);

	private async Task DeleteAsync(IReadOnlyList<string> paths)
	{
		try
		{
			_ = await _operations.DeleteAsync(paths).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The delete from the File Explorer failed.");
		}
	}

	private async Task OpenAsync(ItemsActivatedEventArgs<string> e)
	{
		foreach (string path in e.Keys)
		{
			if (!File.Exists(path))
				continue;

			try
			{
				_ = await _documents.OpenAsync(path).ConfigureAwait(true);
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				_logger.LogWarning(exception, "The file {Path} could not be opened from the File Explorer.", path);
			}
		}
	}

	// The expansion of the tree is part of its state: a change of the rows is saved after a pause.
	private void HandleControllerStateChanged(object? sender, EventArgs e)
	{
		UpdateEmpty();
		ScheduleSave();
	}

	// The empty state shows only after the first read of the folder, so it does not flash while the tree loads.
	private void UpdateEmpty()
		=> IsEmpty = _isLoaded && Controller.RowCount == 0;

	private void ScheduleSave()
	{
		if (_isRestoring || _isDisposed)
			return;

		_saveTimer?.Dispose();
		_saveTimer = _dispatcher.Schedule(s_saveDelay, () => _ = SaveStateAsync());
	}

	private ExplorerState CaptureState()
	{
		List<string> expanded = [];

		foreach (TreeListRow row in Controller.GetRows(0, Controller.RowCount))
		{
			if (row.IsExpanded && row.Key is string key && _state.TryGetKey(key, out string stateKey))
				expanded.Add(stateKey);
		}

		return new ExplorerState(ExplorerState.CurrentVersion, ShowAllFiles, expanded);
	}

	private async Task RestoreAsync()
	{
		try
		{
			ExplorerState? saved = await _state.ReadAsync<ExplorerState>(ExplorerState.FileName).ConfigureAwait(true);

			if (saved is { Version: ExplorerState.CurrentVersion })
			{
				// The mode comes first, so the folders below are read with the right filter.
				ShowAllFiles = saved.ShowAllFiles;

				// Shallow folders first: a folder is opened only after its parent was read.
				foreach (string key in saved.Expanded.OrderBy(static key => key.Count(static c => c == '/')))
				{
					if (_state.TryResolveKey(key, out string path) && Directory.Exists(path) && Contains(path))
						await Controller.ExpandAsync(path).ConfigureAwait(true);
				}
			}
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The state of the File Explorer could not be restored.");
		}
		finally
		{
			_isRestoring = false;
			_isLoaded = true;

			UpdateEmpty();
		}
	}
}
