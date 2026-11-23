using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.ScriptingStudio.Automation;

/// <summary>
/// A part of the studio that follows the plugins of the project: the plugin mnemonics of the Script Catalog, the highlighting and the
/// compiler diagnostics (the ClassicScript module).
/// </summary>
/// <remarks>
/// Register it as a scoped service. The request router tells every listener, in registration order, when ProjectMaster reports that the plugins changed.
/// </remarks>
public interface IStudioPluginsListener
{
	/// <summary>
	/// Reads the plugins of the project again.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the work.</param>
	/// <returns>A task that completes when the part has followed the change.</returns>
	Task OnPluginsChangedAsync(CancellationToken cancellationToken);
}
