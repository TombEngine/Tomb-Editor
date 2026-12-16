using System;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// A project that cannot be created or imported. <see cref="Problem"/> says why and <see cref="Detail"/> names what the problem is about; the user interface turns the two into
/// a message, and <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class ProjectSetupException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the project cannot be created or imported.</param>
	/// <param name="detail">The folder, file or name that the problem is about, or <see langword="null"/>.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public ProjectSetupException(ProjectSetupProblem problem, string? detail, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Detail = detail;
	}

	/// <summary>Why the project cannot be created or imported.</summary>
	public ProjectSetupProblem Problem { get; }

	/// <summary>The folder, file or name that the problem is about, or <see langword="null"/>.</summary>
	public string? Detail { get; }
}

/// <summary>
/// Why a project cannot be created or imported.
/// </summary>
public enum ProjectSetupProblem
{
	/// <summary>The project has no usable name.</summary>
	InvalidName,

	/// <summary>The name, or the name of the project folder, is <c>Engine</c>, which is the name of the folder inside a project.</summary>
	ReservedName,

	/// <summary>The engine is not known.</summary>
	EngineUnknown,

	/// <summary>The engine is not offered for new projects any more (existing projects of it keep working).</summary>
	EngineNotOffered,

	/// <summary>The package is for another engine than the project.</summary>
	PackageEngineMismatch,

	/// <summary>The engine has a fixed script folder, but the request names one.</summary>
	ScriptFolderNotChangeable,

	/// <summary>The engine has no plugins, but the request names a plugins folder.</summary>
	PluginsNotSupported,

	/// <summary>The engine has no FLEP component, but the request asks for it.</summary>
	FlepNotAvailable,

	/// <summary>A folder that has to be empty has files in it; <see cref="ProjectSetupException.Detail"/> is the folder.</summary>
	FolderNotEmpty,

	/// <summary>The script, levels and plugins folders are not three different folders, a folder is the project folder, or the levels folder holds the project folder.</summary>
	FoldersOverlap,

	/// <summary>An archive of the install is not there; <see cref="ProjectSetupException.Detail"/> is the file.</summary>
	ArchiveMissing,

	/// <summary>The <c>Assets</c> folder of the IDE, which a new project of the engine starts with, is not there, so the installation of the IDE is incomplete; <see cref="ProjectSetupException.Detail"/> is the folder.</summary>
	AssetsMissing,

	/// <summary>The audio folder of the original game lacks a file; <see cref="ProjectSetupException.Detail"/> is the file.</summary>
	OriginalAudioIncomplete,

	/// <summary>The music pack is not a zip file; <see cref="ProjectSetupException.Detail"/> is the file.</summary>
	MusicPackInvalid,

	/// <summary>The install finished and the project is still not complete (the package lacks a file); <see cref="ProjectSetupException.Detail"/> names what is missing.</summary>
	PackageIncomplete,

	/// <summary>The install failed; <see cref="Exception.InnerException"/> has the cause. What the install created was removed again.</summary>
	InstallFailed,

	/// <summary>The system denied access to a folder that the project is made in, before any file was written (no permission); <see cref="ProjectSetupException.Detail"/> is the folder.</summary>
	FolderNotWritable,

	/// <summary>
	/// The install could not write a file because another program, usually an antivirus, blocked, held or removed it (<see cref="BlockedFileClassifier"/>);
	/// <see cref="ProjectSetupException.Detail"/> is the project folder. What the install created was removed again.
	/// </summary>
	FileBlocked,

	/// <summary>No engine could be told from the folder, and none was chosen.</summary>
	EngineNotChosen,

	/// <summary>The engine that was chosen is not one of the engines that the files leave.</summary>
	EngineNotPossible,

	/// <summary>The script folder or the levels folder of an import is not named.</summary>
	FolderNotNamed,

	/// <summary>The folder to import is not there.</summary>
	FolderMissing,

	/// <summary>A project file is already there under the name of the project; <see cref="ProjectSetupException.Detail"/> is the file.</summary>
	ProjectFileExists
}
