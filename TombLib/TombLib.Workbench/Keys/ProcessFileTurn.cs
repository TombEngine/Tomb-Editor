using Nickelony.Toolkit.AtomicFiles;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Workbench.Keys;

/// <summary>
/// A short lock between processes for a file that more than one instance of an application can write: a writer takes the turn, reads the file as it is then, applies its change to that
/// content, writes it atomically, and lets go, so two processes that change the file at the same moment take turns and neither drops the change of the other.
/// </summary>
/// <remarks>
/// <para>
/// This is a thin adapter over <see cref="ExclusiveFileLock.AcquireAsync(string, TimeSpan, ReadOnlyMemory{byte}, CancellationToken)"/> of the Toolkit, which owns the lock file
/// (<c>name.lock</c>, opened without sharing and deleted on close, so a killed process gives the turn back), the retry with an asynchronous delay and the deadline. The adapter keeps the
/// shape that the stores want: the turn is an <see cref="IDisposable"/>, a cancellation is a <see cref="TaskCanceledException"/> (an <see cref="OperationCanceledException"/>, as the wait with a delay always threw it), and every other way not to get the turn is an
/// <see cref="IOException"/>, which the stores treat as a file that cannot be written now. TombIDE has the same adapter for its other files (<c>CrossProcessFileLock</c>); the two
/// use one lock file name, so the programs that use either adapter take turns with each other.
/// </para>
/// </remarks>
public static class ProcessFileTurn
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
            _ => throw new IOException($"The file {name} is being changed by another instance and did not become free in time.", result.Exception)
        };
    }
}
