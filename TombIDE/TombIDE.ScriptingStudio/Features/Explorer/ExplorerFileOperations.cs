using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Documents.Views.FileOperations;
using Nickelony.CodeKit.Editor.Bookmarks;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombIDE.ScriptingStudio.Localization;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// The file operations of the File Explorer: create, rename, move, copy and delete of files and folders, undone through the
/// history of the service, with the open documents following every step.
/// </summary>
/// <remarks>
/// <para>
/// The service runs on the <see cref="DocumentWritableFileTreeFileSystem"/> of the session, so a file that a tab shows is renamed, moved or deleted through
/// the document store: its views and its places in the history follow, and a document with unsaved text cannot be deleted
/// (<see cref="DocumentFileOperationParticipant"/>). Under it lies the disk of the explorer, whose delete goes to the recycle bin
/// (<see cref="RecycleBinFileTreeFileSystem"/>). The hooks carry the bookmarks of a renamed file along and clear them for a deleted one, close the tabs of a
/// deleted file, and open a file the user just created. Everything the service reports comes back on a pool thread and is posted to the UI thread here.
/// </para>
/// <para>
/// A language switch rebuilds the service and loses its undo history (the library takes its texts at construction); the studio ships English only.
/// </para>
/// </remarks>
internal sealed class ExplorerFileOperations
{
	private readonly DocumentSession _documents;
	private readonly NewFileService _newFiles;
	private readonly IBookmarkStore _bookmarks;
	private readonly IUiDispatcher _dispatcher;
	private readonly ExplorerPrompts _prompts;
	private readonly IRecycleBin _recycleBin;
	private readonly ILogger _logger;
	private readonly string[] _requiredFiles;
	private readonly HashSet<string> _requiredFileSet;

	// The files of a folder are listed before the delete moves them away, because their bookmark entries go with them.
	private readonly ConcurrentDictionary<string, string[]> _removing = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// Initializes a new instance of the <see cref="ExplorerFileOperations"/> class.
	/// </summary>
	/// <param name="documents">The documents that follow every operation.</param>
	/// <param name="newFiles">Writes the header into a file that is created here, as File > New File does.</param>
	/// <param name="bookmarks">The bookmarks that follow a rename.</param>
	/// <param name="strings">The texts of the library records.</param>
	/// <param name="prompts">The questions.</param>
	/// <param name="recycleBin">Takes the deleted items.</param>
	/// <param name="bindings">The language bindings, which know the required files.</param>
	/// <param name="dispatcher">The UI dispatcher.</param>
	/// <param name="logger">The logger.</param>
	public ExplorerFileOperations(
		DocumentSession documents,
		NewFileService newFiles,
		IBookmarkStore bookmarks,
		ControlStrings strings,
		ExplorerPrompts prompts,
		IRecycleBin recycleBin,
		LanguageBindingRegistry bindings,
		IUiDispatcher dispatcher,
		ILogger<ExplorerFileOperations> logger)
	{
		_documents = documents;
		_newFiles = newFiles;
		_bookmarks = bookmarks;
		_dispatcher = dispatcher;
		_prompts = prompts;
		_recycleBin = recycleBin;
		_logger = logger;

		string scriptFolder = Path.GetFullPath(bindings.Workspace.ScriptFolder);

		_requiredFiles = [.. bindings.Workspace.Profile.RequiredFiles.Select(file => Path.GetFullPath(Path.Combine(scriptFolder, file)))];
		_requiredFileSet = new HashSet<string>(_requiredFiles, StringComparer.OrdinalIgnoreCase);

		FileOperationMessages messages = strings.Fill(FileOperationMessages.Default);
		DocumentFileOperationMessages documentMessages = strings.Fill(DocumentFileOperationMessages.Default);

		var disk = new HeaderAwareFileTreeFileSystem(
			new DocumentWritableFileTreeFileSystem(
				documents.Coordinator,
				new RecycleBinFileTreeFileSystem(new LocalWritableFileTreeFileSystem(messages), recycleBin),
				documentMessages),
			newFiles);

		var participant = new DocumentFileOperationParticipant(
			documents.Coordinator,
			new DocumentFileOperationHooks
			{
				Created = (step, _) => new ValueTask(HandleCreatedAsync(step)),
				Moved = (step, _) => new ValueTask(HandleMovedAsync(step)),
				Deleting = (step, _) => ListFilesBeforeDelete(step.TargetPath),
				DeleteFailed = (step, _, _) => Forget(step.TargetPath),
				Deleted = (step, _) => new ValueTask(HandleDeletedAsync(step))
			},
			documentMessages);

		FileSystem = disk;
		Messages = messages;

		Service = new FileOperationService(
			disk,
			FileNamePolicy.Windows,
			[participant],
			new ExplorerConflictResolver(prompts),
			messages: messages);
	}

	/// <summary>
	/// Gets the service that creates, renames, moves, copies and deletes the items, and holds their undo history.
	/// </summary>
	public FileOperationService Service { get; }

	/// <summary>
	/// Gets the disk the service works on, which the tree reads too.
	/// </summary>
	public IWritableFileTreeFileSystem FileSystem { get; }

	/// <summary>
	/// Gets the texts of the file operations.
	/// </summary>
	public FileOperationMessages Messages { get; }

	/// <summary>
	/// Tells whether a file is one that the engine needs; one set lookup, because the tree asks it for every row each time the filter changes.
	/// </summary>
	/// <param name="fullPath">The full path of a file.</param>
	/// <returns><see langword="true"/> when the engine needs the file.</returns>
	public bool IsRequiredFile(string fullPath)
		=> _requiredFileSet.Contains(fullPath);

	/// <summary>
	/// Names the files that the engine needs among a selection (a file, or a folder that holds one).
	/// </summary>
	/// <param name="paths">The files and folders.</param>
	/// <returns>The names of the required files, without duplicates.</returns>
	public IReadOnlyList<string> FindRequiredFiles(IEnumerable<string> paths)
	{
		List<string> found = [];

		foreach (string path in paths)
		{
			string full = Path.GetFullPath(path);

			foreach (string required in _requiredFiles)
			{
				if (IsSameOrBelow(required, full) && !found.Contains(Path.GetFileName(required), StringComparer.OrdinalIgnoreCase))
					found.Add(Path.GetFileName(required));
			}
		}

		return found;
	}

	/// <summary>
	/// Moves files and folders to the recycle bin after the user agreed, with a warning for a file the engine needs. When the drive of one of them has no recycle bin, the user is told and nothing is deleted.
	/// </summary>
	/// <param name="paths">The items to delete.</param>
	/// <param name="cancellationToken">A token that cancels the delete.</param>
	/// <returns><see langword="true"/> when the items were deleted; <see langword="false"/> when the user declined or it was not possible (the reason was shown).</returns>
	public async Task<bool> DeleteAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> roots = RootsOf(paths);

		if (roots.Count == 0)
			return false;

		if (roots.Where(path => !CanRecycle(path)).ToArray() is { Length: > 0 } withoutBin)
		{
			await _prompts.ShowNoRecycleBinAsync(withoutBin, cancellationToken).ConfigureAwait(true);

			return false;
		}

		if (!await ConfirmDeleteAsync(roots, cancellationToken).ConfigureAwait(true))
			return false;

		FileOperationResult result = await Service.DeleteAsync(roots, cancellationToken).ConfigureAwait(true);

		return await ReportAsync(result, cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Asks whether to delete files and folders, with a warning for those that the engine needs.
	/// </summary>
	/// <param name="paths">The items, none of them in another one.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the user agreed.</returns>
	public Task<bool> ConfirmDeleteAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken)
		=> _prompts.ConfirmDeleteAsync(paths, FindRequiredFiles(paths), cancellationToken);

	/// <summary>
	/// Determines whether a deleted item goes to the recycle bin, so the user can bring it back.
	/// </summary>
	/// <param name="path">The full path of a file or folder.</param>
	/// <returns><see langword="false"/> on a drive that has no bin, where nothing is deleted.</returns>
	public bool CanRecycle(string path)
		=> _recycleBin.CanRecycle(path);

	/// <summary>
	/// Sends one item to the recycle bin without a question and without a message, for a caller whose request was approved before (an agent): the caller has checked <see cref="CanRecycle"/> and
	/// <see cref="FindRequiredFiles"/>, and reports the result itself. Its tabs and bookmarks go as in <see cref="DeleteAsync"/>.
	/// </summary>
	/// <param name="path">The full path of the item.</param>
	/// <param name="cancellationToken">A token that cancels the delete.</param>
	/// <returns>The result of the operation.</returns>
	public Task<FileOperationResult> RecycleAsync(string path, CancellationToken cancellationToken)
		=> Service.DeleteAsync([path], cancellationToken);

	/// <summary>
	/// Asks before a file the engine needs is renamed.
	/// </summary>
	/// <param name="path">The item.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the rename may go ahead.</returns>
	public async Task<bool> ConfirmRenameAsync(string path, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> required = FindRequiredFiles([path]);

		return required.Count == 0 || await _prompts.ConfirmRequiredChangeAsync(required, isMove: false, cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Asks before files the engine needs are moved out of their place.
	/// </summary>
	/// <param name="paths">The items that are moved.</param>
	/// <param name="cancellationToken">A token that cancels the question.</param>
	/// <returns><see langword="true"/> when the move may go ahead.</returns>
	public async Task<bool> ConfirmMoveAsync(IReadOnlyList<string> paths, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> required = FindRequiredFiles(paths);

		return required.Count == 0 || await _prompts.ConfirmRequiredChangeAsync(required, isMove: true, cancellationToken).ConfigureAwait(true);
	}

	/// <summary>
	/// Shows the reason of an operation that did not complete.
	/// </summary>
	/// <param name="result">The result of the operation.</param>
	/// <param name="cancellationToken">A token that cancels the message.</param>
	/// <returns><see langword="true"/> when the operation completed.</returns>
	public async Task<bool> ReportAsync(FileOperationResult result, CancellationToken cancellationToken = default)
	{
		if (result.Outcome == FileOperationOutcome.Completed)
			return true;

		// A user who cancelled a question knows it.
		if (result.Outcome != FileOperationOutcome.Canceled)
			await _prompts.ShowFailureAsync(result.Message ?? Messages.OperationIncomplete, cancellationToken).ConfigureAwait(true);

		return false;
	}

	/// <summary>
	/// Shows a message about an operation that could not be done (an undo that was refused).
	/// </summary>
	/// <param name="message">The text.</param>
	/// <returns>A task that completes when the message was closed.</returns>
	public Task ShowMessageAsync(string message)
		=> _prompts.ShowFailureAsync(message, CancellationToken.None);

	private static IReadOnlyList<string> RootsOf(IReadOnlyList<string> paths)
	{
		string[] full = [.. paths.Select(static path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))).Distinct(StringComparer.OrdinalIgnoreCase)];

		return [.. full.Where(path => !full.Any(other => !string.Equals(other, path, StringComparison.OrdinalIgnoreCase) && IsSameOrBelow(path, other)))];
	}

	private static bool IsSameOrBelow(string path, string folderOrFile)
	{
		if (!LocalPath.TryNormalize(path, out string normalizedPath) || !LocalPath.TryNormalize(folderOrFile, out string normalizedFolder))
			return string.Equals(path, folderOrFile, StringComparison.OrdinalIgnoreCase);

		return LocalPath.IsFolderOrDescendant(normalizedPath, normalizedFolder, LocalPathComparisonPolicy.CaseInsensitive);
	}

	// A new file opens in a tab, a new folder does not (VS Code does the same).
	private async Task HandleCreatedAsync(FileOperationStep step)
	{
		if (step.Kind != FileOperationStepKind.CreateFile)
			return;

		// A file made here starts with the header comment of a file made by File > New File.
		_ = _newFiles.TryWriteHeader(step.TargetPath);

		await _dispatcher.InvokeAsync(() => _ = OpenQuietlyAsync(step.TargetPath)).ConfigureAwait(false);
	}

	private async Task OpenQuietlyAsync(string path)
	{
		try
		{
			_ = await _documents.OpenAsync(path).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			_logger.LogWarning(exception, "The new file {Path} could not be opened after it was created.", path);
		}
	}

	// The bookmarks of a renamed or moved file follow it; a folder carries the bookmarks of the files it holds now.
	private Task HandleMovedAsync(FileOperationStep step)
	{
		if (step is not { Overwrite: false, SourcePath: { } source })
			return Task.CompletedTask;

		string destination = step.TargetPath;

		if (!Directory.Exists(destination))
		{
			if (!_bookmarks.TryRename(DocumentUri.FromLocalPath(source), DocumentUri.FromLocalPath(destination)))
				_logger.LogWarning("The bookmarks of {Source} did not follow the file to {Destination} and stay behind.", source, destination);

			return Task.CompletedTask;
		}

		// The store moves the entries below a folder in one update; a store that has no folder form says false, and the files are moved one by one.
		if (_bookmarks.TryRenameFolder(DocumentUri.FromLocalPath(source), DocumentUri.FromLocalPath(destination)))
			return Task.CompletedTask;

		int stayed = 0;

		foreach (string file in Directory.EnumerateFiles(destination, "*", SearchOption.AllDirectories))
		{
			string old = Path.Combine(source, Path.GetRelativePath(destination, file));

			if (!_bookmarks.TryRename(DocumentUri.FromLocalPath(old), DocumentUri.FromLocalPath(file)))
				stayed++;
		}

		if (stayed > 0)
			_logger.LogWarning("The bookmarks of {Count} file(s) of {Source} did not follow the folder to {Destination} and stay behind.", stayed, source, destination);

		return Task.CompletedTask;
	}

	// A deleted file takes its tabs and its bookmarks with it (a file that later takes its name must not inherit them).
	private async Task HandleDeletedAsync(FileOperationStep step)
	{
		string path = step.TargetPath;

		await _dispatcher.InvokeAsync(() => CloseTabsOf(path)).ConfigureAwait(false);

		if (_removing.TryRemove(path, out string[]? files))
		{
			// A folder goes in one update of the store; the files that were listed before the delete are the fallback of a store that has no folder form.
			bool isFile = files is [var only] && string.Equals(only, path, StringComparison.OrdinalIgnoreCase);

			if (!isFile && _bookmarks.TryRemoveFolder(DocumentUri.FromLocalPath(path)))
				return;

			int stayed = files.Count(file => !_bookmarks.TrySave(DocumentUri.FromLocalPath(file), []));

			if (stayed > 0)
				_logger.LogWarning("The bookmarks of {Count} deleted file(s) below {Path} could not be cleared and stay in the project state.", stayed, path);
		}
	}

	private ValueTask ListFilesBeforeDelete(string path)
	{
		_removing[path] = Directory.Exists(path) ? [.. Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)] : [path];

		return ValueTask.CompletedTask;
	}

	private ValueTask Forget(string path)
	{
		_ = _removing.TryRemove(path, out _);

		return ValueTask.CompletedTask;
	}

	private void CloseTabsOf(string path)
	{
		string folder = path.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

		foreach (var tab in _documents.Layout.Groups.SelectMany(static group => group.Tabs).ToList())
		{
			if (tab.DocumentUri.LocalPath is not { } local)
				continue;

			if (string.Equals(local, path, StringComparison.OrdinalIgnoreCase) || local.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
			{
				_documents.Layout.Remove(tab);
			}
		}
	}
}
