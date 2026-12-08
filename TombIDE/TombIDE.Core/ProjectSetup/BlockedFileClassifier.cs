using System;
using System.Collections.Generic;
using System.IO;

namespace TombIDE.Core.ProjectSetup;

/// <summary>
/// Tells whether a file could not be written because another program (usually an antivirus) held, blocked or removed it. The install of a project writes the files of a package, and a security
/// program that scans a new executable is the most common reason for one of them to fail. This is the one place that knows which failures mean that.
/// </summary>
public static class BlockedFileClassifier
{
	// The Win32 errors that a program that holds or removes a file causes, as the HResult of an IOException (0x8007xxxx).
	private const int AccessDenied = unchecked((int)0x80070005);
	private const int SharingViolation = unchecked((int)0x80070020);
	private const int LockViolation = unchecked((int)0x80070021);
	private const int VirusInfected = unchecked((int)0x800700E1);
	private const int VirusDeleted = unchecked((int)0x800700E2);

	/// <summary>
	/// Tells whether an exception of the install says that another program blocked a file: an access, sharing or lock violation, or a file that a virus scanner found or removed. The inner
	/// exceptions are searched too. A write that the file library rejected or could not confirm is not told from other failures here: version 83.5 reports them all as a plain
	/// <see cref="IOException"/> around the cause, so only the cause counts (the type that names the unconfirmed write comes with the next version of the library).
	/// </summary>
	/// <param name="exception">The exception that the install ended with.</param>
	/// <returns><see langword="true"/> when another program probably blocked a file.</returns>
	public static bool IsBlockedByAnotherProgram(Exception exception)
	{
		foreach (Exception candidate in Flatten(exception))
		{
			if (candidate is UnauthorizedAccessException || IsBlockingHResult(candidate))
				return true;
		}

		return false;
	}

	/// <summary>
	/// Tells whether an exception says that the system denied access to a file or a folder (the user has no permission, or a program holds it), not counting the other causes of a block.
	/// </summary>
	/// <param name="exception">The exception.</param>
	/// <returns><see langword="true"/> when access was denied.</returns>
	public static bool IsAccessDenied(Exception exception)
		=> exception is UnauthorizedAccessException || (exception is IOException && exception.HResult == AccessDenied);

	private static bool IsBlockingHResult(Exception exception)
		=> exception is IOException && exception.HResult is AccessDenied or SharingViolation or LockViolation or VirusInfected or VirusDeleted;

	private static IEnumerable<Exception> Flatten(Exception exception)
	{
		yield return exception;

		if (exception is AggregateException aggregate)
		{
			foreach (Exception inner in aggregate.InnerExceptions)
			{
				foreach (Exception deeper in Flatten(inner))
					yield return deeper;
			}
		}
		else if (exception.InnerException is { } next)
		{
			foreach (Exception deeper in Flatten(next))
				yield return deeper;
		}
	}
}
