using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// A step that runs once when the studio of a project is mounted: it reads what the project needs (the settings files, the saved layout).
/// </summary>
/// <remarks>
/// Register it as a scoped service. The host runs the steps stage by stage (<see cref="StudioStage"/>), and in registration order inside a stage, on the UI thread's context without waiting for them
/// (nothing blocks the UI thread, plan section 7): the studio shows defaults until a step finished, and a step announces what it changed through
/// the usual change events. A step that throws is logged and the steps after it still run.
/// </remarks>
public interface IStudioStartupStep
{
	/// <summary>
	/// Gets the stage the step runs in.
	/// </summary>
	StudioStage Stage { get; }

	/// <summary>
	/// Runs the step.
	/// </summary>
	/// <param name="cancellationToken">A token that is canceled when the studio stops.</param>
	/// <returns>A task that completes when the step is done.</returns>
	Task StartAsync(CancellationToken cancellationToken);
}
