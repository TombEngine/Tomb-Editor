using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Threading;

namespace TombLib.Scripting.Building;

/// <summary>
/// The turn on a folder of NG Center: one NG Center build at a time, and no other write of the plugin scripts in that folder while a build runs. NG Center is a program of the
/// IDE that works inside one folder: the build copies the script folder of the project to <c>TIDE\NGC\VGE\Script</c>, NG Center reads the plugin scripts that lie next to it, and the compiler
/// log and the compiled files are read from the same folder afterwards. A host that has several projects open at once can start two builds at once, and so can two processes of one installation
/// (an earlier TombIDE release and this one can run side by side, and this one runs once for each configuration folder); they would clear each other's copy and read each other's log. The deploy of the
/// Plugin Manager writes the plugin scripts of its project into the same folder, so it takes the turn too. The GameFlow compilers work the same way in <c>TIDE\GFL</c> and <c>TIDE\GF3</c>, and
/// their builds take the turn on that folder.
/// </summary>
/// <remarks>
/// The turn is a <see cref="CrossProcessGate"/> of the Toolkit, a named mutex of the Windows session named after the folder, so it holds across processes, and a process that is killed
/// during a build gives it back (the next build finds it abandoned, takes it, and stages the folder again before NG Center runs). A mutex belongs to the thread that took it: the turn is
/// taken and given back by the same thread, which the synchronous build and the deploy do. The prefix of the name is part of the contract with earlier TombIDE releases: both must use
/// the same name for the same folder, so it must not change.
/// </remarks>
public static class NgCenterGate
{
	private const string NamePrefix = "TombIDE.NgCenter";

	/// <summary>
	/// Waits for the build or the deploy that works in the folder now, in this process or in another one, and takes the turn.
	/// </summary>
	/// <param name="ngCenterFolder">The folder of NG Center, or of a GameFlow compiler.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The turn, which the thread that took it disposes when its work in the folder is done.</returns>
	/// <exception cref="OperationCanceledException">The wait was canceled.</exception>
	public static IDisposable Enter(string ngCenterFolder, CancellationToken cancellationToken)
		=> new CrossProcessGate(NameFor(ngCenterFolder)).Enter(cancellationToken);

	/// <summary>
	/// Gets the name of the turn of a folder: the same for every way of writing the path of the folder, and for every process of the Windows session.
	/// </summary>
	/// <param name="ngCenterFolder">The folder of NG Center.</param>
	/// <returns>The name of the mutex.</returns>
	public static string NameFor(string ngCenterFolder)
		=> CrossProcessGate.NameForPath(NamePrefix, ngCenterFolder);
}
