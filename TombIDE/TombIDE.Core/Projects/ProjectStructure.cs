using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using TombIDE.Core.Engines;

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
	/// Finds the default script folder of an engine whose script folder the user chooses. This is the one rule for it: a project whose file does not name a script folder
	/// uses it (see <see cref="Project.ScriptDirectory"/>), and the detection of a project looks where it looks.
	/// </summary>
	/// <param name="script">The script layout of the engine.</param>
	/// <returns>
	/// The folder of the default name in the project folder, or in the engine folder when the project folder has none; <see langword="null"/> when neither exists or the
	/// engine has no default folder.
	/// </returns>
	public string? FindDefaultScriptFolder(ScriptLayout script)
	{
		if (script.DefaultCustomFolder is not { } name)
			return null;

		foreach (string parent in new[] { Root, EngineRoot }.Distinct())
		{
			string folder = Path.Combine(parent, name);

			if (Directory.Exists(folder))
				return folder;
		}

		return null;
	}

	/// <summary>
	/// Resolves the default script folder: the one that <see cref="FindDefaultScriptFolder"/> finds, or the folder of the default name in the project folder, which is where a
	/// missing one is expected.
	/// </summary>
	/// <param name="script">The script layout of the engine.</param>
	/// <returns>The folder, or <see langword="null"/> when the engine has no default script folder.</returns>
	public string? ResolveDefaultScriptFolder(ScriptLayout script)
		=> FindDefaultScriptFolder(script) ?? (script.DefaultCustomFolder is { } name ? Path.Combine(Root, name) : null);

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
		string[] executables = FolderReader.GetFiles(root, "*.exe");

		return executables.FirstOrDefault(static file => string.Equals(Path.GetFileName(file), LauncherFileName, StringComparison.OrdinalIgnoreCase))
			?? executables.FirstOrDefault(static file => HasOriginalFileName(file, LauncherOriginalFileName));
	}

	// An executable that cannot be read (it was deleted since the listing, or the user may not open it) is not the launcher.
	private static bool HasOriginalFileName(string file, string originalFileName)
	{
		try
		{
			return FileVersionInfo.GetVersionInfo(file).OriginalFilename == originalFileName;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
