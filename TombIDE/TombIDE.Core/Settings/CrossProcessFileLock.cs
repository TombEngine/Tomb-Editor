using Nickelony.Toolkit.AtomicFiles;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.Settings;

/// <summary>
/// A short lock between processes for the app-wide files that more than one TombIDE can write (<c>TombIDEProjects.xml</c> and its sidecar, <c>IdeSettings.json</c>,
/// <c>ShellKeyBindings.json</c>): a writer takes the lock, reads the file as it is then, applies its change to that content, writes it atomically, and lets go. Two processes that change
/// the same file at the same moment take turns, so neither drops the change of the other.
/// </summary>
/// <remarks>
/// <para>
/// The lock is a file beside the one that it guards (<c>name.lock</c>) that the holder keeps open without sharing and that goes away when the holder closes it: an
/// <see cref="ExclusiveFileLock"/> of the Toolkit, as for the project lock (<see cref="Sessions.ProjectLockService"/>), so a process that is killed gives the turn back and no cleanup is needed. The
/// Toolkit lock answers at once whether another process holds it, so the wait here is the IDE's: a retry with an asynchronous delay, which never blocks the thread that asks. A named mutex
/// (<c>CrossProcessGate</c>) would wait on a thread and belongs to the thread that took it, and these writes wait on files between the read and the write on whichever thread comes back; a file has no such owner.
/// </para>
/// <para>
/// A writer waits for the turn for a few seconds; a file that stays locked for longer is an <see cref="IOException"/> (the stores treat it as a file that cannot be written now).
/// </para>
/// </remarks>
public static class CrossProcessFileLock
{
	/// <summary>The suffix of the lock file.</summary>
	public const string Suffix = ".lock";

	/// <summary>How long a writer waits for its turn before it gives up.</summary>
	public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

	private static readonly TimeSpan s_retryDelay = TimeSpan.FromMilliseconds(15);

	/// <summary>
	/// Waits for the turn on a file.
	/// </summary>
	/// <param name="guardedFile">The file that the turn is for. It does not have to exist, and it is never opened.</param>
	/// <param name="timeout">How long to wait, or <see langword="null"/> for <see cref="DefaultTimeout"/>.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The turn: dispose it to let the next writer in.</returns>
	/// <exception cref="IOException">Another process held the turn for longer than <paramref name="timeout"/>.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled while waiting.</exception>
	public static async Task<IDisposable> AcquireAsync(string guardedFile, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
	{
		string lockFile = guardedFile + Suffix;
		DateTime deadline = DateTime.UtcNow + (timeout ?? DefaultTimeout);

		// A folder that cannot be made is an error at once, not a turn to wait for.
		_ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(lockFile)) ?? ".");

		while (true)
		{
			cancellationToken.ThrowIfCancellationRequested();

			ExclusiveFileLockResult result = ExclusiveFileLock.Acquire(lockFile);

			if (result.Lock is { } fileLock)
				return fileLock;

			// Another writer has the turn (a sharing violation), or the lock file is being deleted as its holder lets go (an error that clears in a moment): the next try comes in a moment.
			if (DateTime.UtcNow < deadline)
			{
				await Task.Delay(s_retryDelay, cancellationToken).ConfigureAwait(false);

				continue;
			}

			throw new IOException("The file " + Path.GetFileName(guardedFile) + " is being changed by another TombIDE and did not become free in time.", result.Exception);
		}
	}
}
