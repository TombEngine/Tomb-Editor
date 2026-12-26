using System;

namespace TombIDE.Core.Projects;

/// <summary>
/// A change to a project that cannot be made: renaming it, moving its folders, changing its script or levels folder. <see cref="Problem"/> says why and
/// <see cref="Detail"/> names what the problem is about; the user interface turns the two into a message, and <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class ProjectChangeException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the change cannot be made.</param>
	/// <param name="detail">The folder, file or name that the problem is about, or <see langword="null"/>.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public ProjectChangeException(ProjectChangeProblem problem, string? detail, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Detail = detail;
	}

	/// <summary>Why the change cannot be made.</summary>
	public ProjectChangeProblem Problem { get; }

	/// <summary>The folder, file or name that the problem is about, or <see langword="null"/>.</summary>
	public string? Detail { get; }
}

/// <summary>
/// Why a change to a project cannot be made.
/// </summary>
public enum ProjectChangeProblem
{
	/// <summary>A folder with the new name is already in the parent folder of the project; <see cref="ProjectChangeException.Detail"/> is that folder.</summary>
	FolderExists,

	/// <summary>The project folder cannot be moved (a file in it is in use, or access is denied); the project is as it was.</summary>
	FolderLocked,

	/// <summary>The project file could not be written. When the project folder had been renamed already it is renamed back.</summary>
	WriteFailed,

	/// <summary>The engine of the project has a fixed script folder.</summary>
	ScriptFolderNotChangeable,

	/// <summary>The engine of the project has no plugins.</summary>
	PluginsNotSupported,

	/// <summary>The new folder is not there; <see cref="ProjectChangeException.Detail"/> is the folder.</summary>
	FolderMissing,

	/// <summary>The new script folder has no main script of the engine; <see cref="ProjectChangeException.Detail"/> is the folder.</summary>
	MainScriptMissing,

	/// <summary>The new script folder has no file for the default language of the project; <see cref="ProjectChangeException.Detail"/> is the language.</summary>
	LanguageFileMissing,

	/// <summary>The change is already made: the project has this folder.</summary>
	NothingToChange,

	/// <summary>Another project file with the new name is in the project folder; <see cref="ProjectChangeException.Detail"/> is that file. Nothing was renamed.</summary>
	FileExists,

	/// <summary>The new levels folder is above the project folder (the root of a drive among them); <see cref="ProjectChangeException.Detail"/> is the folder.</summary>
	LevelsFolderHoldsProject
}
