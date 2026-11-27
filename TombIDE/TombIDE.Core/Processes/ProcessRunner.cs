using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Processes;

/// <summary>
/// Runs a program with <see cref="Process"/>: no window and no shell, the two output streams read as UTF-8, and the whole process tree killed when the token is canceled.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
	/// <inheritdoc/>
	public async Task<int> RunAsync(ProcessRequest request, IProgress<ProcessLine> output, CancellationToken cancellationToken = default)
	{
		cancellationToken.ThrowIfCancellationRequested();

		var startInfo = new ProcessStartInfo(request.FileName)
		{
			WorkingDirectory = request.WorkingDirectory ?? Path.GetDirectoryName(request.FileName) ?? string.Empty,
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardOutputEncoding = Encoding.UTF8,
			StandardErrorEncoding = Encoding.UTF8
		};

		foreach (string argument in request.Arguments)
			startInfo.ArgumentList.Add(argument);

		using var process = new Process { StartInfo = startInfo };

		try
		{
			_ = process.Start();
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
		{
			throw new ProcessStartException(request.FileName, exception);
		}

		Task readOutput = ReadLinesAsync(process.StandardOutput, isError: false, output);
		Task readErrors = ReadLinesAsync(process.StandardError, isError: true, output);

		try
		{
			await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (OperationCanceledException)
		{
			KillTree(process);

			// The streams end when the processes are gone; what was written until then is still delivered.
			await Task.WhenAll(readOutput, readErrors).ConfigureAwait(false);

			throw;
		}

		await Task.WhenAll(readOutput, readErrors).ConfigureAwait(false);

		return process.ExitCode;
	}

	private static async Task ReadLinesAsync(StreamReader reader, bool isError, IProgress<ProcessLine> output)
	{
		while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
			output.Report(new ProcessLine(line, isError));
	}

	private static void KillTree(Process process)
	{
		try
		{
			process.Kill(entireProcessTree: true);
			process.WaitForExit();
		}
		catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException)
		{
			// The process ended by itself in the meantime.
		}
	}
}
