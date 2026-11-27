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

		try
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(path) ?? projectRoot);

			// No sharing for writing, and the file goes away when the handle does: another process cannot open it while this one holds it.
			var stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 1, FileOptions.DeleteOnClose);

			try
			{
				ProjectLockInfo info = DescribeThisProcess();

				stream.SetLength(0);
				stream.Write(JsonSerializer.SerializeToUtf8Bytes(info, ProjectLockJsonContext.Default.ProjectLockInfo));
				stream.Flush();

				return ProjectLockResult.Acquired(new ProjectLock(path, stream, info));
			}
			catch
			{
				stream.Dispose();

				throw;
			}
		}
		catch (IOException exception) when (IsSharingViolation(exception))
		{
			s_logger.Info("The project {0} is held by another process.", projectRoot);

			return ProjectLockResult.HeldByOther(ReadHolder(path));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
		{
			s_logger.Warn(exception, "The project {0} cannot be locked: {1}", projectRoot, exception.Message);

			return ProjectLockResult.Unavailable(exception.Message);
		}
	}

	private static ProjectLockInfo DescribeThisProcess()
	{
		using Process process = Process.GetCurrentProcess();

		return new ProjectLockInfo(process.Id, process.ProcessName, Environment.MachineName, Environment.UserName, DateTime.UtcNow);
	}

	// The error of a file that another handle holds without sharing: HRESULT 0x80070020 (the file is in use by another process) or 0x80070021 (a part of it is locked).
	private static bool IsSharingViolation(IOException exception)
		=> (exception.HResult & 0xFFFF) is 32 or 33;

	private static ProjectLockInfo? ReadHolder(string path)
	{
		try
		{
			using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

			return JsonSerializer.Deserialize(stream, ProjectLockJsonContext.Default.ProjectLockInfo);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
		{
			// The holder has the file but has not written yet (or the file is being deleted): the project is held all the same.
			return null;
		}
	}
}
