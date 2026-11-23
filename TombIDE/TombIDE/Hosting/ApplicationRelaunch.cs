#nullable enable

using System;
using System.Diagnostics;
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
		/// The switch that tells a new process to wait until the process with the given id exited; it is followed by that id.
		/// </summary>
		public const string WaitSwitch = "--wait-for-exit";

		/// <summary>
		/// Creates the start info of the new process.
		/// </summary>
		/// <param name="executablePath">The executable to start.</param>
		/// <param name="projectFilePath">The .trproj file the new process opens, or <see langword="null"/> to show the start window.</param>
		/// <param name="processId">The id of the process that is ending.</param>
		/// <returns>The start info.</returns>
		public static ProcessStartInfo CreateStartInfo(string executablePath, string? projectFilePath, int processId)
		{
			string arguments = WaitSwitch + " " + processId;

			if (projectFilePath is not null)
				arguments += " \"" + projectFilePath + "\"";

			return new ProcessStartInfo
			{
				FileName = executablePath,
				Arguments = arguments,
				WorkingDirectory = Path.GetDirectoryName(executablePath),
				UseShellExecute = true
			};
		}

		/// <summary>
		/// Waits for the process that a relaunch names and removes the switch from the arguments.
		/// </summary>
		/// <param name="args">The command line arguments.</param>
		/// <param name="timeout">How long to wait for the process to exit.</param>
		/// <param name="waitForExit">Waits for the process with the given id to exit; <see langword="null"/> uses the system. A process that does not exist counts as exited.</param>
		/// <returns>The arguments without the switch and its id.</returns>
		public static string[] WaitForPredecessor(string[] args, TimeSpan timeout, Func<int, TimeSpan, bool>? waitForExit = null)
		{
			if (args.Length < 2 || !string.Equals(args[0], WaitSwitch, StringComparison.OrdinalIgnoreCase))
				return args;

			if (int.TryParse(args[1], out int processId))
				(waitForExit ?? WaitForProcess)(processId, timeout);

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

		private static bool WaitForProcess(int processId, TimeSpan timeout)
		{
			try
			{
				using Process process = Process.GetProcessById(processId);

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
