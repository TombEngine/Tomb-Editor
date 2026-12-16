using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The Level Manager, the mode that a new session starts on. It is the first factory that the application registers.
/// </summary>
/// <param name="services">What the pages of the Level Manager need from the application.</param>
public sealed class LevelManagerPageFactory(LevelManagerServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.Levels;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.Modes.Levels.Title";

	/// <inheritdoc/>
	public string? SidebarLabelKey => "TombIDE.Shell.Modes.Levels.Label";

	/// <inheritdoc/>
	public string? IconKey => "Misc/ide-levels";

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new LevelManagerPageViewModel(session, services);
}
