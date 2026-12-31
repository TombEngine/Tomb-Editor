using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Enumeration;
using System.Threading;

namespace TombIDE.Core;

/// <summary>
/// Lists the files and folders of a folder without throwing for a folder that cannot be read. The detection of a project and the lookups of a project only read, and a folder
/// that the user is not allowed to list, or that goes away while it is read, is a folder with nothing found in it, not an error.
/// </summary>
internal static class FolderReader
{
	// The same as the SearchOption overloads do (hidden and system files are listed), but a folder below that cannot be listed is skipped, where the overloads throw.
	private static readonly EnumerationOptions s_folder = new() { AttributesToSkip = 0, IgnoreInaccessible = true, MatchType = MatchType.Win32 };

	private static readonly EnumerationOptions s_tree = new() { AttributesToSkip = 0, IgnoreInaccessible = true, MatchType = MatchType.Win32, RecurseSubdirectories = true };

	// A junction or a symbolic link leads out of the folder: a caller that removes what it finds does not follow it, nor list it (a link that is skipped is not entered). The reparse-point
	// attribute alone is no test for a link: a placeholder of a cloud-sync provider and a deduplicated file carry it too and are ordinary files, so the probe of the Toolkit decides.
	private static readonly EnumerationOptions s_ownFolder = new() { AttributesToSkip = 0, IgnoreInaccessible = true, MatchType = MatchType.Win32 };

	private static readonly EnumerationOptions s_ownTree = new() { AttributesToSkip = 0, IgnoreInaccessible = true, MatchType = MatchType.Win32, RecurseSubdirectories = true };

	// Used to find out whether the folder itself can be listed: IgnoreInaccessible would hide that, because it also ignores the folder that the listing starts in.
	private static readonly EnumerationOptions s_probe = new() { AttributesToSkip = 0, IgnoreInaccessible = false, MatchType = MatchType.Win32 };

	private static readonly EnumerationOptions s_strictTree = new() { AttributesToSkip = 0, IgnoreInaccessible = false, MatchType = MatchType.Win32, RecurseSubdirectories = true };

	/// <summary>
	/// Lists the files of a folder.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="pattern">The pattern of the file names.</param>
	/// <param name="includeSubfolders">Whether the folders below are listed too.</param>
	/// <param name="files">The full paths of the files; empty when the folder cannot be read.</param>
	/// <returns><see langword="false"/> when the folder does not exist or cannot be read.</returns>
	public static bool TryGetFiles(string folder, string pattern, bool includeSubfolders, out string[] files)
		=> TryList(folder, () => Directory.EnumerateFiles(folder, pattern, includeSubfolders ? s_tree : s_folder), out files);

	/// <summary>
	/// Lists the files of a folder; an empty list when it cannot be read.
	/// </summary>
	public static string[] GetFiles(string folder, string pattern, bool includeSubfolders = false)
	{
		_ = TryGetFiles(folder, pattern, includeSubfolders, out string[] files);

		return files;
	}

	/// <summary>
	/// Lists the files that are in a folder itself: a junction or a symbolic link below it is neither listed nor followed, so a caller that removes what it finds never reaches a folder outside.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="pattern">The pattern of the file names.</param>
	/// <param name="includeSubfolders">Whether the folders below are listed too.</param>
	/// <returns>The full paths of the files; an empty list when the folder cannot be read.</returns>
	public static string[] GetOwnFiles(string folder, string pattern, bool includeSubfolders = false)
	{
		_ = TryList(folder, () => EnumerateOwnFiles(folder, pattern, includeSubfolders ? s_ownTree : s_ownFolder), out string[] files);

		return files;
	}

	/// <summary>
	/// Lists the files of a folder and of the folders below one after another, for a search that must not miss a folder: one that cannot be read throws. A link to a folder is not followed below
	/// the first folder, so the search ends.
	/// </summary>
	/// <param name="folder">The folder, which can be a link itself.</param>
	/// <param name="pattern">The pattern of the file names.</param>
	/// <param name="includeSubfolders">Whether the folders below are listed too.</param>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The full paths of the files.</returns>
	/// <exception cref="IOException">A folder cannot be read.</exception>
	/// <exception cref="UnauthorizedAccessException">The user may not read a folder.</exception>
	public static IEnumerable<string> EnumerateFiles(string folder, string pattern, bool includeSubfolders, CancellationToken cancellationToken)
	{
		string expression = FileSystemName.TranslateWin32Expression(pattern);

		return new FileSystemEnumerable<string>(folder, static (ref FileSystemEntry entry) => entry.ToFullPath(), includeSubfolders ? s_strictTree : s_probe)
		{
			ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory && FileSystemName.MatchesWin32Expression(expression, entry.FileName),
			ShouldRecursePredicate = (ref FileSystemEntry entry) =>
			{
				cancellationToken.ThrowIfCancellationRequested();

				return !FileSystemLinkProbe.IsLink(ref entry);
			}
		};
	}

	private static FileSystemEnumerable<string> EnumerateOwnFiles(string folder, string pattern, EnumerationOptions options)
	{
		// The pattern is translated once, as Directory.EnumerateFiles does for MatchType.Win32, so that *.*, foo.*, a? and *. mean what they mean there.
		string expression = FileSystemName.TranslateWin32Expression(pattern);

		return new(folder, static (ref FileSystemEntry entry) => entry.ToFullPath(), options)
		{
			ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory && !FileSystemLinkProbe.IsLink(ref entry) && FileSystemName.MatchesWin32Expression(expression, entry.FileName),
			ShouldRecursePredicate = static (ref FileSystemEntry entry) => !FileSystemLinkProbe.IsLink(ref entry)
		};
	}

	private static bool TryList(string folder, Func<IEnumerable<string>> list, out string[] files)
	{
		try
		{
			if (!CanList(folder))
			{
				files = [];

				return false;
			}

			files = [.. list()];

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			files = [];

			return false;
		}
	}

	/// <summary>
	/// Lists the folders in a folder.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="folders">The full paths of the folders in it; empty when the folder cannot be read.</param>
	/// <returns><see langword="false"/> when the folder does not exist or cannot be read.</returns>
	public static bool TryGetFolders(string folder, out string[] folders)
	{
		try
		{
			if (!CanList(folder))
			{
				folders = [];

				return false;
			}

			folders = [.. Directory.EnumerateDirectories(folder, "*", s_folder)];

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			folders = [];

			return false;
		}
	}

	/// <summary>
	/// Lists the folders in a folder; an empty list when it cannot be read.
	/// </summary>
	public static string[] GetFolders(string folder)
	{
		_ = TryGetFolders(folder, out string[] folders);

		return folders;
	}

	private static bool CanList(string folder)
	{
		try
		{
			using IEnumerator<string> entries = Directory.EnumerateFileSystemEntries(folder, "*", s_probe).GetEnumerator();

			_ = entries.MoveNext();

			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
