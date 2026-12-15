using System.Collections.Generic;
using TombIDE.Core.Projects;
using TombIDE.Core.Projects.Persistence;

namespace TombIDE.Core.Sessions;

/// <summary>
/// How opening a project as a session ended.
/// </summary>
public enum SessionOpenStatus
{
	/// <summary>The project is open in a new session.</summary>
	Opened,

	/// <summary>The project is open already; <see cref="SessionOpenResult.Session"/> is its session, for the shell to switch to.</summary>
	AlreadyOpen,

	/// <summary>The project file is not there (the project was moved or deleted, or its drive is gone); <see cref="SessionOpenResult.NearestExistingFolder"/> is where the user can start looking.</summary>
	FileMissing,

	/// <summary>The project file cannot be read or is not a project file; <see cref="SessionOpenResult.FileError"/> says why.</summary>
	Unreadable,

	/// <summary>Another process has the project open; <see cref="SessionOpenResult.Holder"/> says which.</summary>
	LockedByAnotherProcess,

	/// <summary>The folder that the user picked for a missing project has no project file that can be told from the others (none, or several without the old name); <see cref="SessionOpenResult.Candidates"/> are the files it has.</summary>
	NotFoundInFolder
}

/// <summary>
/// What opening a project as a session gave: the session, or why there is none.
/// </summary>
public sealed record SessionOpenResult
{
	/// <summary>How opening ended.</summary>
	public required SessionOpenStatus Status { get; init; }

	/// <summary>The full path of the project file that was asked for, or that was found in the folder of a missing project.</summary>
	public required string ProjectFile { get; init; }

	/// <summary>The session, for <see cref="SessionOpenStatus.Opened"/> and <see cref="SessionOpenStatus.AlreadyOpen"/>.</summary>
	public ProjectSession? Session { get; init; }

	/// <summary>For <see cref="SessionOpenStatus.Opened"/>: what the project said when it opened, with its problem and the result of a migration.</summary>
	public ProjectOpenResult? Open { get; init; }

	/// <summary>For <see cref="SessionOpenStatus.LockedByAnotherProcess"/>: who has the project, or <see langword="null"/> when the holder has not said.</summary>
	public ProjectLockInfo? Holder { get; init; }

	/// <summary>For <see cref="SessionOpenStatus.Unreadable"/>: why the file cannot be used.</summary>
	public ProjectFileException? FileError { get; init; }

	/// <summary>For <see cref="SessionOpenStatus.FileMissing"/>: the folder of the project file when it is there, otherwise the nearest folder above it that is.</summary>
	public string? NearestExistingFolder { get; init; }

	/// <summary>For <see cref="SessionOpenStatus.FileMissing"/>: whether the folder of the project file is there (the file was deleted) or not (the folder was moved or its drive is gone).</summary>
	public bool FolderExists { get; init; }

	/// <summary>For <see cref="SessionOpenStatus.NotFoundInFolder"/>: the project files that the folder has.</summary>
	public IReadOnlyList<string> Candidates { get; init; } = [];
}
