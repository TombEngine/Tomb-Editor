using System;
using System.IO;
using System.Threading;
using TombIDE.Core.Engines;
using TombIDE.Core.Projects;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Sets the "Game" settings of a <c>.prj2</c> file to those of a project: the game folder, the executable, the script folder, the game version and the data file. The level
/// editor reads them to compile the level for the engine of the project.
/// </summary>
public static class Prj2GameSettings
{
	/// <summary>
	/// Updates a <c>.prj2</c> file. A file that already has the settings is not written, and a file that is written keeps its time of the last change, so that "the file that
	/// was changed last" of a level is still the one that the user worked on.
	/// </summary>
	/// <param name="prj2Path">The file.</param>
	/// <param name="project">The project whose settings the file gets.</param>
	/// <param name="dataFileName">The name of the data file of the level without its extension, or <see langword="null"/> to keep the name that the file has and move it into the engine folder.</param>
	/// <param name="cancellationToken">A token that stops the work before the file is loaded.</param>
	/// <returns><see langword="true"/> when the file was written.</returns>
	/// <exception cref="FileNotFoundException">The project has no engine executable, or the file is not there.</exception>
	/// <exception cref="IOException">The file cannot be read or written.</exception>
	public static bool Update(string prj2Path, Project project, string? dataFileName = null, CancellationToken cancellationToken = default)
	{
		string executable = project.FindEngineExecutable() ?? throw new FileNotFoundException("The project has no engine executable.");
		var target = new Target(project, executable, string.IsNullOrWhiteSpace(dataFileName) ? null : dataFileName);

		if (!NeedsUpdate(prj2Path, target))
			return false;

		cancellationToken.ThrowIfCancellationRequested();

		Level level = Prj2Loader.LoadFromPrj2(prj2Path, null, CancellationToken.None, new Prj2Loader.Settings());
		DateTime lastWrite = File.GetLastWriteTimeUtc(prj2Path);

		level.Settings.LevelFilePath = prj2Path;
		Apply(level.Settings, target);

		Prj2Writer.SaveToPrj2(prj2Path, level);
		File.SetLastWriteTimeUtc(prj2Path, lastWrite);

		return true;
	}

	// The settings alone are quick to read: the rooms and the textures of a large level are not loaded for a file that is already right.
	private static bool NeedsUpdate(string prj2Path, Target target)
	{
		LevelSettings current;

		using (var stream = new FileStream(prj2Path, FileMode.Open, FileAccess.Read, FileShare.Read))
			current = Prj2Loader.LoadFromPrj2OnlySettings(prj2Path, stream);

		current.LevelFilePath = prj2Path;

		var wanted = new LevelSettings { LevelFilePath = prj2Path, GameLevelFilePath = current.GameLevelFilePath };

		Apply(wanted, target);

		return current.GameDirectory != wanted.GameDirectory
			|| current.GameExecutableFilePath != wanted.GameExecutableFilePath
			|| current.ScriptDirectory != wanted.ScriptDirectory
			|| current.GameLevelFilePath != wanted.GameLevelFilePath
			|| !LevelFormats.Matches(current, target.Project.Engine);
	}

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
