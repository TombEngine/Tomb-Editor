using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A step of the project scope that runs when the studio stops, after the startup steps ended and before the window and the scope go, so it
/// still sees the live state (open tabs, the arrangement of the dock). It is how the studio saves what it remembers between sessions.
/// </summary>
/// <remarks>
/// The host runs the steps in registration order, awaits each, and logs a step that fails (the next steps still run): a failing save must
/// not keep the application from closing.
/// </remarks>
public interface IStudioStopStep
{
	/// <summary>
	/// Runs the step.
	/// </summary>
	/// <param name="cancellationToken">A token that is never canceled today; it is here so a step awaits like every other call.</param>
	/// <returns>A task that completes when the step is done.</returns>
	Task StopAsync(CancellationToken cancellationToken);
}
