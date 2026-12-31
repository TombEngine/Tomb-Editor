using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Features.Explorer;

/// <summary>
/// Writes the choices of the File Explorer when the studio stops, so a change made inside the delay of the debounce is not lost.
/// </summary>
internal sealed class ExplorerStopStep(ExplorerViewModel explorer) : IStudioStopStep
{
	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Session;

	/// <inheritdoc/>
	public Task StopAsync(CancellationToken cancellationToken)
		=> explorer.SaveStateAsync();
}
