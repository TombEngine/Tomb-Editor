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

	/// <summary>
	/// The folder of the project that keeps the backups that an engine update makes, one folder for each update. The name starts with an underscore so that it sorts before the project
	/// folders, like the backup folder of the levels. It is never part of an archive that is published.
	/// </summary>
	public const string UpdateBackups = "_UPDATE_BACKUP";

	/// <summary>
	/// The folder that the Scripting Studio keeps the per-project state in (<c>TombLib.Scripting.State.ProjectStateFolder.Name</c>), wherever the studio's project root is: at the project folder, in a script
	/// folder, or in any folder below. It belongs to the IDE and never ships.
	/// </summary>
	public const string State = ".tide";

	/// <summary>The folder of the levels that older projects use when they have no <see cref="Levels"/> folder.</summary>
	public const string Maps = "maps";
}
