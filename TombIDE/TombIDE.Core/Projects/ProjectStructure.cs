using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace TombIDE.Core.Projects;

/// <summary>
/// The layout of a project folder: whether the engine files are in an <c>Engine</c> folder, and which executable launches the game.
/// </summary>
/// <param name="Root">The project folder.</param>
/// <param name="HasEngineFolder">Whether the project folder has an <c>Engine</c> folder.</param>
/// <param name="Launcher">The path of the launcher in the project folder, or <see langword="null"/> when there is none.</param>
public sealed record ProjectStructure(string Root, bool HasEngineFolder, string? Launcher)
{
	private const string LauncherFileName = "PLAY.exe";
	private const string LauncherOriginalFileName = "launch.exe";

	/// <summary>
	/// Whether the project has the legacy project structure: no <c>Engine</c> folder and no launcher. It is a property of the layout of the project; it has nothing
	/// to do with the age of the engine.
	/// </summary>
	public bool IsLegacy => !HasEngineFolder && Launcher is null;

	/// <summary>The folder of the engine files: the <c>Engine</c> folder, or the project folder when there is none.</summary>
	public string EngineRoot => HasEngineFolder ? Path.Combine(Root, ProjectFolderNames.Engine) : Root;

	/// <summary>
	/// Reads the layout of a project folder.
	/// </summary>
	/// <param name="root">The project folder.</param>
	/// <returns>The layout. A launcher is a file named <c>PLAY.exe</c>, or an executable whose original file name is <c>launch.exe</c> whatever it is called.</returns>
	public static ProjectStructure Read(string root)
	{
		bool hasEngineFolder = Directory.Exists(Path.Combine(root, ProjectFolderNames.Engine));
		string? launcher = Directory.Exists(root) ? FindLauncher(root) : null;

		return new(root, hasEngineFolder, launcher);
	}

	private static string? FindLauncher(string root)
	{
		string[] executables = [.. Directory.EnumerateFiles(root, "*.exe", SearchOption.TopDirectoryOnly)];

		return executables.FirstOrDefault(static file => string.Equals(Path.GetFileName(file), LauncherFileName, StringComparison.OrdinalIgnoreCase))
			?? executables.FirstOrDefault(static file => FileVersionInfo.GetVersionInfo(file).OriginalFilename == LauncherOriginalFileName);
	}
}
