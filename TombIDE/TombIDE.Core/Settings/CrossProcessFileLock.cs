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
/// A thin adapter over <see cref="ExclusiveFileLock.AcquireAsync(string, TimeSpan, ReadOnlyMemory{byte}, CancellationToken)"/> of the Toolkit, which owns the lock file (<c>name.lock</c>, kept open
/// without sharing and deleted on close, so a process that is killed gives the turn back), the retry with an asynchronous delay and the deadline. The adapter keeps the shape that the stores
/// want: a turn that is an <see cref="IDisposable"/>, a <see cref="TaskCanceledException"/> (an <see cref="OperationCanceledException"/>) for a cancellation, and an <see cref="IOException"/> for every other way not to get the turn.
/// The workbench has the same adapter (<c>ProcessFileTurn</c>, which this project cannot reference); both use one lock file name, so the programs take turns with each other.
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

	/// <summary>
	/// Waits for the turn on a file.
	/// </summary>
	/// <param name="guardedFile">The file that the turn is for. It does not have to exist, and it is never opened.</param>
	/// <param name="timeout">How long to wait, or <see langword="null"/> for <see cref="DefaultTimeout"/>.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The turn: dispose it to let the next writer in.</returns>
	/// <exception cref="IOException">Another process held the turn for longer than <paramref name="timeout"/>, or no lock file could be made.</exception>
	/// <exception cref="OperationCanceledException">The token was canceled while waiting.</exception>
	public static async Task<IDisposable> AcquireAsync(string guardedFile, TimeSpan? timeout = null, CancellationToken cancellationToken = default)
	{
		ExclusiveFileLockResult result = await ExclusiveFileLock.AcquireAsync(guardedFile + Suffix, timeout ?? DefaultTimeout, ReadOnlyMemory<byte>.Empty, cancellationToken).ConfigureAwait(false);
		string name = Path.GetFileName(guardedFile);

		return result.Outcome switch
		{
			ExclusiveFileLockOutcome.Acquired when result.Lock is { } turn => turn,
			ExclusiveFileLockOutcome.Canceled => throw new TaskCanceledException(null, null, cancellationToken),
			ExclusiveFileLockOutcome.Unavailable => throw new IOException($"The file {name} cannot be locked: {result.Exception?.Message}", result.Exception),
			_ => throw new IOException($"The file {name} is being changed by another TombIDE and did not become free in time.", result.Exception)
		};
	}
}
