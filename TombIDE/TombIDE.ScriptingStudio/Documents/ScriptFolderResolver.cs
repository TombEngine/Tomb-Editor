using Nickelony.Toolkit.LocalPaths;
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Resolves paths against one script folder, as <see cref="ScriptFolderPaths"/> does, and reads the final path of the folder once for all of them.
/// </summary>
/// <remarks>
/// A caller that maps many paths in one go (the problems of a build, the lines of its output) makes one resolver for the go, so the folder is not looked up on the disk again for each file.
/// The answers are the ones of <see cref="ScriptFolderPaths"/>; the resolver holds what the disk said about the folder when it was first needed, so it is made for one operation and not kept.
/// It is not thread-safe.
/// </remarks>
internal sealed class ScriptFolderResolver
{
	private readonly bool _isBlank;
	private readonly string? _folder;
	private string? _finalFolder;
	private bool _isFinalFolderRead;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptFolderResolver"/> class.
	/// </summary>
	/// <param name="scriptFolder">The script folder, as the workspace spells it.</param>
	public ScriptFolderResolver(string scriptFolder)
	{
		_isBlank = string.IsNullOrWhiteSpace(scriptFolder);

		try
		{
			_folder = Path.GetFullPath(scriptFolder);
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			_folder = null;
		}
	}

	/// <summary>
	/// Resolves a path against the script folder.
	/// </summary>
	/// <param name="path">The path, which need not exist.</param>
	/// <param name="openPath">
	/// The path to open when the outcome is <see cref="ScriptPathOutcome.Inside"/>: the final file below the folder as the workspace spells it; otherwise <see langword="null"/>.
	/// </param>
	/// <returns>Where the path leads.</returns>
	public ScriptPathOutcome Resolve(string path, out string? openPath)
	{
		openPath = null;

		string fullPath;

		try
		{
			fullPath = Path.GetFullPath(path);
		}
		catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return ScriptPathOutcome.NotAPath;
		}

		if (_folder is not { } folder)
			return ScriptPathOutcome.NotAPath;

		// The gate of the library never opens a path that is spelled on another volume, server or share than the folder; the answer is taken from the final paths below.
		if (!LocalPath.IsFolderOrDescendantThroughLinks(fullPath, folder, LocalPathComparisonPolicy.CaseInsensitive))
			return ScriptPathOutcome.Outside;

		if (GetFinalFolder(folder) is not { } finalFolder || !LocalPath.TryGetFinalPath(fullPath, out string? finalPath))
			return ScriptPathOutcome.Outside;

		if (!LocalPath.TryGetRelativePath(finalPath, finalFolder, LocalPathComparisonPolicy.CaseInsensitive, out string? relative))
			return ScriptPathOutcome.Outside;

		openPath = relative.Length == 0 ? folder : Path.Combine(folder, relative);

		return ScriptPathOutcome.Inside;
	}

	/// <summary>
	/// Resolves a path against the script folder, as <see cref="Resolve"/> does.
	/// </summary>
	/// <param name="path">The path, which need not exist.</param>
	/// <param name="openPath">The path to open when the method returns <see langword="true"/>; otherwise <see langword="null"/>.</param>
	/// <returns><see langword="true"/> when the path leads to the folder or below it.</returns>
	public bool TryResolve(string path, [NotNullWhen(true)] out string? openPath)
		=> Resolve(path, out openPath) == ScriptPathOutcome.Inside;

	/// <summary>
	/// Gives the spelling that the session knows a path by: the workspace spelling for a file below the script folder, and the path as it is for any other.
	/// </summary>
	/// <param name="path">The path, which need not exist.</param>
	/// <returns>The path to key a tab by. A path that leads outside the folder, or cannot be resolved, is the user's own and keeps its spelling.</returns>
	public string InWorkspaceSpelling(string path)
		=> !_isBlank && !string.IsNullOrWhiteSpace(path) && TryResolve(path, out string? openPath) ? openPath : path;

	private string? GetFinalFolder(string folder)
	{
		if (!_isFinalFolderRead)
		{
			_finalFolder = LocalPath.TryGetFinalPath(folder, out string? finalFolder) ? finalFolder : null;
			_isFinalFolderRead = true;
		}

		return _finalFolder;
	}
}
