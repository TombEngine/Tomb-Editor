using System;
using System.Collections.Generic;
using TombIDE.Core.EnginePackages;
using TombIDE.Core.Engines;

namespace TombIDE.Core.EngineUpdate;

/// <summary>
/// Where the engine of a project stands against the latest package (the states of the engine item and the notice of the Level Manager).
/// </summary>
public enum EngineUpdateState
{
	/// <summary>The IDE has no update for the engine (it has no <see cref="EngineDefinition.Update"/> rules): no version check, no button.</summary>
	NotSupported,

	/// <summary>The source offers no package of the engine, or the package has no version that can be read.</summary>
	PackageUnavailable,

	/// <summary>The installed version cannot be updated automatically (see <see cref="EngineUpdateStatus.BlockReason"/>).</summary>
	Blocked,

	/// <summary>The latest package is newer than the installed version.</summary>
	Available,

	/// <summary>The installed version is the version of the latest package. The update can still be applied again (Reapply Engine Update).</summary>
	UpToDate,

	/// <summary>The installed version is newer than the latest package that the IDE has: the IDE does not know this engine version yet.</summary>
	NewerThanPackage
}

/// <summary>
/// The state of the engine of a project, and what an update would do. The update service gives it out and takes it back, so that the user confirms what was shown.
/// </summary>
/// <param name="Engine">The engine of the project.</param>
/// <param name="Installed">The installed version; <see cref="InstalledVersionReader.Unknown"/> when it cannot be read.</param>
/// <param name="Latest">The version of the latest package, or <see langword="null"/> when there is none.</param>
/// <param name="State">Where the engine stands.</param>
/// <param name="BlockReason">Why the installed version cannot be updated automatically when <paramref name="State"/> is <see cref="EngineUpdateState.Blocked"/>; otherwise <see langword="null"/>.</param>
/// <param name="Package">The latest package, or <see langword="null"/> when there is none.</param>
/// <param name="ReplacedPaths">What the update replaces, as the confirmation lists it (relative to the project folder). A path with a version gate is listed only when the update crosses it.</param>
public sealed record EngineUpdateStatus(
	EngineDefinition Engine,
	Version Installed,
	Version? Latest,
	EngineUpdateState State,
	UpdateBlockReason? BlockReason,
	EnginePackage? Package,
	IReadOnlyList<string> ReplacedPaths)
{
	/// <summary>Whether the update can be applied: a package is there, the version may be updated, and the installed version is not newer than the package.</summary>
	public bool CanApply => State is EngineUpdateState.Available or EngineUpdateState.UpToDate;
}

/// <summary>
/// Something that keeps an update from starting, found by the preflight check. The user interface lists all of them in one place.
/// </summary>
/// <param name="Kind">What is wrong.</param>
/// <param name="Detail">The file, folder or program that it is about, or <see langword="null"/>.</param>
public sealed record UpdateBlocker(UpdateBlockerKind Kind, string? Detail);

/// <summary>
/// What keeps an update from starting.
/// </summary>
public enum UpdateBlockerKind
{
	/// <summary>The project has no <c>Engine</c> folder (the legacy project structure): the update is not supported.</summary>
	EngineFolderMissing,

	/// <summary>The game, or another program of the project, is running. The detail names the programs.</summary>
	GameRunning,

	/// <summary>A file that the update replaces is open in another program. The detail is the file, relative to the project folder.</summary>
	FileLocked,

	/// <summary>A file that the update replaces cannot be written to (the permissions of the user). The detail is the file, relative to the project folder.</summary>
	NotWritable
}

/// <summary>
/// What an update did.
/// </summary>
/// <param name="From">The version that was installed.</param>
/// <param name="To">The version that is installed now.</param>
/// <param name="BackupFolder">The folder with the files that the update replaced, inside the project folder.</param>
/// <param name="ReplacedPaths">What the update replaced.</param>
/// <param name="Warnings">What went wrong after the files were in place and did not undo the update (the API stubs could not be generated).</param>
public sealed record EngineUpdateResult(Version From, Version To, string BackupFolder, IReadOnlyList<string> ReplacedPaths, IReadOnlyList<string> Warnings);

/// <summary>
/// The steps of an update, for the progress of the update page.
/// </summary>
public enum EngineUpdateStep
{
	/// <summary>The preflight check.</summary>
	Checking,

	/// <summary>The package is made available (downloaded when it is not on this computer, and checked against its hash).</summary>
	Acquiring,

	/// <summary>The files that the update replaces are copied into the backup folder. The update can still be canceled.</summary>
	BackingUp,

	/// <summary>The files are replaced. The update cannot be canceled any more.</summary>
	Replacing,

	/// <summary>What is left to do after the files are in place (the API stubs of the Tomb Engine).</summary>
	Finishing
}

/// <summary>
/// How far an update is.
/// </summary>
/// <param name="Step">The step.</param>
/// <param name="Fraction">How far the whole update is, from 0 to 1.</param>
public sealed record EngineUpdateProgress(EngineUpdateStep Step, double Fraction);
