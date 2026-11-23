#nullable enable

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace TombIDE.Hosting
{
	/// <summary>
	/// Starts TombIDE again after this process ended: a restart with the current project (the paths of the project changed) and "Back to start".
	/// </summary>
	/// <remarks>
	/// The new process is started by <c>Main</c> once the windows, the studio and the log of this process are gone, and it waits for this process to
	/// exit before it opens anything (<see cref="WaitSwitch"/>), so the two instances never hold the same files, drafts or log at once.
	/// </remarks>
	internal static class ApplicationRelaunch
	{
		/// <summary>
		/// The switch that tells a new process to wait until the process with the given id exited; it is followed by that id, and by the start time of that process
		/// after an <c>@</c> (the ticks of its UTC time), so a process that got the same id later is not waited for.
		/// </summary>
		public const string WaitSwitch = "--wait-for-exit";

		private const char StartSeparator = '@';

		/// <summary>
		/// Creates the start info of the new process.
		/// </summary>
		/// <param name="executablePath">The executable to start.</param>
		/// <param name="projectFilePath">The .trproj file the new process opens, or <see langword="null"/> to show the start window.</param>
		/// <param name="processId">The id of the process that is ending.</param>
		/// <param name="processStartUtc">The time the ending process started, or <see langword="null"/> to wait for whatever process has the id.</param>
		/// <returns>The start info; its arguments are a list, so a path with spaces or a trailing backslash needs no quoting here.</returns>
		public static ProcessStartInfo CreateStartInfo(string executablePath, string? projectFilePath, int processId, DateTime? processStartUtc = null)
		{
			var info = new ProcessStartInfo
			{
				FileName = executablePath,
				WorkingDirectory = Path.GetDirectoryName(executablePath),
				UseShellExecute = false
			};

			info.ArgumentList.Add(WaitSwitch);
			info.ArgumentList.Add(processStartUtc is { } started ? string.Concat(processId.ToString(CultureInfo.InvariantCulture), StartSeparator, started.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture)) : processId.ToString(CultureInfo.InvariantCulture));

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
		/// Waits for the process that a relaunch names and removes the switch from the arguments.
		/// </summary>
		/// <param name="args">The command line arguments.</param>
		/// <param name="timeout">How long to wait for the process to exit.</param>
		/// <param name="waitForExit">Waits for the process with the given id and start time (<see langword="null"/> when the switch names none) to exit; <see langword="null"/> uses the system. A process that does not exist, or that started at another time (the id was reused), counts as exited.</param>
		/// <returns>The arguments without the switch and its id.</returns>
		public static string[] WaitForPredecessor(string[] args, TimeSpan timeout, Func<int, DateTime?, TimeSpan, bool>? waitForExit = null)
		{
			if (args.Length < 2 || !string.Equals(args[0], WaitSwitch, StringComparison.OrdinalIgnoreCase))
				return args;

			string[] parts = args[1].Split(StartSeparator, 2);

			if (int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int processId))
			{
				DateTime? startUtc = parts.Length == 2 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks) && ticks is > 0 && ticks <= DateTime.MaxValue.Ticks
					? new DateTime(ticks, DateTimeKind.Utc)
					: null;

				(waitForExit ?? WaitForProcess)(processId, startUtc, timeout);
			}

			return args[2..];
		}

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
			catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
			{
				return false;
			}
		}
	}
}
