using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Reads the user file and the project file when the studio is mounted, and announces what differs from the defaults.
/// </summary>
/// <remarks>
/// The settings service starts with unloaded stores (the defaults), so creating it never touches the disk on the UI thread; this step
/// reloads both stores, which raises the change event of every setting whose effective value changed.
/// </remarks>
/// <param name="settings">The settings of the project scope.</param>
internal sealed class SettingsLoadStep(ISettings settings) : IStudioStartupStep
{
	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Load;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
		=> settings.ReloadAsync(cancellationToken);
}
