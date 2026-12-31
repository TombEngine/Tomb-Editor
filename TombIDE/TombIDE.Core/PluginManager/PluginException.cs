using System;

namespace TombIDE.Core.PluginManager;

/// <summary>
/// A plugin operation that cannot be done. <see cref="Problem"/> says why and <see cref="Detail"/> names what the problem is about; the user interface turns the two into a message,
/// and <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class PluginException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the operation cannot be done.</param>
	/// <param name="detail">The file or folder that the problem is about, or <see langword="null"/>.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public PluginException(PluginProblem problem, string? detail, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Detail = detail;
	}

	/// <summary>Why the operation cannot be done.</summary>
	public PluginProblem Problem { get; }

	/// <summary>The file or folder that the problem is about, or <see langword="null"/>.</summary>
	public string? Detail { get; }
}

/// <summary>
/// Why a plugin operation cannot be done.
/// </summary>
public enum PluginProblem
{
	/// <summary>The engine of the project has no plugins.</summary>
	NotSupported,

	/// <summary>The source has no plugin library.</summary>
	NoLibrary,

	/// <summary>The source has more than one plugin library: it is not one plugin.</summary>
	SeveralLibraries,

	/// <summary>The source is not there, or is not a zip file, or cannot be read.</summary>
	SourceUnreadable,

	/// <summary>The zip file has an entry that would be written outside of the plugin folder, or a library whose name cannot be the name of that folder.</summary>
	UnsafeArchive,

	/// <summary>The source has another library than the one that was expected (<see cref="PluginSource.ExpectedLibrary"/>).</summary>
	SourceChanged,

	/// <summary>The files of the plugin cannot be written into the plugins folder.</summary>
	InstallFailed,

	/// <summary>
	/// A file of the plugin could not be written because another program, usually an antivirus, blocked, held or removed it (<see cref="TombIDE.Core.ProjectSetup.BlockedFileClassifier"/>).
	/// <see cref="PluginException.Detail"/> is the full path of the folder to allow.
	/// </summary>
	FileBlocked,

	/// <summary>The libraries or the script files cannot be deployed (a library in the engine folder is in use).</summary>
	DeployFailed,

	/// <summary>The plugin cannot be moved into the recycle bin (a file of it is in use).</summary>
	RemoveFailed
}
