using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// The one NG Center build that runs at a time in a folder of NG Center (plan step 8.1). NG Center is a program of the IDE that works inside one folder: the build copies the script folder
/// of the project to <c>TIDE\NGC\VGE\Script</c>, NG Center reads the plugin scripts that lie next to it, and the compiler log and the compiled files are read from the same folder
/// afterwards. A host that has several projects open at once can start two builds at once, and so can two processes of one installation (the old and the new TombIDE run side by side, and
/// the new one runs once for each configuration folder); they would clear each other's copy and read each other's log.
/// </summary>
/// <remarks>
/// The turn is a <see cref="CrossProcessGate"/> of the Toolkit, a named mutex of the Windows session named after the folder, so it holds across processes, and a process that is killed
/// during a build gives it back (the next build finds it abandoned, takes it, and stages the folder again before NG Center runs). A mutex belongs to the thread that took it: the turn is
/// taken and given back by the same thread, which the synchronous build does. The prefix of the name is part of the contract between the old and the new TombIDE: both must use the same
/// name for the same folder, so it must not change.
/// </remarks>
internal static class NgCenterGate
{
	private const string NamePrefix = "TombIDE.NgCenter";

	/// <summary>
	/// Waits for the build that runs now in the folder, in this process or in another one, and takes the turn.
	/// </summary>
	/// <param name="ngCenterFolder">The folder of NG Center that the build works in.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The turn, which the thread that took it disposes when the build and the reading of its log are done.</returns>
	/// <exception cref="OperationCanceledException">The wait was canceled.</exception>
	public static IDisposable Enter(string ngCenterFolder, CancellationToken cancellationToken)
		=> new CrossProcessGate(NameFor(ngCenterFolder)).Enter(cancellationToken);

	/// <summary>
	/// Gets the name of the turn of a folder: the same for every way of writing the path of the folder, and for every process of the Windows session.
	/// </summary>
	/// <param name="ngCenterFolder">The folder of NG Center.</param>
	/// <returns>The name of the mutex.</returns>
	internal static string NameFor(string ngCenterFolder)
		=> CrossProcessGate.NameForPath(NamePrefix, ngCenterFolder);
}
