using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The <c>.prj2</c> files of a level folder: which of them are backups of the level editor, and which are the files of the level.
/// </summary>
public static class Prj2Files
{
	/// <summary>The extension of a Tomb Editor project, with the dot.</summary>
	public const string Extension = ".prj2";

	private const string BackupSuffix = ".backup";

	/// <summary>
	/// Tells whether a <c>.prj2</c> file is a backup: the level editor names its backups <c>&lt;name&gt;.backup.prj2</c> (with the date before or after the name), and the files that
	/// older editors and users made have a date at the start or at the end of the name (<c>dd-mm-yy</c>, <c>dd-mm-yyyy</c>, <c>yyyy-mm-dd</c>).
	/// </summary>
	/// <param name="filePath">The path or the name of the file.</param>
	/// <returns><see langword="true"/> for a backup.</returns>
	public static bool IsBackup(string filePath)
	{
		string name = Path.GetFileNameWithoutExtension(filePath);

		if (name.EndsWith(BackupSuffix, StringComparison.OrdinalIgnoreCase))
			return true;

		// A date is read the same on every computer: the names of backups do not follow the language of the user.
		return HasDate(name, 7) || HasDate(name, 9);
	}

	/// <summary>
	/// Lists the <c>.prj2</c> files of a folder that are not backups.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="includeSubfolders">Whether the folders below are listed too.</param>
	/// <returns>The full paths; an empty list when the folder is not there or cannot be read.</returns>
	public static IReadOnlyList<string> ListLevelFiles(string folder, bool includeSubfolders = false)
		=> [.. FolderReader.GetFiles(folder, "*" + Extension, includeSubfolders).Where(static file => !IsBackup(file)).Order(StringComparer.OrdinalIgnoreCase)];

	/// <summary>
	/// Lists all the <c>.prj2</c> files of a folder, the backups too.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <returns>The full paths; an empty list when the folder is not there or cannot be read.</returns>
	public static IReadOnlyList<string> ListAll(string folder)
		=> [.. FolderReader.GetFiles(folder, "*" + Extension).Order(StringComparer.OrdinalIgnoreCase)];

	/// <summary>
	/// Lists all the <c>.prj2</c> files of a folder one after another, for a search that must not miss one: a folder that cannot be read throws.
	/// </summary>
	/// <param name="folder">The folder, which is there.</param>
	/// <param name="includeSubfolders">Whether the folders below are listed too. A link below the folder is not followed.</param>
	/// <param name="cancellationToken">A token that cancels the listing.</param>
	/// <returns>The full paths, in no order.</returns>
	/// <exception cref="IOException">A folder cannot be read.</exception>
	/// <exception cref="UnauthorizedAccessException">The user may not read a folder.</exception>
	public static IEnumerable<string> EnumerateAll(string folder, bool includeSubfolders, CancellationToken cancellationToken = default)
		=> FolderReader.EnumerateFiles(folder, "*" + Extension, includeSubfolders, cancellationToken);

	private static bool HasDate(string name, int length)
		=> name.Length >= length && (IsDate(name[..length]) || IsDate(name[^length..]));

	private static bool IsDate(string text)
		=> DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}
