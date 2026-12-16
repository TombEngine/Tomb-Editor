using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Projects;

/// <summary>
/// How opening a project ended.
/// </summary>
public enum ProjectOpenStatus
{
	/// <summary>The project file was read (and migrated when it was of the XML format); <see cref="ProjectOpenResult.Problem"/> says whether the project can be used as it is.</summary>
	Opened,

	/// <summary>The project file is not there: the project was moved or deleted, or its drive is gone. <see cref="ProjectOpenResult.NearestExistingFolder"/> is where the user can start looking.</summary>
	FileMissing,

	/// <summary>The project file cannot be read or is not a project file; <see cref="ProjectOpenResult.FileError"/> says why.</summary>
	Unreadable
}

/// <summary>
/// What opening a project gave: the project, or why there is none.
/// </summary>
public sealed record ProjectOpenResult
{
	/// <summary>How opening ended.</summary>
	public required ProjectOpenStatus Status { get; init; }

	/// <summary>The project, for <see cref="ProjectOpenStatus.Opened"/>; after a migration it is the project in the new file.</summary>
	public Project? Project { get; init; }

	/// <summary>
	/// What is wrong with the opened project (a script or levels folder that is gone, an engine that is not found), or <see langword="null"/> when it can be used. The project is given
	/// anyway, so that the user can look at it and put the folder right (<see cref="ProjectFolderService"/>).
	/// </summary>
	public ProjectProblem? Problem { get; init; }

	/// <summary>What the migration of a project file of the XML format did, for the user interface to announce; <see langword="null"/> when the file was of the current format.</summary>
	public ProjectMigrationResult? Migration { get; init; }

	/// <summary>Why the project file cannot be used, for <see cref="ProjectOpenStatus.Unreadable"/>.</summary>
	public ProjectFileException? FileError { get; init; }

	/// <summary>For <see cref="ProjectOpenStatus.FileMissing"/>: the folder of the project file when it is there, otherwise the nearest folder above it that is.</summary>
	public string? NearestExistingFolder { get; init; }

	/// <summary>For <see cref="ProjectOpenStatus.FileMissing"/>: whether the folder of the project file is there (the file was deleted) or not (the folder was moved or its drive is gone).</summary>
	public bool FolderExists { get; init; }
}
