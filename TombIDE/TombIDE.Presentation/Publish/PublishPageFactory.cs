using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.Publish;

/// <summary>
/// The Publish page, a sub-page of the Level Manager. A visit starts with a form of its own: the README is empty and the list of what the archive contains is made again.
/// </summary>
/// <param name="services">What the pages of the Level Manager need from the application.</param>
public sealed class PublishPageFactory(LevelManagerServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.Publish;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.Publish.Title";

	/// <inheritdoc/>
	public string ModeId => ShellPageIds.Levels;

	/// <inheritdoc/>
	public bool IsModePage => false;

	/// <inheritdoc/>
	public bool IsReusable => false;

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new PublishPageViewModel(session, services);
}
