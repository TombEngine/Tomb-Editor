using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using TombLib.Scripting.State;

namespace TombIDE.Core.Sessions;

/// <summary>
/// Takes the lock of a project folder (<see cref="ProjectLock"/>).
/// </summary>
public interface IProjectLockService
{
	/// <summary>
	/// Tries to take the lock of a project folder.
	/// </summary>
	/// <param name="projectRoot">The project folder.</param>
	/// <returns>The lock, or who holds the project, or why no lock could be made.</returns>
	ProjectLockResult TryAcquire(string projectRoot);
}

/// <summary>
/// Takes the lock of a project folder in <c>.tide/project.lock</c> (plan step 4.4): two processes cannot update one project at once, and the second one is told who has it.
/// </summary>
/// <remarks>
/// A project that is held by another process is refused, not opened read-only: a read-only session would need every service and the Scripting Studio to respect it, and the user
/// has a better way to look at the project, which is the window of the process that holds it (the second start of the same IDE forwards to that window anyway).
/// </remarks>
public sealed class ProjectLockService : IProjectLockService
{
	/// <summary>The name of the lock file, in the <c>.tide</c> folder of the project.</summary>
	public const string LockFileName = "project.lock";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Gets the path of the lock file of a project folder.
	/// </summary>
	/// <param name="projectRoot">The project folder.</param>
	/// <returns>The path of the file, which may not exist.</returns>
	public static string LockFileOf(string projectRoot)
		=> Path.Combine(ProjectStateFolder.GetPath(projectRoot), LockFileName);

	/// <inheritdoc/>
	public ProjectLockResult TryAcquire(string projectRoot)
	{
		string path = LockFileOf(projectRoot);
		ProjectLockInfo info = DescribeThisProcess();

		// The holder is written into the file when the lock is taken, so a second process can say who has the project.
		ExclusiveFileLockResult result = ExclusiveFileLock.Acquire(path, JsonSerializer.SerializeToUtf8Bytes(info, ProjectLockJsonContext.Default.ProjectLockInfo));

		switch (result.Outcome)
		{
			case ExclusiveFileLockOutcome.Acquired when result.Lock is { } fileLock:
				return ProjectLockResult.Acquired(new ProjectLock(path, fileLock, info));

			case ExclusiveFileLockOutcome.HeldByOther:
				s_logger.Info("The project {0} is held by another process.", projectRoot);

				return ProjectLockResult.HeldByOther(ReadHolder(result.HolderInformation));

			default:
				string problem = result.Exception?.Message ?? "The lock file could not be made.";

				s_logger.Warn(result.Exception, "The project {0} cannot be locked: {1}", projectRoot, problem);

				return ProjectLockResult.Unavailable(problem);
		}
	}

	private static ProjectLockInfo DescribeThisProcess()
	{
		using Process process = Process.GetCurrentProcess();

		return new ProjectLockInfo(process.Id, process.ProcessName, Environment.MachineName, Environment.UserName, DateTime.UtcNow);
	}

	private static ProjectLockInfo? ReadHolder(ReadOnlyMemory<byte>? holder)
	{
		if (holder is not { Length: > 0 } bytes)
			return null;

		try
		{
			return JsonSerializer.Deserialize(bytes.Span, ProjectLockJsonContext.Default.ProjectLockInfo);
		}
		catch (JsonException)
		{
			// The holder has the file but has not written all of it yet: the project is held all the same.
			return null;
		}
	}
}
