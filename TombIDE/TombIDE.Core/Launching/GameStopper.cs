using Nickelony.Toolkit.LocalPaths;
using NLog;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Launching;

/// <summary>
/// Stops the game of a project with <see cref="Process"/>: every program that runs from the engine folder of the project, and its launcher, with the programs that they started.
/// </summary>
/// <remarks>
/// The launcher of a project starts the engine and may end at once, so the game is not one process that was started and can be waited for; it is the programs whose file is in the
/// engine folder. A program of that folder that is not the game (a tool of the engine that the user opened) is stopped too. A process whose file cannot be read (a program of the system, or
/// one that belongs to another user) is never a program of the project.
/// </remarks>
/// <param name="runs">Knows the games that TombIDE started.</param>
public sealed class GameStopper(GameRuns runs) : IGameStopper
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public Task<GameStopResult> StopAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default)
		=> Task.Run(() => StopCoreAsync(project, static _ => true, wait, cancellationToken), cancellationToken);

	/// <inheritdoc/>
	public Task<GameStopResult> StopStartedAsync(Project project, TimeSpan wait, CancellationToken cancellationToken = default)
		=> Task.Run(() => StopCoreAsync(project, process => runs.Contains(project, process), wait, cancellationToken), cancellationToken);

	private static async Task<GameStopResult> StopCoreAsync(Project project, Func<Process, bool> isChosen, TimeSpan wait, CancellationToken cancellationToken)
	{
		string engineRoot = FolderPaths.Normalize(project.EngineRoot);
		string? launcher = project.FindLauncher() is { } path && LocalPath.TryNormalize(path, out string normalized) ? normalized : null;
		int self = Environment.ProcessId;
		var stopped = new List<string>();
		var failed = new List<string>();

		foreach (Process process in Process.GetProcesses())
		{
			try
			{
				if (process.Id == self || ReadFileName(process) is not { } file || !IsOfTheGame(file, engineRoot, launcher) || !isChosen(process))
					continue;

				string name = Path.GetFileName(file);

				if (await TryStopAsync(process, wait, cancellationToken).ConfigureAwait(false))
					stopped.Add(name);
				else
					failed.Add(name);
			}
			finally
			{
				process.Dispose();
			}
		}

		return new GameStopResult(stopped, failed);
	}

	private static bool IsOfTheGame(string file, string engineRoot, string? launcher)
	{
		if (!LocalPath.TryNormalize(file, out string normalized))
			return false;

		return LocalPath.IsFolderOrDescendant(normalized, engineRoot, LocalPathComparisonPolicy.CaseInsensitive)
			|| (launcher is not null && string.Equals(normalized, launcher, StringComparison.OrdinalIgnoreCase));
	}

	private static async Task<bool> TryStopAsync(Process process, TimeSpan wait, CancellationToken cancellationToken)
	{
		try
		{
			process.Kill(entireProcessTree: true);

			using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

			timeout.CancelAfter(wait);

			await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

			return true;
		}
		catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
		{
			// The program did not end in time; it is reported as still running.
			return false;
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
		{
			// A program that ended meanwhile has nothing left to stop.
			if (HasExited(process))
				return true;

			s_logger.Warn(exception, "The program {0} of the game could not be stopped.", process.ProcessName);

			return false;
		}
	}

	private static bool HasExited(Process process)
	{
		try
		{
			return process.HasExited;
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
		{
			return false;
		}
	}

	private static string? ReadFileName(Process process)
	{
		try
		{
			return process.MainModule?.FileName;
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or NotSupportedException)
		{
			return null;
		}
	}
}
