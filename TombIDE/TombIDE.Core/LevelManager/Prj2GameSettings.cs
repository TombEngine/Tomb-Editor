using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombIDE.Core.ProjectSetup;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Sets the "Game" settings of a <c>.prj2</c> file to those of a project: the game folder, the executable, the script folder, the game version and the data file. The level
/// editor reads them to compile the level for the engine of the project.
/// </summary>
public static class Prj2GameSettings
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Updates a <c>.prj2</c> file. A file that already has the settings is not written, and a file that is written keeps its time of the last change, so that "the file that
	/// was changed last" of a level is still the one that the user worked on.
	/// </summary>
	/// <remarks>
	/// The level keeps its wads, textures and other files: a path that would lose its file, because the file came from another folder or because the game folder is another one, is rewritten.
	/// </remarks>
	/// <param name="prj2Path">The file.</param>
	/// <param name="project">The project whose settings the file gets.</param>
	/// <param name="dataFileName">The name of the data file of the level without its extension, or <see langword="null"/> to keep the name that the file has and move it into the engine folder.</param>
	/// <param name="copiedFrom">The file that this one is a copy of, or <see langword="null"/> for a file that stayed in its folder.</param>
	/// <param name="cancellationToken">A token that stops the work before the file is loaded.</param>
	/// <returns>What was done.</returns>
	/// <exception cref="FileNotFoundException">The project has no engine executable, or the file is not there.</exception>
	/// <exception cref="IOException">The file cannot be read or written; a file that is read-only, or that a newer version of the level editor wrote, is not written. The file is unchanged.</exception>
	public static Prj2UpdateResult Update(string prj2Path, Project project, string? dataFileName = null, string? copiedFrom = null, CancellationToken cancellationToken = default)
	{
		var target = new Target(project, FindExecutable(project), string.IsNullOrWhiteSpace(dataFileName) ? null : dataFileName);

		// The level finds its files from the folder that it was saved in.
		string savedAs = copiedFrom ?? prj2Path;

		if (!NeedsUpdate(prj2Path, savedAs, target))
			return new Prj2UpdateResult(false, null);

		// A read-only file is the user's choice: it is reported and left as it is, before the whole level is loaded.
		if (File.GetAttributes(prj2Path).HasFlag(FileAttributes.ReadOnly))
			throw new IOException("The file " + Path.GetFileName(prj2Path) + " is read-only.");

		cancellationToken.ThrowIfCancellationRequested();

		Level level;

		using (FileStream stream = OpenRead(prj2Path))
			level = Prj2Loader.LoadFromPrj2(savedAs, stream, null, CancellationToken.None, new Prj2Loader.Settings());

		// What this version does not know was not loaded, so writing the file would drop it.
		if (level.Settings.HasUnknownData)
			throw new IOException("The file " + Path.GetFileName(prj2Path) + " was saved by a newer version of the level editor, so it was left as it is.");

		// The same holds for the parts of a damaged file that could not be read.
		if (level.HasDamagedData)
			throw new IOException("Parts of the file " + Path.GetFileName(prj2Path) + " are damaged and could not be read, so it was left as it is.");

		DateTime lastWrite = File.GetLastWriteTimeUtc(prj2Path);

		_ = LevelFileMove.Apply(level.Settings, prj2Path, settings => Apply(settings, target));

		WriteAtomically(prj2Path, level);
		File.SetLastWriteTimeUtc(prj2Path, lastWrite);

		// The written file holds the repaired level, so the level editor has nothing left to tell when it opens it.
		if (level.RepairMessage is not { } repair)
			return new Prj2UpdateResult(true, null);

		// The log keeps it when the work around this file is canceled before the user is told.
		s_logger.Warn("{0} was repaired. {1}", prj2Path, repair);

		return new Prj2UpdateResult(true, new Prj2Repair(prj2Path, repair));
	}

	/// <summary>
	/// Tells whether a <c>.prj2</c> file is set for a project: its game version fits, and its paths lead to the same places as those that <see cref="Update"/> would write, however they are written. The
	/// script folder counts only for an engine whose levels name one. The file is only read.
	/// </summary>
	/// <param name="prj2Path">The file.</param>
	/// <param name="project">The project.</param>
	/// <returns><see langword="true"/> when it is.</returns>
	/// <exception cref="FileNotFoundException">The project has no engine executable, or the file is not there.</exception>
	/// <exception cref="IOException">The file cannot be read.</exception>
	public static bool HasSettingsOf(string prj2Path, Project project)
	{
		LevelSettings settings = ReadSettings(prj2Path, prj2Path);

		if (!LevelFormats.Matches(settings, project.Engine))
			return false;

		string[] current = GetFullGamePaths(settings);

		Apply(settings, new Target(project, FindExecutable(project), null));

		return current.Zip(GetFullGamePaths(settings)).All(static pair => FolderPaths.IsSame(pair.First, pair.Second));
	}

	// The level editor shows and reads the script folder only for the engines whose levels name one; a level for another engine keeps the default of the level editor there, which says nothing.
	private static string[] GetFullGamePaths(LevelSettings settings)
	{
		string[] paths = [settings.MakeAbsolute(settings.GameDirectory), settings.MakeAbsolute(settings.GameExecutableFilePath), settings.MakeAbsolute(settings.GameLevelFilePath)];

		return settings.Engine.Files.HasScriptDirectory ? [.. paths, settings.MakeAbsolute(settings.ScriptDirectory)] : paths;
	}

	private static string FindExecutable(Project project)
		=> project.FindEngineExecutable() ?? throw new FileNotFoundException("The project has no engine executable.");

	/// <summary>
	/// Lists the files and folders that a copy of a <c>.prj2</c> file does not find from its new folder, though the original finds them. They are the ones whose paths <see cref="Update"/> rewrites.
	/// </summary>
	/// <param name="prj2Path">The copy.</param>
	/// <param name="copiedFrom">The original.</param>
	/// <returns>The full paths.</returns>
	/// <exception cref="IOException">The copy cannot be read.</exception>
	public static IReadOnlyList<string> ListLostFiles(string prj2Path, string copiedFrom)
		=> LevelFileMove.Apply(ReadSettings(prj2Path, copiedFrom), prj2Path).Files;

	// The writer of the level editor deletes the file before it moves its temporary copy into place, under a fixed temporary name. The level is serialized in memory here and the file is
	// replaced atomically: after a failure or a crash it holds the old level or the new one. The callers run on worker threads, so waiting for the write blocks no user interface.
	private static void WriteAtomically(string prj2Path, Level level)
	{
		using var stream = new MemoryStream();

		Prj2Writer.SaveToPrj2(stream, level);

		AtomicWriteResult result = new AtomicFileWriter().WriteAsync(prj2Path, stream.ToArray(), AtomicWriteOptions.Default, CancellationToken.None).GetAwaiter().GetResult();

		result.ThrowIfNotWritten(prj2Path);
	}

	// The settings alone are quick to read: the rooms and the textures of a large level are not loaded for a file that is already right.
	private static bool NeedsUpdate(string prj2Path, string savedAs, Target target)
	{
		LevelSettings settings = ReadSettings(prj2Path, savedAs);

		if (!LevelFormats.Matches(settings, target.Project.Engine))
			return true;

		(string, string, string, string) current = GetGamePaths(settings);
		LevelFileMove move = LevelFileMove.Apply(settings, prj2Path, changed => Apply(changed, target));

		return move.Files.Count > 0 || GetGamePaths(settings) != current;
	}

	private static (string, string, string, string) GetGamePaths(LevelSettings settings)
		=> (settings.GameDirectory, settings.GameExecutableFilePath, settings.ScriptDirectory, settings.GameLevelFilePath);

	private static LevelSettings ReadSettings(string prj2Path, string savedAs)
	{
		using FileStream stream = OpenRead(prj2Path);

		return Prj2Loader.LoadFromPrj2OnlySettings(savedAs, stream);
	}

	private static FileStream OpenRead(string prj2Path)
		=> new(prj2Path, FileMode.Open, FileAccess.Read, FileShare.Read);

	private static void Apply(LevelSettings settings, Target target)
	{
		string engineDirectory = target.Project.EngineRoot;

		settings.GameDirectory = settings.MakeRelative(engineDirectory, VariableType.LevelDirectory);
		settings.GameExecutableFilePath = settings.MakeRelative(target.Executable, VariableType.LevelDirectory);
		settings.ScriptDirectory = settings.MakeRelative(target.Project.ScriptDirectory, VariableType.LevelDirectory);
		LevelFormats.Apply(settings, target.Project.Engine);

		string? fileName = target.DataFileName is null
			? Path.GetFileName(settings.GameLevelFilePath)
			: target.DataFileName + target.Project.Engine.DataFileExtension;

		if (!string.IsNullOrEmpty(fileName))
			settings.GameLevelFilePath = settings.MakeRelative(Path.Combine(engineDirectory, "data", fileName), VariableType.LevelDirectory);
	}

	private sealed record Target(Project Project, string Executable, string? DataFileName);
}
