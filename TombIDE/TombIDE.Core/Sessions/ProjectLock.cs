using Nickelony.Toolkit.AtomicFiles;
using NLog;
using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace TombIDE.Core.Sessions;

/// <summary>
/// The hold of one process on a project folder (plan step 4.4): a file in the <c>.tide</c> folder of the project that the process keeps open for as long as the project is open.
/// </summary>
/// <remarks>
/// <para>
/// The operating system is the lock (<see cref="ExclusiveFileLock"/> of the Toolkit): the file is open without sharing for writing, so a second process cannot open it (the share
/// violation is the answer "in use"), and the handle goes away with the process, so a process that was killed or that crashed leaves no lock behind. The file is deleted when the lock is released; if it stays (a
/// crash), nothing can see it as held, because nobody has it open.
/// </para>
/// <para>
/// What the file says (who holds it) is for the message that the second process shows. It is written once, when the lock is taken.
/// </para>
/// </remarks>
public sealed class ProjectLock : IDisposable
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private ExclusiveFileLock? _lock;

	internal ProjectLock(string path, ExclusiveFileLock fileLock, ProjectLockInfo info)
	{
		Path = path;
		_lock = fileLock;
		Info = info;
	}

	/// <summary>The full path of the lock file.</summary>
	public string Path { get; }

	/// <summary>Who holds the lock: this process.</summary>
	public ProjectLockInfo Info { get; }

	/// <summary>Whether the lock is still held.</summary>
	public bool IsHeld => _lock is not null;

	/// <summary>
	/// Releases the lock: the file is closed and deleted. Releasing twice is harmless.
	/// </summary>
	public void Dispose()
	{
		ExclusiveFileLock? fileLock = Interlocked.Exchange(ref _lock, null);

		if (fileLock is null)
			return;

		try
		{
			fileLock.Dispose();
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The lock file {0} could not be closed cleanly.", Path);
		}
	}
}

/// <summary>
/// Who holds the lock of a project.
/// </summary>
/// <param name="ProcessId">The id of the process.</param>
/// <param name="ProcessName">The name of the process, which says which program holds the project.</param>
/// <param name="MachineName">The name of the computer: a project on a network drive can be open on another one.</param>
/// <param name="UserName">The name of the user of the process.</param>
/// <param name="StartedUtc">When the lock was taken.</param>
public sealed record ProjectLockInfo(int ProcessId, string ProcessName, string MachineName, string UserName, DateTime StartedUtc)
{
	/// <summary>
	/// Describes the holder for a log or a message.
	/// </summary>
	/// <returns>The process, the computer and the user.</returns>
	public override string ToString()
		=> ProcessName + " (process " + ProcessId + ") of " + UserName + " on " + MachineName;
}

/// <summary>
/// How taking the lock of a project ended.
/// </summary>
public enum ProjectLockStatus
{
	/// <summary>The lock is held by this process now.</summary>
	Acquired,

	/// <summary>Another process holds the project (or another session of this one does).</summary>
	HeldByOther,

	/// <summary>The lock file could not be made (the folder is read-only, or access is denied); the project is not locked. Whether to go on is up to the caller.</summary>
	Unavailable
}

/// <summary>
/// What taking the lock of a project gave.
/// </summary>
public sealed class ProjectLockResult
{
	private ProjectLockResult(ProjectLockStatus status, ProjectLock? held, ProjectLockInfo? holder, string? problem)
	{
		Status = status;
		Lock = held;
		Holder = holder;
		Problem = problem;
	}

	/// <summary>How taking the lock ended.</summary>
	public ProjectLockStatus Status { get; }

	/// <summary>The lock, for <see cref="ProjectLockStatus.Acquired"/>. Release it with <see cref="ProjectLock.Dispose"/>.</summary>
	public ProjectLock? Lock { get; }

	/// <summary>For <see cref="ProjectLockStatus.HeldByOther"/>: who holds the project, or <see langword="null"/> when the holder has not written it (yet).</summary>
	public ProjectLockInfo? Holder { get; }

	/// <summary>For <see cref="ProjectLockStatus.Unavailable"/>: why the lock file could not be made, for the log.</summary>
	public string? Problem { get; }

	internal static ProjectLockResult Acquired(ProjectLock held)
		=> new(ProjectLockStatus.Acquired, held, held.Info, null);

	internal static ProjectLockResult HeldByOther(ProjectLockInfo? holder)
		=> new(ProjectLockStatus.HeldByOther, null, holder, null);

	internal static ProjectLockResult Unavailable(string problem)
		=> new(ProjectLockStatus.Unavailable, null, null, problem);
}

[JsonSerializable(typeof(ProjectLockInfo))]
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, WriteIndented = false)]
internal sealed partial class ProjectLockJsonContext : JsonSerializerContext
{ }
