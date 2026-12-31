using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.LevelManager;
using TombIDE.Core.Projects;
using TombLib.LevelData;

namespace TombIDE.Core.Build;

/// <summary>
/// What to build: the <c>.prj2</c> files of the levels, in the order they are built, and optionally a folder that receives the compiled levels instead of the folders that the level
/// projects name.
/// </summary>
/// <param name="Prj2Files">The full paths of the <c>.prj2</c> files.</param>
/// <param name="OutputFolder">The folder for the compiled levels, or <see langword="null"/> for the folder of each level project.</param>
public sealed record BuildRequest(IReadOnlyList<string> Prj2Files, string? OutputFolder = null)
{
	/// <summary>
	/// The levels that <see cref="Prj2Files"/> belong to, in the same order, when the request was made from a project (<see cref="ForLevel"/>, <see cref="ForProject"/>); otherwise empty. The
	/// page uses it to tell which level an event of the build is about.
	/// </summary>
	public IReadOnlyList<ProjectLevel> Levels { get; init; } = [];

	/// <summary>
	/// Makes the request that rebuilds one level: the <c>.prj2</c> file that the level opens (the one that the user chose, or else the one that was changed last).
	/// </summary>
	/// <param name="level">The level.</param>
	/// <returns>The request, or <see langword="null"/> when the file of the level is not there.</returns>
	public static BuildRequest? ForLevel(ProjectLevel level)
		=> LevelFiles.ResolveMain(level) is { } file ? new([file]) { Levels = [level] } : null;

	/// <summary>
	/// Makes the request that rebuilds every level of a project in the order of the list. A level that is not there (its folder or its <c>.prj2</c> file is missing) is left out.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="filter">Tells which levels are built, or <see langword="null"/> for every one.</param>
	/// <returns>The request, or <see langword="null"/> when there is no level that can be built.</returns>
	public static BuildRequest? ForProject(Project project, Func<ProjectLevel, bool>? filter = null)
	{
		(ProjectLevel Level, string File)[] buildable = [.. ListBuildable(project).Where(pair => filter?.Invoke(pair.Level) ?? true)];

		return buildable.Length == 0 ? null : new([.. buildable.Select(static pair => pair.File)]) { Levels = [.. buildable.Select(static pair => pair.Level)] };
	}

	private static IEnumerable<(ProjectLevel Level, string File)> ListBuildable(Project project)
	{
		foreach (ProjectLevel level in project.ListLevels())
		{
			if (LevelChecks.Check(level) == LevelHealth.Ok && LevelFiles.ResolveMain(level) is { } file)
				yield return (level, file);
		}
	}

	/// <summary>
	/// Writes the batch list file that Tomb Editor is started with.
	/// </summary>
	/// <param name="listFile">The path of the file to write.</param>
	/// <exception cref="IOException">The file cannot be written.</exception>
	internal void Write(string listFile)
	{
		var list = new BatchCompileList { Location = OutputFolder };

		list.Files.AddRange(Prj2Files.Select(Path.GetFullPath));

		_ = BatchCompileList.SaveToXml(listFile, list);
	}
}
