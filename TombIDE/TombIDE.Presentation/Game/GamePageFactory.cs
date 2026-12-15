using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The Game page, the mode of the sidebar that follows the Plugin Manager (plan step 8.2, design U13). The page is made once for a session when the session has started, and kept for as long
/// as the session is open, so that the number of its problems is in the status bar without a visit to the page.
/// </summary>
/// <param name="services">What the page needs from the application.</param>
public sealed class GamePageFactory(GameServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.Game;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.Modes.Game.Title";

	/// <inheritdoc/>
	public string? SidebarLabelKey => "TombIDE.Shell.Modes.Game.Label";

	/// <inheritdoc/>
	public string? IconKey => "Misc/ide-game";

	/// <inheritdoc/>
	public bool IsPreparedAtStart => true;

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new GamePageViewModel(session, services);
}
