using Nickelony.Toolkit.ArchiveExtraction;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.FileOperations;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.IO.Enumeration;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Extraction;
using TombIDE.Core.ProjectSetup;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// Installs the files of a plugin into the plugins folder: from a zip file (the extraction is confined to the plugin folder) or from a folder. The files are staged in a folder of their
/// own first, so that a source that is not a plugin, a zip file with an unsafe entry, and a canceled install change nothing in the project.
/// </summary>
internal sealed class PluginInstaller
{
	// A copy reads hidden and system files too, and a folder that cannot be read fails the copy instead of being left out silently. A folder below that is a junction or a symbolic link is not
	// entered: it leads out of the plugin (to another folder of the disk, or back to a folder above it, which would copy without end). The link probe of the Toolkit tells a link from a
	// placeholder of a cloud-sync provider, which carries the reparse-point attribute too and is an ordinary folder.
	private static readonly EnumerationOptions s_files = new() { AttributesToSkip = 0, IgnoreInaccessible = false };

	private readonly IArchiveExtractor _extractor;

	public PluginInstaller(IArchiveExtractor extractor)
		=> _extractor = extractor;

	/// <summary>
	/// Finds the library of the plugin that a source has.
	/// </summary>
	/// <param name="source">The zip file or the folder.</param>
	/// <param name="layout">The files of a plugin.</param>
	/// <returns>The file name of the library.</returns>
	/// <exception cref="PluginException">The source is not a plugin.</exception>
	public static string FindLibrary(PluginSource source, PluginLayout layout)
	{
		if (source.Kind != PluginSourceKind.Archive)
			return FindFolderLibrary(source.Path, layout);

		using ZipArchive archive = OpenArchive(source.Path);

		return FindArchiveLibrary(archive, source.Path, layout).Name;
	}

	/// <summary>
	/// Reads a source and puts the files of its plugin into a new staging folder.
	/// </summary>
	/// <param name="source">The zip file or the folder.</param>
	/// <param name="layout">The files of a plugin.</param>
	/// <param name="stagingFolder">The folder to stage the files in. It must not exist.</param>
	/// <param name="progress">Receives the fraction of the copy, from 0 to 1.</param>
	/// <param name="cancellationToken">A token that stops the copy.</param>
	/// <returns>The file name of the library of the plugin.</returns>
	/// <exception cref="PluginException">The source is not a plugin.</exception>
	public async Task<string> StageAsync(PluginSource source, PluginLayout layout, string stagingFolder, IProgress<double>? progress, CancellationToken cancellationToken)
		=> source.Kind switch
		{
			PluginSourceKind.Archive => await StageArchiveAsync(source.Path, layout, stagingFolder, progress, cancellationToken).ConfigureAwait(false),
			_ => await Task.Run(() => StageFolder(source.Path, layout, stagingFolder, progress, cancellationToken), cancellationToken).ConfigureAwait(false)
		};

	/// <summary>
	/// Copies the staged files into the folder of the plugin, over the files that are there (installing a plugin again updates it; the files that are only in the folder stay).
	/// </summary>
	/// <param name="stagingFolder">The staged files.</param>
	/// <param name="pluginFolder">The folder of the plugin.</param>
	public static void Merge(string stagingFolder, string pluginFolder)
		=> CopyTree(stagingFolder, pluginFolder, overwrite: true, onFile: null, skipFolder: null, CancellationToken.None);

	private async Task<string> StageArchiveAsync(string archivePath, PluginLayout layout, string stagingFolder, IProgress<double>? progress, CancellationToken cancellationToken)
	{
		ZipArchive archive = OpenArchive(archivePath);

		using (archive)
		{
			ZipArchiveEntry library = FindArchiveLibrary(archive, archivePath, layout);

			// The library may be in a folder of the archive; the plugin is that folder, and what is outside of it is not part of the plugin.
			string subPath = library.FullName[..^library.Name.Length];
			var extraction = progress is null ? null : new ImmediateProgress<ArchiveExtractionProgress>(step => progress.Report((double)step.Processed / Math.Max(step.Total, 1)));

			try
			{
				_ = await _extractor.ExtractAsync(
					archive.Entries.Where(entry => entry.FullName.StartsWith(subPath, StringComparison.OrdinalIgnoreCase)),
					stagingFolder,
					new ArchiveExtractionOptions { PathPrefixToTrim = subPath },
					extraction,
					cancellationToken).ConfigureAwait(false);
			}
			catch (InvalidDataException exception)
			{
				throw new PluginException(PluginProblem.UnsafeArchive, archivePath, "The archive " + Path.GetFileName(archivePath) + " cannot be extracted: " + exception.Message, exception);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && BlockedFileClassifier.IsBlockedByAnotherProgram(exception))
			{
				// The files are staged below the folder for temporary files, which is the folder that a security program is to allow.
				throw new PluginException(PluginProblem.FileBlocked, Path.GetDirectoryName(stagingFolder) ?? stagingFolder, "A file of the plugin was blocked by another program: " + exception.Message, exception);
			}

			return library.Name;
		}
	}

	private static string StageFolder(string folderPath, PluginLayout layout, string stagingFolder, IProgress<double>? progress, CancellationToken cancellationToken)
	{
		string library = FindFolderLibrary(folderPath, layout);
		int total = Math.Max(FolderReader.GetOwnFiles(folderPath, "*", includeSubfolders: true).Length, 1);
		int done = 0;

		// A source folder that holds the staging folder (the temporary folder itself was picked) would copy the staging into itself; that part of the source is not part of the plugin.
		CopyTree(folderPath, stagingFolder, overwrite: false, _ => progress?.Report(Math.Min((double)++done / total, 1.0)), skipFolder: stagingFolder, cancellationToken);

		return library;
	}

	private static ZipArchiveEntry FindArchiveLibrary(ZipArchive archive, string archivePath, PluginLayout layout)
	{
		ZipArchiveEntry[] libraries = [.. ReadEntries(archive, archivePath).Where(entry => entry.Name.Length > 0 && Matches(layout.DllPattern, entry.Name))];

		if (libraries.Length == 0)
			throw new PluginException(PluginProblem.NoLibrary, archivePath, "The archive " + Path.GetFileName(archivePath) + " has no plugin library.");

		if (libraries.Length > 1)
			throw new PluginException(PluginProblem.SeveralLibraries, archivePath, "The archive " + Path.GetFileName(archivePath) + " has more than one plugin library.");

		// The folder of the plugin gets this name without the ending. A name from another system can be a path for Windows, or become the name of another folder there.
		string name = libraries[0].Name;

		if (!IsFileName(name) || !IsFileName(Path.GetFileNameWithoutExtension(name)))
			throw new PluginException(PluginProblem.UnsafeArchive, archivePath, "The library \"" + name + "\" of the archive " + Path.GetFileName(archivePath) + " has a name that Windows does not keep.");

		return libraries[0];
	}

	private static bool IsFileName(string name)
		=> FileNamePolicy.Windows.Validate(name) is not { Severity: FileOperationSeverity.Error };

	private static string FindFolderLibrary(string folderPath, PluginLayout layout)
	{
		if (!Directory.Exists(folderPath))
			throw new PluginException(PluginProblem.SourceUnreadable, folderPath, "The folder " + folderPath + " is not there.");

		string[] libraries = [.. FolderReader.GetFiles(folderPath, layout.DllPattern)];

		if (libraries.Length == 0)
			throw new PluginException(PluginProblem.NoLibrary, folderPath, "The folder " + Path.GetFileName(folderPath) + " has no plugin library.");

		if (libraries.Length > 1)
			throw new PluginException(PluginProblem.SeveralLibraries, folderPath, "The folder " + Path.GetFileName(folderPath) + " has more than one plugin library.");

		return Path.GetFileName(libraries[0]);
	}

	private static ZipArchive OpenArchive(string archivePath)
	{
		try
		{
			// ZipFile.OpenRead closes the file when it is not a zip file; a stream handed to the ZipArchive constructor stays open until the finalizer runs, and the file stays locked.
			return ZipFile.OpenRead(archivePath);
		}
		catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
		{
			throw new PluginException(PluginProblem.SourceUnreadable, archivePath, "The archive " + Path.GetFileName(archivePath) + " cannot be read: " + exception.Message, exception);
		}
	}

	// The list of entries is read when it is first asked for, after the file opened as a zip file; a damaged list is a file that cannot be read, as a file that is no zip file is.
	private static IReadOnlyCollection<ZipArchiveEntry> ReadEntries(ZipArchive archive, string archivePath)
	{
		try
		{
			return archive.Entries;
		}
		catch (InvalidDataException exception)
		{
			throw new PluginException(PluginProblem.SourceUnreadable, archivePath, "The archive " + Path.GetFileName(archivePath) + " cannot be read: " + exception.Message, exception);
		}
	}

	// A pattern of the engine record has one star at most ("plugin_*.dll"); an entry name is compared without regard to case.
	private static bool Matches(string pattern, string name)
		=> Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*", StringComparison.Ordinal) + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static FileSystemEnumerable<string> EnumerateOwnFolders(string source)
		=> new(source, static (ref FileSystemEntry entry) => entry.ToFullPath(), s_files)
		{
			ShouldIncludePredicate = static (ref FileSystemEntry entry) => entry.IsDirectory && !FileSystemLinkProbe.IsLink(ref entry)
		};

	private static void CopyTree(string source, string target, bool overwrite, Action<string>? onFile, string? skipFolder, CancellationToken cancellationToken)
	{
		_ = Directory.CreateDirectory(target);

		foreach (string directory in EnumerateOwnFolders(source))
		{
			if (skipFolder is null || !FolderPaths.IsSameOrInside(skipFolder, directory))
				CopyTree(directory, Path.Combine(target, Path.GetFileName(directory)), overwrite, onFile, skipFolder, cancellationToken);
		}

		foreach (string file in Directory.EnumerateFiles(source, "*", s_files))
		{
			cancellationToken.ThrowIfCancellationRequested();

			File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite);
			onFile?.Invoke(file);
		}
	}
}
