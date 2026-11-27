using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Processes;

/// <summary>
/// Runs a program and gives back what it writes, line by line, while it runs. The services that start programs take this interface, so that the tests give them a fake that starts nothing.
/// </summary>
public interface IProcessRunner
{
	/// <summary>
	/// Runs a program and waits until it ends.
	/// </summary>
	/// <param name="request">What to run.</param>
	/// <param name="output">Receives every line that the program writes, in the order that it wrote them on each of its two streams.</param>
	/// <param name="cancellationToken">A token that ends the run: the program and every process that it started are killed.</param>
	/// <returns>The exit code of the program.</returns>
	/// <exception cref="OperationCanceledException">The token was canceled; the process tree is gone when the exception is thrown.</exception>
	/// <exception cref="ProcessStartException">The program could not be started.</exception>
	Task<int> RunAsync(ProcessRequest request, IProgress<ProcessLine> output, CancellationToken cancellationToken = default);
}

/// <summary>
/// A program to run.
/// </summary>
/// <param name="FileName">The path of the program.</param>
/// <param name="Arguments">The arguments, one entry each. They are quoted for the program; they are not parsed by a shell.</param>
/// <param name="WorkingDirectory">The folder to run in, or <see langword="null"/> for the folder of the program.</param>
public sealed record ProcessRequest(string FileName, IReadOnlyList<string> Arguments, string? WorkingDirectory = null);

/// <summary>
/// A line that a program wrote.
/// </summary>
/// <param name="Text">The text of the line, without the line break.</param>
/// <param name="IsError">Whether the program wrote it to its error stream.</param>
public readonly record struct ProcessLine(string Text, bool IsError);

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
