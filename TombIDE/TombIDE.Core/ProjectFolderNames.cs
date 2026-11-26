namespace TombIDE.Core;

/// <summary>
/// The names of the folders that every project of the IDE can have.
/// </summary>
public static class ProjectFolderNames
{
	/// <summary>The folder of the engine files of a project. A project without it, and without a launcher, has the legacy project structure.</summary>
	public const string Engine = "Engine";

	/// <summary>The default folder of the levels of a project.</summary>
	public const string Levels = "Levels";

	/// <summary>The folder of the levels that older projects use when they have no <see cref="Levels"/> folder.</summary>
	public const string Maps = "maps";
}
