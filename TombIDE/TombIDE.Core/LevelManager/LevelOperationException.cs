using System;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// A level that cannot be created, imported, renamed or changed. <see cref="Problem"/> says why and <see cref="Detail"/> names what the problem is about; the user interface
/// turns the two into a message, and <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class LevelOperationException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the operation cannot be done.</param>
	/// <param name="detail">The name, folder or file that the problem is about, or <see langword="null"/>.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public LevelOperationException(LevelProblem problem, string? detail, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Detail = detail;
	}

	/// <summary>Why the operation cannot be done.</summary>
	public LevelProblem Problem { get; }

	/// <summary>The name, folder or file that the problem is about, or <see langword="null"/>.</summary>
	public string? Detail { get; }
}

/// <summary>
/// Why an operation on a level cannot be done.
/// </summary>
public enum LevelProblem
{
	/// <summary>Nothing is left of the name of the level after the characters that cannot be used are removed.</summary>
	InvalidName,

	/// <summary>The name of the level has characters that are not plain English text.</summary>
	NameNotPlainText,

	/// <summary>Nothing is left of the name of the data file.</summary>
	InvalidDataFileName,

	/// <summary>The name of the data file has characters that are not plain English text.</summary>
	DataFileNameNotPlainText,

	/// <summary>The project has a level of this name already.</summary>
	NameInUse,

	/// <summary>The folder of the level is there and has files in it; <see cref="LevelOperationException.Detail"/> is the folder.</summary>
	FolderNotEmpty,

	/// <summary>The <c>.prj2</c> file to import is not there; <see cref="LevelOperationException.Detail"/> is the file.</summary>
	SourceMissing,

	/// <summary>The file to import is not a <c>.prj2</c> file.</summary>
	NotAPrj2File,

	/// <summary>The file to import is a backup of the level editor.</summary>
	BackupFile,

	/// <summary>The file to import is in the levels folder of the project already.</summary>
	AlreadyInLevelsFolder,

	/// <summary>The folder of the level is listed by the project already.</summary>
	AlreadyListed,

	/// <summary>No <c>.prj2</c> file was chosen to be copied.</summary>
	NothingSelected,

	/// <summary>The level is not in the list of the project.</summary>
	NotListed,

	/// <summary>The folder of the level is outside of the levels folder, and the operation only works on the levels inside it.</summary>
	ExternalFolder,

	/// <summary>The folder of the level is not there.</summary>
	FolderMissing,

	/// <summary>The folder with the new name is there already; <see cref="LevelOperationException.Detail"/> is the folder.</summary>
	FolderExists,

	/// <summary>A file of the level is in use, so its folder cannot be moved or deleted.</summary>
	FolderLocked,

	/// <summary>Another level of the project is in the folder of the level too; <see cref="LevelOperationException.Detail"/> is its name.</summary>
	FolderShared,

	/// <summary>The folder of the level is a link to another folder, or is in one, so it is not deleted.</summary>
	FolderIsLink,

	/// <summary>The <c>.prj2</c> file is not in the folder of the level.</summary>
	FileNotInLevel,

	/// <summary>The operation failed; <see cref="Exception.InnerException"/> has the cause. What it created was removed again.</summary>
	Failed
}
