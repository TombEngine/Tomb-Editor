using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace TombIDE.Core.Hosting;

/// <summary>
/// Starts the IDE again after this process ended (plan step 4.8): the restart after a change that needs one, and Back to start. The new process is started by <c>Main</c> once the
/// windows, the studios and the log of this process are gone, and it waits for this process to exit before it opens anything, so the two never hold the same files, drafts, locks
/// or log at once.
/// </summary>
/// <remarks>
/// The old IDE's <c>ApplicationRelaunch</c>, which the new one reads for its behaviour: the arguments are a list (a path with spaces or a trailing backslash needs no quoting), the
/// wait is for the process id and, when it is known, the start time of that process (an id can be reused), and a process that does not exist counts as exited.
/// </remarks>
public static class ApplicationRelaunch
{
	/// <summary>
	/// Creates the start info of the new process.
	/// </summary>
	/// <param name="executablePath">The executable to start.</param>
	/// <param name="projectFilePath">The <c>.trproj</c> file the new process opens, or <see langword="null"/> to show the start page.</param>
	/// <param name="processId">The id of the process that is ending.</param>
	/// <param name="processStartUtc">The time the ending process started, or <see langword="null"/> to wait for whatever process has the id.</param>
	/// <param name="configDirectory">The folder of the configuration that this process was given by its command line, or <see langword="null"/>: the new process uses the same one.</param>
	/// <returns>The start info.</returns>
	public static ProcessStartInfo CreateStartInfo(string executablePath, string? projectFilePath, int processId, DateTime? processStartUtc = null, string? configDirectory = null)
	{
		var info = new ProcessStartInfo
		{
			FileName = executablePath,
			WorkingDirectory = Path.GetDirectoryName(executablePath),
			UseShellExecute = false
		};

		info.ArgumentList.Add(CommandLineOptions.WaitForExitSwitch);
		info.ArgumentList.Add(CommandLineOptions.FormatWaitValue(processId, processStartUtc));

		if (configDirectory is not null)
		{
			info.ArgumentList.Add(CommandLineOptions.ConfigDirectorySwitch);
			info.ArgumentList.Add(configDirectory);
		}

		if (projectFilePath is not null)
			info.ArgumentList.Add(projectFilePath);

		return info;
	}

	/// <summary>
	/// Gets the time that this process started, in UTC, for <see cref="CreateStartInfo"/>.
	/// </summary>
	/// <returns>The start time of the current process.</returns>
	public static DateTime GetCurrentProcessStartUtc()
	{
		using Process current = Process.GetCurrentProcess();

		return current.StartTime.ToUniversalTime();
	}

	/// <summary>
	/// Waits for the process that a relaunch names.
	/// </summary>
	/// <param name="process">The process, or <see langword="null"/> for a normal start, which waits for nobody.</param>
	/// <param name="timeout">How long to wait for the process to exit.</param>
	/// <param name="waitForExit">Waits for the process with the given id and start time to exit; <see langword="null"/> uses the system. A process that does not exist, or that started at another time (the id was reused), counts as exited.</param>
	/// <returns><see langword="true"/> when there was nothing to wait for or the process exited; <see langword="false"/> when the time ran out.</returns>
	public static bool WaitForPredecessor(ProcessToWaitFor? process, TimeSpan timeout, Func<int, DateTime?, TimeSpan, bool>? waitForExit = null)
		=> process is null || (waitForExit ?? WaitForProcess)(process.ProcessId, process.StartUtc, timeout);

	/// <summary>
	/// Starts the new process of a relaunch; a failure throws, for the caller to report.
	/// </summary>
	/// <param name="startInfo">The start info, or <see langword="null"/> for no relaunch.</param>
	/// <param name="start">Starts a process; <see langword="null"/> uses <see cref="Process.Start(ProcessStartInfo)"/>.</param>
	/// <returns><see langword="true"/> when a process was started.</returns>
	public static bool Start(ProcessStartInfo? startInfo, Func<ProcessStartInfo, object?>? start = null)
	{
		if (startInfo is null)
			return false;

		return (start ?? (static info => Process.Start(info)))(startInfo) is not null;
	}

	private static bool WaitForProcess(int processId, DateTime? startUtc, TimeSpan timeout)
	{
		try
		{
			using Process process = Process.GetProcessById(processId);

			// An id that another process got after the old one ended is not the process to wait for.
			if (startUtc is { } expected && Math.Abs((process.StartTime.ToUniversalTime() - expected).TotalSeconds) > 2.0)
				return true;

			return process.WaitForExit(timeout);
		}
		catch (ArgumentException)
		{
			// The process has exited already.
			return true;
		}
		catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
		{
			return false;
		}
	}
}
