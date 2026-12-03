using Nickelony.Toolkit.ArchiveExtraction;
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
	/// <exception cref="InvalidDataException">An entry would be written outside of the project folder, or the package has nothing for a folder that the update deletes first.</exception>
	public static UpdateWorkset Create(
		string root,
		IReadOnlyList<UpdatePath> paths,
		IEnumerable<ZipArchiveEntry> packageEntries,
		IEnumerable<ZipArchiveEntry> replacingEntries,
		IEnumerable<ZipArchiveEntry> missingEntries)
	{
		ZipArchiveEntry[] package = [.. packageEntries];
		var overwritten = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var folderEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (ZipArchiveEntry entry in package.Where(entry => paths.Any(path => path.Matches(entry.FullName))).Concat(replacingEntries))
		{
			string target = ConfinedPathResolver.Resolve(root, entry.FullName);

			if (IsDirectory(entry))
				folderEntries.Add(Path.TrimEndingDirectorySeparator(target));
			else
				overwritten.Add(target);
		}

		foreach (ZipArchiveEntry entry in missingEntries)
		{
			string target = ConfinedPathResolver.Resolve(root, entry.FullName);

			if (IsDirectory(entry))
				folderEntries.Add(Path.TrimEndingDirectorySeparator(target));
			else
				added.Add(target);
		}

		string[] deleteFolders = [.. FoldersDeletedFirst(root, paths, package)];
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

		return new(root, deleteFolders, [.. backup.Order(StringComparer.OrdinalIgnoreCase)], created, CollectNewFolders(root, created, folderEntries));
	}

	// A folder that is deleted first must get its files back from the package: a package that has nothing for it (a folder that a release renamed, an incomplete local package) would
	// leave the engine without it, so it is refused before anything is written.
	private static IEnumerable<string> FoldersDeletedFirst(string root, IReadOnlyList<UpdatePath> paths, ZipArchiveEntry[] package)
	{
		foreach (UpdatePath path in paths)
		{
			if (path.DeleteFirst is null)
				continue;

			string folder = Path.GetFullPath(Path.Combine(root, ProjectFolderNames.Engine, path.DeleteFirst));

			if (!Directory.Exists(folder))
				continue;

			if (!package.Any(entry => !IsDirectory(entry) && path.Matches(entry.FullName)))
				throw new InvalidDataException("The package has no file for " + path.Listed + ", and the update deletes the folder " + path.DeleteFirst + " first.");

			yield return folder;
		}
	}

	private static bool IsDirectory(ZipArchiveEntry entry)
		=> entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\');

	// The folders that the update makes: the ones that the new files need and the folder entries of the archives, with every parent that is not there yet.
	private static string[] CollectNewFolders(string root, IEnumerable<string> createdFiles, IEnumerable<string> folderEntries)
	{
		var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		string rootFull = FolderPaths.Normalize(root);

		foreach (string? start in createdFiles.Select(Path.GetDirectoryName).Concat(folderEntries))
		{
			for (string? folder = start; folder is not null && !Directory.Exists(folder) && folder.Length > rootFull.Length; folder = Path.GetDirectoryName(folder))
				folders.Add(folder);
		}

		return [.. folders.OrderByDescending(static folder => folder.Length)];
	}
}
