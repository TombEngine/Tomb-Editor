using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Hosting;

namespace TombIDE.ScriptingStudio.Workbench;

/// <summary>
/// The startup step that builds the workbench window and hands it to the host, which swaps its placeholder for it. It runs after the steps
/// that the window needs (the settings are read, the commands are registered).
/// </summary>
internal sealed class WorkbenchStartup(WorkbenchFactory factory, ProjectScope scope) : IStudioStartupStep
{
	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Window;

	/// <inheritdoc/>
	public async Task StartAsync(CancellationToken cancellationToken)
	{
		WorkbenchView view = await factory.CreateAsync(cancellationToken).ConfigureAwait(true);

		scope.SetContent(view);
	}
}
