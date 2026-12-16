using System;

namespace TombIDE.Core.Processes;

/// <summary>
/// A program that cannot be started: it is not there, or it cannot be run by the user.
/// </summary>
public sealed class ProcessStartException : Exception
{
	/// <summary>
	/// Creates the exception.
	/// </summary>
	/// <param name="fileName">The program.</param>
	/// <param name="innerException">The error that the system gave.</param>
	public ProcessStartException(string fileName, Exception innerException)
		: base("The program '" + fileName + "' could not be started: " + innerException.Message, innerException)
		=> FileName = fileName;

	/// <summary>The program.</summary>
	public string FileName { get; }
}
