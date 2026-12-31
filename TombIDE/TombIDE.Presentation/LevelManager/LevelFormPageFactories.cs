using System;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// The New Level page, a sub-page of the Level Manager. A visit starts with a form of its own.
/// </summary>
/// <param name="services">What the pages of the Level Manager need from the application.</param>
public sealed class NewLevelPageFactory(LevelManagerServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.NewLevel;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.LevelManager.New.Title";

	/// <inheritdoc/>
	public string ModeId => ShellPageIds.Levels;

	/// <inheritdoc/>
	public bool IsModePage => false;

	/// <inheritdoc/>
	public bool IsReusable => false;

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> new NewLevelPageViewModel(session, services);
}

/// <summary>
/// The Import Level page, a sub-page of the Level Manager. The navigation entry carries the <c>.prj2</c> file that the user picked; a visit starts with a form of its own.
/// </summary>
/// <param name="services">What the pages of the Level Manager need from the application.</param>
public sealed class ImportLevelPageFactory(LevelManagerServices services) : ISessionPageFactory
{
	/// <inheritdoc/>
	public string Id => ShellPageIds.ImportLevel;

	/// <inheritdoc/>
	public string TitleKey => "TombIDE.Shell.LevelManager.Import.Title";

	/// <inheritdoc/>
	public string ModeId => ShellPageIds.Levels;

	/// <inheritdoc/>
	public bool IsModePage => false;

	/// <inheritdoc/>
	public bool IsReusable => false;

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session)
		=> throw new InvalidOperationException("The Import Level page needs the file that is imported.");

	/// <inheritdoc/>
	public ShellPageViewModel Create(ProjectSessionViewModel session, string? argument)
		=> argument is null ? Create(session) : new ImportLevelPageViewModel(session, services, argument);
}
