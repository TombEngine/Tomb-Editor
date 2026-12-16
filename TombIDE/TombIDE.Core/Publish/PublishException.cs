using System;

namespace TombIDE.Core.Publish;

/// <summary>
/// An archive that cannot be published. <see cref="Problem"/> says why and <see cref="Detail"/> names what the problem is about; the user interface turns the two into a message, and
/// <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class PublishException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the archive cannot be published.</param>
	/// <param name="detail">The file or folder that the problem is about, or <see langword="null"/>.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public PublishException(PublishProblem problem, string? detail, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Detail = detail;
	}

	/// <summary>Why the archive cannot be published.</summary>
	public PublishProblem Problem { get; }

	/// <summary>The file or folder that the problem is about, or <see langword="null"/>.</summary>
	public string? Detail { get; }
}

/// <summary>
/// Why an archive cannot be published.
/// </summary>
public enum PublishProblem
{
	/// <summary>The project has nothing to ship: none of the folders and files that the engine ships are there.</summary>
	NothingToPublish,

	/// <summary>The folder of the output file is not there.</summary>
	OutputFolderMissing,

	/// <summary>The archive cannot be written (the disk is full, the file is in use, a file that is shipped cannot be read).</summary>
	WriteFailed
}
