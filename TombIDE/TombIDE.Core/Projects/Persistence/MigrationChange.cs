namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// One thing that reading or migrating a V1 project file changed or could not keep. The user interface turns the changes into the announcement of the migration.
/// </summary>
/// <param name="Kind">What changed.</param>
/// <param name="From">The old value, or <see langword="null"/> when the change has none.</param>
/// <param name="To">The new value, or <see langword="null"/> when the change has none.</param>
public sealed record MigrationChange(MigrationChangeKind Kind, string? From = null, string? To = null);

/// <summary>
/// What a migration of a V1 project file changed.
/// </summary>
public enum MigrationChangeKind
{
	/// <summary>The XML file became a JSON file of the current format.</summary>
	FormatConverted,

	/// <summary>The project file got the name of the project. <c>From</c> and <c>To</c> are the file names.</summary>
	FileRenamed,

	/// <summary>The engine of the project got its id. <c>From</c> is the V1 value (<c>TR1</c>) and <c>To</c> is the engine id (<c>tr1x</c>).</summary>
	EngineMapped,

	/// <summary>The file had no project name, so the name of the project folder is the name of the project. <c>To</c> is the name.</summary>
	NameTakenFromFolder,

	/// <summary>The file had a script folder for an engine that fixes its script folder, and it is not the fixed folder itself (the legacy code always wrote that one). The value was never used and is not kept. <c>From</c> is the value.</summary>
	ScriptFolderIgnored,

	/// <summary>A level had no folder, or a folder that is not a valid path, so it cannot be kept. <c>From</c> is the name of the level.</summary>
	LevelDropped,

	/// <summary>
	/// A level had a startup file with a folder in it, which the format cannot store: it is a file name in the level folder. Only the file name is kept (<see langword="null"/>
	/// when there is none, which is the file that was changed last). <c>From</c> is the old value and <c>To</c> is the new one.
	/// </summary>
	LevelStartupFileNormalized,

	/// <summary>The file had a value that this version does not know, and it is not kept. <c>From</c> is the name of the element.</summary>
	UnknownValueIgnored,

	/// <summary>The old project file could not be removed after the migration. <c>From</c> is its path.</summary>
	OriginalNotRemoved,

	/// <summary>
	/// The project was migrated before: the project file of the new format is already there, so nothing was written, and the old file that is still there (it could not be
	/// removed) is left alone. <c>From</c> is the name of the old file and <c>To</c> is the name of the project file to open.
	/// </summary>
	AlreadyMigrated
}
