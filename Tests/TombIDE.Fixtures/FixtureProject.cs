namespace TombIDE.Fixtures;

/// <summary>
/// A project folder that was generated in code. Paths that the tests compare are relative to <see cref="Root"/> and use forward slashes.
/// </summary>
public sealed class FixtureProject
{
	public required string EngineId { get; init; }

	public required string Name { get; init; }

	/// <summary>The project folder, as an absolute path.</summary>
	public required string Root { get; init; }

	public required FixtureOptions Options { get; init; }

	public required IReadOnlyList<FixtureLevel> Levels { get; init; }

	/// <summary>The engine executable, relative to <see cref="Root"/>.</summary>
	public required string ExecutablePath { get; init; }

	/// <summary>The launcher, relative to <see cref="Root"/>, or <see langword="null"/> when the project has none.</summary>
	public string? LauncherPath { get; init; }

	/// <summary>The script folder, relative to <see cref="Root"/>.</summary>
	public required string ScriptFolder { get; init; }

	/// <summary>The V1 project file name: the engine executable name without its extension, plus <c>.trproj</c>.</summary>
	public string TrprojFileName => Path.GetFileNameWithoutExtension(ExecutablePath) + ".trproj";

	public string TrprojPath => Absolute(TrprojFileName);

	/// <summary>The folder that holds the project folder. Generated external levels are siblings of the project folder.</summary>
	public string Parent => Path.GetDirectoryName(Root)!;

	public string Absolute(string relativePath)
		=> Path.GetFullPath(Path.Combine(Root, relativePath));

	/// <summary>
	/// The path relative to <see cref="Root"/>, with forward slashes; the empty string for <see cref="Root"/> itself.
	/// </summary>
	public string Relative(string absolutePath)
	{
		string relative = Path.GetRelativePath(Root, absolutePath).Replace('\\', '/');

		return relative == "." ? string.Empty : relative;
	}
}
