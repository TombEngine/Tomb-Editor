using System;

namespace TombIDE.Core.EnginePackages;

/// <summary>
/// A package that cannot be used. <see cref="Problem"/> says why; the user interface turns it into a message, and <see cref="Exception.Message"/> is for the log.
/// </summary>
public sealed class PackageException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="problem">Why the package cannot be used.</param>
	/// <param name="path">The file that the problem is about, or <see langword="null"/>.</param>
	/// <param name="message">The message for the log.</param>
	/// <param name="innerException">The exception that caused the problem, or <see langword="null"/>.</param>
	public PackageException(PackageProblem problem, string? path, string message, Exception? innerException = null)
		: base(message, innerException)
	{
		Problem = problem;
		Path = path;
	}

	/// <summary>Why the package cannot be used.</summary>
	public PackageProblem Problem { get; }

	/// <summary>The file that the problem is about, or <see langword="null"/>.</summary>
	public string? Path { get; }
}

/// <summary>
/// Why a package or an index of packages cannot be used.
/// </summary>
public enum PackageProblem
{
	/// <summary>The file is not there or cannot be read.</summary>
	FileUnreadable,

	/// <summary>The file is not a zip file.</summary>
	NotAnArchive,

	/// <summary>The package has no manifest.</summary>
	ManifestMissing,

	/// <summary>The manifest is not valid: it is not JSON, has no id or version, or has a version that is not a version.</summary>
	ManifestInvalid,

	/// <summary>The package is for an engine that this version of the IDE does not know.</summary>
	UnknownEngine,

	/// <summary>The hash of the file is not the one that the index names.</summary>
	HashMismatch,

	/// <summary>The index of packages is not valid.</summary>
	IndexInvalid,

	/// <summary>The index of packages has a format version that this version of the IDE does not read.</summary>
	UnsupportedIndexVersion,

	/// <summary>The source cannot be reached (the remote source is offline or has no implementation yet).</summary>
	SourceUnavailable,

	/// <summary>The package is for an engine that new projects are not offered any more.</summary>
	EngineNotOffered
}
