using System.Collections.Generic;
using System.ComponentModel;
using TombIDE.Core.EngineUpdate;

namespace TombIDE.Agent;

/// <summary>The arguments of <c>project.updateEngine</c>.</summary>
/// <param name="Reapply">Whether an engine that is up to date gets the same version again.</param>
/// <param name="Project">The project, or <see langword="null"/> for the project in front.</param>
internal sealed record UpdateEngineArguments(
	[property: Description("True to apply the latest package again to an engine that is up to date (state UpToDate), as Reapply Engine Update does, to repair files that were lost or changed. False by default: only a newer version is applied (state Available).")] bool Reapply = false,
	[property: Description(AgentProjects.ProjectArgument)] string? Project = null);

/// <summary>What keeps an update from starting, as <c>project.getEngineStatus</c> lists it.</summary>
/// <param name="Kind">What is wrong.</param>
/// <param name="Detail">The file or program that it is about.</param>
internal sealed record EngineBlockerEntry(
	[property: Description("What is wrong: EngineFolderMissing (a project of the legacy structure cannot be updated), GameRunning (stop it with game.stop), FileLocked (another program has a file open) or NotWritable.")] UpdateBlockerKind Kind,
	[property: Description("The file, relative to the project folder, or the names of the programs, or nothing.")] string? Detail);

/// <summary>The answer of <c>project.getEngineStatus</c>.</summary>
/// <param name="ProjectFile">The project file.</param>
/// <param name="EngineId">The id of the engine.</param>
/// <param name="EngineName">The name of the engine.</param>
/// <param name="State">Where the engine stands.</param>
/// <param name="Installed">The installed version.</param>
/// <param name="Latest">The version of the latest package.</param>
/// <param name="CanUpdate">Whether a newer version can be applied now.</param>
/// <param name="CanReapply">Whether the same version can be applied again now.</param>
/// <param name="BlockReason">Why the installed version cannot be updated.</param>
/// <param name="PackageSource">Where the package comes from.</param>
/// <param name="ReplacedPaths">What an update replaces.</param>
/// <param name="Blockers">What keeps an update from starting.</param>
/// <param name="IsBuilding">Whether the levels are being built.</param>
internal sealed record EngineStatusResult(
	[property: Description("The full path of the .trproj file of the project.")] string ProjectFile,
	[property: Description("The id of the engine.")] string EngineId,
	[property: Description("The name of the engine.")] string EngineName,
	[property: Description("Where the engine stands against the latest package that this TombIDE has: Available (the package is newer), UpToDate, NewerThanPackage (this TombIDE does not know the installed version yet), Blocked (the installed version cannot be updated, see blockReason), PackageUnavailable or NotSupported (TombIDE does not update this engine).")] EngineUpdateState State,
	[property: Description("The installed version, or nothing when it cannot be read.")] string? Installed,
	[property: Description("The version of the latest package, or nothing when there is none.")] string? Latest,
	[property: Description("Whether project.updateEngine can apply a newer version now: the state is Available, nothing is in blockers and no level is being built.")] bool CanUpdate,
	[property: Description("Whether project.updateEngine with reapply can apply the same version again now: the state is UpToDate, nothing is in blockers and no level is being built.")] bool CanReapply,
	[property: Description("Why the installed version cannot be updated when the state is Blocked, or nothing.")] string? BlockReason,
	[property: Description("The name of the source of the package, or nothing when there is none.")] string? PackageSource,
	[property: Description("The files and folders that an update replaces, relative to the project folder; everything else is kept. An update copies them into a backup folder first.")] IReadOnlyList<string> ReplacedPaths,
	[property: Description("What keeps an update from starting now; empty when nothing does.")] IReadOnlyList<EngineBlockerEntry> Blockers,
	[property: Description("Whether the levels of the project are being built, which an update waits for.")] bool IsBuilding);

/// <summary>The answer of <c>project.updateEngine</c>.</summary>
/// <param name="From">The version before.</param>
/// <param name="To">The version after.</param>
/// <param name="Reapplied">Whether the same version was applied again.</param>
/// <param name="BackupFolder">The folder with the previous files.</param>
/// <param name="ReplacedPaths">What was replaced.</param>
/// <param name="Warnings">What went wrong afterwards.</param>
/// <param name="Status">The state of the engine after the update.</param>
internal sealed record EngineUpdateAnswer(
	[property: Description("The version that was installed before.")] string From,
	[property: Description("The version that is installed now.")] string To,
	[property: Description("Whether the same version was applied again.")] bool Reapplied,
	[property: Description("The full path of the folder, inside the project folder, with the files that the update replaced. Copy a file back from it to undo a change of your own that the update replaced.")] string BackupFolder,
	[property: Description("The files and folders that were replaced, relative to the project folder.")] IReadOnlyList<string> ReplacedPaths,
	[property: Description("What went wrong after the files were in place and did not undo the update; empty when nothing did.")] IReadOnlyList<string> Warnings,
	[property: Description("The state of the engine after the update, as project.getEngineStatus reads it.")] EngineStatusResult Status);

/// <summary>The answer of <c>game.deleteLogs</c>.</summary>
/// <param name="EngineFolder">The engine folder.</param>
/// <param name="Found">The files and folders that were found.</param>
/// <param name="Removed">How many were moved into the recycle bin.</param>
/// <param name="Failed">How many were left.</param>
/// <param name="Left">What is still there.</param>
internal sealed record DeleteLogsResult(
	[property: Description("The full path of the engine folder.")] string EngineFolder,
	[property: Description("The logs, error dumps and folders of them that were found, relative to the engine folder.")] IReadOnlyList<string> Found,
	[property: Description("How many of them were moved into the recycle bin, from where the user can restore them.")] int Removed,
	[property: Description("How many were left, because a program has them open (stop the game with game.stop) or the recycle bin cannot take them.")] int Failed,
	[property: Description("The logs that are in the engine folder after the command, relative to it.")] IReadOnlyList<string> Left);
