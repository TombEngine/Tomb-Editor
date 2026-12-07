using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// The Plugin Manager, the mode of the sidebar that the engines with plugins have (design V17). The page is made once for a session and kept for as long as the session is open.
/// </summary>
/// <param name="services">What the page needs from the application.</param>
public sealed class PluginManagerPageFactory(PluginManagerServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.Plugins;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.Modes.Plugins.Title";

	/// <inheritdoc/>
	public string? SidebarLabelKey => "TombIDE.Shell.Modes.Plugins.Label";

	/// <inheritdoc/>
	public string? IconKey => "Misc/ide-plugins";

	/// <inheritdoc/>
	public bool IsAvailableFor(ProjectSessionViewModel session)
		=> session.Features.SupportsPlugins;

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new PluginManagerPageViewModel(session, services);
}
