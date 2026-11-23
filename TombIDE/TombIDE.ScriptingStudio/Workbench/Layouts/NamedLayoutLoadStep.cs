using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Workbench.Layouts;

/// <summary>
/// The startup step that reads the file of the named layouts and makes the built-in ones, before the commands that list them are registered.
/// The store loads once however many projects open.
/// </summary>
internal sealed class NamedLayoutLoadStep(NamedLayoutStore layouts) : IStudioStartupStep
{
	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Load;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
		=> layouts.LoadAsync(cancellationToken);
}
