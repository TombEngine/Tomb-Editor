using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.FileEnumeration;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Files;
using System;
using System.IO;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.State;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The File Explorer of the script folder (plan T29, D4, phase 7): a tree of the files and folders that the language bindings of the engine own.
/// </summary>
/// <remarks>
/// <para>
/// The tree is a <see cref="TreeListController{TItem, TKey}"/> over a <see cref="FileTreeSource"/> of the script folder. Show All Files off lists only the files
/// that a binding of the workspace owns (and the folders that hold them); on, every file below the script root is listed, and the ones no binding owns are
/// dimmed and open as plain text. The project state folder (<c>.tide</c>) is never listed in either mode, which is the one shared exclusion of T46. A
/// folder that was read once follows the disk (the watcher). Opening a file (Enter, a double-click) goes through the document session. File operations
/// (new, rename, delete, drag and drop) are the next items of the Explorer.
/// </para>
/// </remarks>
internal sealed partial class ExplorerViewModel : ObservableObject, IDisposable
{
	private readonly LanguageBindingRegistry _bindings;
	private readonly DocumentSession _documents;
	private readonly ILogger _logger;

	private bool _isDisposed;

	[ObservableProperty]
	private bool _showAllFiles;

	/// <summary>
	/// Initializes a new instance of the <see cref="ExplorerViewModel"/> class.
	/// </summary>
	/// <param name="workspace">The workspace, whose script folder is the root of the tree.</param>
	/// <param name="bindings">The language bindings, which decide what is listed.</param>
	/// <param name="documents">The documents, which open a file that is activated.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger.</param>
	public ExplorerViewModel(ScriptWorkspace workspace, LanguageBindingRegistry bindings, DocumentSession documents, IUiDispatcher dispatcher, ILogger<ExplorerViewModel> logger)
	{
		_bindings = bindings;
		_documents = documents;
		_logger = logger;

		RootPath = Path.GetFullPath(workspace.ScriptFolder);

		Source = new FileTreeSource(RootPath, LocalFileTreeFileSystem.Instance, new FileTreeSourceOptions { EntryFilter = new FileTreeEntryFilter(Decide) });

		Controller = new TreeListController<FileTreeItem, string>(
			Source,
			new TreeListControllerHooks<FileTreeItem> { DescribeItem = static item => item.Describe() },
			dispatcher: dispatcher,
			reportFault: exception => logger.LogWarning(exception, "The File Explorer contained a fault."));

		Controller.ItemsActivated += HandleItemsActivated;

		// The watcher is optional: a folder that cannot be watched is read again by Refresh.
		_ = Source.StartWatching();
	}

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
	/// Reads the folders again.
	/// </summary>
	[RelayCommand]
	public void Refresh()
		=> Source.Refresh();

	/// <summary>
	/// Collapses every open folder.
	/// </summary>
	[RelayCommand]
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

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		Controller.ItemsActivated -= HandleItemsActivated;
		Controller.Dispose();
	}

	partial void OnShowAllFilesChanged(bool value)
		=> Source.Refresh();

	private FileTreeEntryVisibility Decide(FileTreeEntry entry, string relativePath)
		=> GetVisibility(entry.FilePath, entry.IsDirectory);

	private FileTreeEntryVisibility GetVisibility(string path, bool isDirectory)
	{
		string relative = Path.GetRelativePath(RootPath, path);

		// The state folder of the project is never listed, even when the script folder is the project folder (T46).
		if (ProjectStateFolder.IsExcludedRelativePath(relative))
			return FileTreeEntryVisibility.Hidden;

		// A folder is listed so the files below it can be found; the engine may bind a root below the script folder.
		if (isDirectory)
			return FileTreeEntryVisibility.Shown;

		if (_bindings.Matcher.FindBinding(path) is not null)
			return FileTreeEntryVisibility.Shown;

		return ShowAllFiles ? FileTreeEntryVisibility.Dimmed : FileTreeEntryVisibility.Hidden;
	}

	private void HandleItemsActivated(object? sender, ItemsActivatedEventArgs<string> e)
		=> _ = OpenAsync(e);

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
}
