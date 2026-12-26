using Nickelony.Toolkit.AtomicFiles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace TombIDE.Core.Extraction;

/// <summary>
/// The replace or the move of a file that another program holds for a while, tried again after growing delays. A security program scans a new executable for longer than the
/// Toolkit's own retries of a replace last, and the install of a project replaces the executable of its package with the one of a layer (FLEP) moments after writing it.
/// </summary>
/// <remarks>
/// Only a sharing or lock violation is tried again (<see cref="SharingViolationRetry.IsSharingViolation"/>), because it leaves both files under their own names; any
/// other failure, and the failure of the last attempt, propagates. The replace is a synchronous operation of the file writer, so the delays block the thread of the
/// write, which is a thread of the pool.
/// </remarks>
public sealed class HeldFileReplaceRetry
{
	private readonly IReadOnlyList<TimeSpan> _delays;
	private readonly Action<TimeSpan> _wait;

	/// <summary>Initializes a new instance of the <see cref="HeldFileReplaceRetry"/> class.</summary>
	/// <param name="delays">The delays before each further attempt, so an operation runs at most once more than there are delays.</param>
	/// <param name="wait">Waits for a delay, or <see langword="null"/> for <see cref="Thread.Sleep(TimeSpan)"/>.</param>
	public HeldFileReplaceRetry(IReadOnlyList<TimeSpan> delays, Action<TimeSpan>? wait = null)
	{
		_delays = delays;
		_wait = wait ?? Thread.Sleep;
	}

	/// <summary>Gets the policy of the install: four further attempts over one and a half seconds.</summary>
	public static HeldFileReplaceRetry Default { get; } = new([TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(200), TimeSpan.FromMilliseconds(400), TimeSpan.FromMilliseconds(800)]);

	/// <summary>Gives the file operations of the Toolkit with a replace that this policy tries again.</summary>
	/// <param name="primitives">The operations whose replace is wrapped.</param>
	/// <returns>The same operations, with the wrapped replace.</returns>
	public AtomicFilePrimitives Wrap(AtomicFilePrimitives primitives)
	{
		Action<string, string, string> replace = primitives.ReplaceFile;

		return primitives with { ReplaceFile = (stagedPath, destinationPath, backupPath) => Run(() => replace(stagedPath, destinationPath, backupPath)) };
	}

	/// <summary>Runs the operation, and runs it again after each delay while it fails with a sharing or lock violation.</summary>
	/// <param name="operation">The file operation.</param>
	public void Run(Action operation)
	{
		for (int attempt = 0; ; attempt++)
		{
			try
			{
				operation();

				return;
			}
			catch (IOException exception) when (attempt < _delays.Count && SharingViolationRetry.IsSharingViolation(exception))
			{
				// Another program holds one of the files; it usually lets go within a second.
			}

			_wait(_delays[attempt]);
		}
	}
}
