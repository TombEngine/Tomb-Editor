using System;
using System.Threading;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// The one NG Center build that runs at a time in the process (plan step 8.1). NG Center is a program of the IDE that works inside one folder: the build copies the script folder
/// of the project to <c>TIDE\NGC\VGE\Script</c>, NG Center reads the plugin scripts that lie next to it, and the compiler log and the compiled files are read from the same folder
/// afterwards. A host that has several projects open at once can start two builds at once; they would clear each other's copy and read each other's log.
/// </summary>
internal static class NgCenterGate
{
	private static readonly SemaphoreSlim s_gate = new(1, 1);

	/// <summary>
	/// Waits for the build that runs now, if any, and takes the turn.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The turn, which the caller disposes when the build and the reading of its log are done.</returns>
	public static IDisposable Enter(CancellationToken cancellationToken)
	{
		s_gate.Wait(cancellationToken);

		return new Turn();
	}

	private sealed class Turn : IDisposable
	{
		private int _isReleased;

		public void Dispose()
		{
			if (Interlocked.Exchange(ref _isReleased, 1) == 0)
				_ = s_gate.Release();
		}
	}
}
