using System;
using System.Collections.Generic;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// An update that cannot be done or did not finish. <see cref="Problem"/> says why; the user interface turns it into a message, and <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class EngineUpdateException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the update failed.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public EngineUpdateException(EngineUpdateProblem problem, string message, Exception? innerException = null)
		: base(message, innerException)
		=> Problem = problem;

	/// <summary>Why the update failed.</summary>
	public EngineUpdateProblem Problem { get; }

	/// <summary>The blockers of a preflight check that found some (<see cref="EngineUpdateProblem.Blocked"/>); otherwise empty.</summary>
	public IReadOnlyList<UpdateBlocker> Blockers { get; init; } = [];

	/// <summary>The folder with the backup of the files that the update replaced, when the update got as far as making one; otherwise <see langword="null"/>.</summary>
	public string? BackupFolder { get; init; }

	/// <summary>Whether the files that the update had replaced were put back (<see cref="EngineUpdateProblem.ReplacingFailed"/>, <see cref="EngineUpdateProblem.ReplacingBlocked"/>). When it is <see langword="false"/> the backup folder holds the previous files.</summary>
	public bool IsRestored { get; init; }

	/// <summary>The folder of the engine that another program blocked, for the user to allow in the antivirus (<see cref="EngineUpdateProblem.ReplacingBlocked"/>); otherwise <see langword="null"/>.</summary>
	public string? BlockedFolder { get; init; }
}

/// <summary>
/// Why an update cannot be done or did not finish.
/// </summary>
public enum EngineUpdateProblem
{
	/// <summary>The engine of the project has no update (<see cref="EngineUpdateState.NotSupported"/>).</summary>
	NotSupported,

	/// <summary>The status does not allow an update: the version is blocked, the package is missing, or the installed version is newer than the package.</summary>
	NotApplicable,

	/// <summary>The preflight check found blockers (<see cref="EngineUpdateException.Blockers"/>). Nothing was changed.</summary>
	Blocked,

	/// <summary>The package, or an archive of the IDE that the update needs, is not usable. Nothing was changed.</summary>
	PackageUnusable,

	/// <summary>The backup could not be made (the disk is full, a file cannot be read). Nothing was changed.</summary>
	BackupFailed,

	/// <summary>Replacing the files failed. <see cref="EngineUpdateException.IsRestored"/> tells whether the previous files are back.</summary>
	ReplacingFailed,

	/// <summary>
	/// Replacing the files failed because another program, usually an antivirus, blocked, held or removed one (<see cref="TombIDE.Core.ProjectSetup.BlockedFileClassifier"/>).
	/// <see cref="EngineUpdateException.IsRestored"/> tells whether the previous files are back, and <see cref="EngineUpdateException.BlockedFolder"/> names the folder to allow.
	/// </summary>
	ReplacingBlocked
}
