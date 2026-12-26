using TombIDE.Core.Projects;

namespace TombIDE.Core.Sessions;

/// <summary>
/// How the project file on the disk compares with the project that a session holds.
/// </summary>
public enum ProjectDiskStatus
{
	/// <summary>The file holds what the session holds.</summary>
	Unchanged,

	/// <summary>Something outside the session changed the file: a text editor, another program, a copy of the project.</summary>
	Changed,

	/// <summary>The file is gone.</summary>
	Missing,

	/// <summary>The file cannot be read as a project file now (it is being written, or damaged).</summary>
	Unreadable
}

/// <summary>
/// The result of a comparison of the project file with the open project.
/// </summary>
/// <param name="Status">How they compare.</param>
/// <param name="Document">What the file holds, for <see cref="ProjectDiskStatus.Changed"/>; otherwise <see langword="null"/>.</param>
public sealed record ProjectDiskCheck(ProjectDiskStatus Status, ProjectDocument? Document);
