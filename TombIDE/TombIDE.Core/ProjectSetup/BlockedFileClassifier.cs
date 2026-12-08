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
	/// Tells whether an exception of the install says that another program blocked a file: an access, sharing or lock violation, a file that a virus scanner found or removed, or a write that the
	/// file library could not confirm (an <see cref="IOException"/> that wraps the failure of the move into place). The inner exceptions are searched too.
	/// </summary>
	/// <param name="exception">The exception that the install ended with.</param>
	/// <returns><see langword="true"/> when another program probably blocked a file.</returns>
	public static bool IsBlockedByAnotherProgram(Exception exception)
	{
		foreach (Exception candidate in Flatten(exception))
		{
			if (candidate is UnauthorizedAccessException || IsBlockingHResult(candidate))
				return true;

			// Version 83.5 of the file library reports a write whose result it cannot confirm as a plain IOException around the real failure. After the move into place was
			// begun, that is the signature of a file that a program took away; the type that names the case (AtomicWriteException) comes with the next version of the library.
			if (candidate.GetType() == typeof(IOException) && candidate.InnerException is not null)
				return true;
		}

		return false;
	}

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
