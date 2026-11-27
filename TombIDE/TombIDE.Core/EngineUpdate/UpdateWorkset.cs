using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// What one update touches, worked out before anything is written: the folders that are deleted first, the files that exist and are going to be replaced or deleted (they are backed up),
/// the files that do not exist and are going to be created (they are removed again when the update is undone), and the folders that do not exist and are going to be made.
/// </summary>
internal sealed class UpdateWorkset
{
	private UpdateWorkset(string root, IReadOnlyList<string> deleteFolders, IReadOnlyList<string> backupFiles, IReadOnlyList<string> createdFiles, IReadOnlyList<string> createdFolders)
	{
		Root = root;
		DeleteFolders = deleteFolders;
		BackupFiles = backupFiles;
		CreatedFiles = createdFiles;
		CreatedFolders = createdFolders;
	}

	/// <summary>The project folder: the entries of the packages are relative to it.</summary>
	public string Root { get; }

	/// <summary>The folders that are deleted before the new files are extracted.</summary>
	public IReadOnlyList<string> DeleteFolders { get; }

	/// <summary>The files that exist now and that the update replaces or deletes.</summary>
	public IReadOnlyList<string> BackupFiles { get; }

	/// <summary>The files that do not exist now and that the update creates.</summary>
	public IReadOnlyList<string> CreatedFiles { get; }

	/// <summary>The folders that do not exist now and that the update makes, the deepest first.</summary>
	public IReadOnlyList<string> CreatedFolders { get; }

	/// <summary>
	/// Works out what an update touches.
	/// </summary>
	/// <param name="root">The project folder.</param>
	/// <param name="paths">The paths that the update replaces (already filtered by the versions).</param>
	/// <param name="packageEntries">The entries of the package.</param>
	/// <param name="replacingEntries">The entries of the archives that are extracted whole and replace what is there.</param>
	/// <param name="missingEntries">The entries of the archives that only add what is missing.</param>
	/// <returns>The workset.</returns>
	/// <exception cref="InvalidDataException">An entry would be written outside of the project folder.</exception>
	public static UpdateWorkset Create(
		string root,
		IReadOnlyList<UpdatePath> paths,
		IEnumerable<ZipArchiveEntry> packageEntries,
		IEnumerable<ZipArchiveEntry> replacingEntries,
		IEnumerable<ZipArchiveEntry> missingEntries)
	{
		string[] deleteFolders =
		[
			.. paths.Where(static path => path.DeleteFirst is not null)
				.Select(path => Path.GetFullPath(Path.Combine(root, ProjectFolderNames.Engine, path.DeleteFirst ?? string.Empty)))
				.Where(Directory.Exists)
		];

		var overwritten = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (ZipArchiveEntry entry in packageEntries.Where(entry => paths.Any(path => path.Matches(entry.FullName))).Concat(replacingEntries))
		{
			if (!IsDirectory(entry))
				overwritten.Add(ConfinedPath.Resolve(root, entry.FullName));
		}

		foreach (ZipArchiveEntry entry in missingEntries)
		{
			if (!IsDirectory(entry))
				added.Add(ConfinedPath.Resolve(root, entry.FullName));
		}

		var backup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (string folder in deleteFolders)
		{
			foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
				backup.Add(Path.GetFullPath(file));
		}

		foreach (string file in overwritten.Where(File.Exists))
			backup.Add(file);

		// A file that exists now is either in the backup (it is replaced or deleted) or left alone (an added file that is there already); only the files that are not there are created.
		string[] created = [.. overwritten.Concat(added).Where(static file => !File.Exists(file)).Order(StringComparer.OrdinalIgnoreCase)];

		return new(root, deleteFolders, [.. backup.Order(StringComparer.OrdinalIgnoreCase)], created, CollectNewFolders(root, created));
	}

	private static bool IsDirectory(ZipArchiveEntry entry)
		=> entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');

	private static string[] CollectNewFolders(string root, IEnumerable<string> createdFiles)
	{
		var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string rootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

		foreach (string file in createdFiles)
		{
			for (string? folder = Path.GetDirectoryName(file); folder is not null && !Directory.Exists(folder) && folder.Length > rootFull.Length; folder = Path.GetDirectoryName(folder))
				folders.Add(folder);
		}

		return [.. folders.OrderByDescending(static folder => folder.Length)];
	}
}
