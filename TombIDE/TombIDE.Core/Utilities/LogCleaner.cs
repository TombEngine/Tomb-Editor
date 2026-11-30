using Nickelony.Toolkit.LocalPaths;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombLib.Scripting.State;

namespace TombIDE.Core.Utilities;

/// <summary>
/// Finds and removes the log files and error dumps of an engine. The names are the <see cref="LogLayout"/> of the engine record, so nothing here knows which engine it is. Everything goes into the
/// recycle bin (the legacy command deleted for good, and ignored what it could not delete); an item that the shell cannot recycle is left in place.
/// </summary>
public sealed class LogCleaner : ILogCleaner
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly IFolderRecycler _recycler;

	/// <summary>
	/// Creates the cleaner.
	/// </summary>
	/// <param name="recycler">Moves a file or a folder into the recycle bin.</param>
	public LogCleaner(IFolderRecycler recycler)
		=> _recycler = recycler;

	/// <inheritdoc/>
	public Task<LogItems> FindAsync(Project project, CancellationToken cancellationToken = default)
		=> Task.Run(() => Find(project, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<LogCleaningResult> DeleteAsync(LogItems items, CancellationToken cancellationToken = default)
		=> Task.Run(() => Delete(items, cancellationToken), cancellationToken);

	private static LogItems Find(Project project, CancellationToken cancellationToken)
	{
		string engineRoot = project.EngineRoot;
		LogLayout layout = project.Engine.Logs;

		if (!Directory.Exists(engineRoot))
			return new LogItems([], []);

		// A folder of logs goes whole, so a file in it is not listed again. A folder that is a link (a junction) leads out of the engine folder and is left alone.
		string[] folders =
		[
			.. layout.Folders
				.Select(folder => Path.Combine(engineRoot, folder))
				.Where(static folder => Directory.Exists(folder) && !IsLink(folder))
				.Distinct(StringComparer.OrdinalIgnoreCase)
		];

		var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		foreach (string name in layout.Files)
		{
			string path = Path.Combine(engineRoot, name);

			if (File.Exists(path))
				_ = files.Add(path);
		}

		foreach (string pattern in layout.Globs)
		{
			cancellationToken.ThrowIfCancellationRequested();

			foreach (string file in FolderReader.GetOwnFiles(engineRoot, pattern))
				_ = files.Add(file);
		}

		foreach (string pattern in layout.RecursiveGlobs)
		{
			cancellationToken.ThrowIfCancellationRequested();

			// A junction or a symbolic link below the engine folder is not followed: the files behind it are not the engine's.
			foreach (string file in FolderReader.GetOwnFiles(engineRoot, pattern, includeSubfolders: true))
				_ = files.Add(file);
		}

		string[] listed =
		[
			.. files
				.Where(file => !folders.Any(folder => IsInside(file, folder)) && !IsInsideState(file, engineRoot))
				.Order(StringComparer.OrdinalIgnoreCase)
		];

		return new LogItems(listed, [.. folders.Order(StringComparer.OrdinalIgnoreCase)]);
	}

	private LogCleaningResult Delete(LogItems items, CancellationToken cancellationToken)
	{
		int removed = 0;
		int failed = 0;

		foreach (string file in items.Files)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (TryRecycle(() => _recycler.RecycleFile(file), file))
				removed++;
			else
				failed++;
		}

		foreach (string folder in items.Folders)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (TryRecycle(() => _recycler.Recycle(folder), folder))
				removed++;
			else
				failed++;
		}

		return new LogCleaningResult(removed, failed);
	}

	private static bool TryRecycle(Action recycle, string path)
	{
		try
		{
			recycle();

			return true;
		}
		catch (FileNotFoundException)
		{
			// The game removed it meanwhile: nothing is left to do.
			return true;
		}
		catch (DirectoryNotFoundException)
		{
			return true;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The log {0} could not be moved into the recycle bin.", path);

			return false;
		}
	}

	private static bool IsLink(string path)
	{
		try
		{
			// A placeholder of a cloud-sync provider carries the reparse-point attribute without being a link, so the probe of the Toolkit decides.
			return FileSystemLinkProbe.IsLink(path, File.GetAttributes(path));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			// A folder whose attributes cannot be read is not removed.
			return true;
		}
	}

	private static bool IsInside(string path, string folder)
		=> path.StartsWith(folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

	// The state folder of the studio and the backups of an engine update are not the engine's: a project of the legacy structure has its engine folder at the project folder.
	private static bool IsInsideState(string file, string engineRoot)
		=> ProjectStateFolder.IsInStateFolder(file, engineRoot) || IsInside(file, Path.Combine(engineRoot, ProjectFolderNames.UpdateBackups));
}
