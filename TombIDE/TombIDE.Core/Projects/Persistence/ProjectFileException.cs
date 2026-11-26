using System;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// A project file that cannot be read or written. <see cref="Problem"/> says why; the user interface turns it into a message, and <see cref="Exception.Message"/> is
/// for the log.
/// </summary>
public sealed class ProjectFileException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the file cannot be read or written.</param>
	/// <param name="path">The path of the file, or <see langword="null"/> when the problem is not about a file on disk.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="formatVersion">For <see cref="ProjectFileProblem.UnsupportedFormatVersion"/>: the version that the file has.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public ProjectFileException(ProjectFileProblem problem, string? path, string message, int? formatVersion = null, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Path = path;
		FormatVersion = formatVersion;
	}

	/// <summary>Why the file cannot be read or written.</summary>
	public ProjectFileProblem Problem { get; }

	/// <summary>The path of the file, or <see langword="null"/> when the problem is not about a file on disk.</summary>
	public string? Path { get; }

	/// <summary>For <see cref="ProjectFileProblem.UnsupportedFormatVersion"/>: the format version that the file has.</summary>
	public int? FormatVersion { get; }
}

/// <summary>
/// Why a project file cannot be read or written.
/// </summary>
public enum ProjectFileProblem
{
	/// <summary>The file cannot be opened or read.</summary>
	Unreadable,

	/// <summary>The file is not a project file: it is not JSON or XML of the right shape, a required value is missing, or it has a value that is not allowed.</summary>
	InvalidContent,

	/// <summary>The file has a format version that this version of the IDE does not read: a newer one, or one that was never released.</summary>
	UnsupportedFormatVersion,

	/// <summary>The project names an engine that the IDE does not know.</summary>
	UnknownEngine,

	/// <summary>The file could not be written. The old file is still there.</summary>
	WriteFailed,

	/// <summary>
	/// The write raised an error that does not say whether the new file took effect, so the file may hold the new content or the old one. Whoever reacts to the error must
	/// not discard what is needed to recover the old content.
	/// </summary>
	WriteStateUnknown,

	/// <summary>A migration would write a project file over a file that is not the project file that is migrated.</summary>
	TargetExists
}
