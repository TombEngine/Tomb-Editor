using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.EngineUpdate;

/// <summary>
/// The Update Engine page, a sub-page of the Level Manager that the engine item of the status bar and the notice of the Level Manager open. A visit starts with a fresh reading of the state of the engine.
/// </summary>
/// <param name="services">What the pages of the Level Manager need from the application.</param>
public sealed class UpdateEnginePageFactory(LevelManagerServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.UpdateEngine;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.EngineUpdate.Title";

	/// <inheritdoc/>
	public string ModeId => ShellPageIds.Levels;

	/// <inheritdoc/>
	public bool IsModePage => false;

	/// <inheritdoc/>
	public bool IsReusable => false;

	/// <inheritdoc/>
	public bool IsAvailableFor(ProjectSessionViewModel session)
		=> services.EngineStatus.For(session).CanOpenUpdatePage;

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new UpdateEnginePageViewModel(session, services);
}
