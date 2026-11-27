namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// Makes the page of a session for an id. The shell asks every registered factory, so a new mode or sub-page is one class and one registration, and the navigation history only
/// holds ids. The first registered factory makes the page that a new session starts on.
/// </summary>
public interface ISessionPageFactory
{
	/// <summary>Gets the id of the page, which is what <see cref="Navigation.NavigationEntry.PageId"/> holds.</summary>
	string Id { get; }

	/// <summary>Gets the key of the title of the page, which the tooltip of Back and Forward names ("Back to Level Manager") and which the heading of the page shows.</summary>
	string TitleKey { get; }

	/// <summary>Gets the key of the picture of the page: the picture of its mode in the sidebar and in the Command Center, or <see langword="null"/> for a page that has none.</summary>
	string? IconKey => null;

	/// <summary>Gets the key of the short label under the tile of the mode in the sidebar ("Levels"); the title of the page when it has none.</summary>
	string? SidebarLabelKey => TitleKey;

	/// <summary>Gets the id of the mode that the page belongs to: its own id for a mode, the id of the mode that opens it for a sub-page (the Level Manager for Publish and New Level).</summary>
	string ModeId => Id;

	/// <summary>Gets a value indicating whether the page is a mode of the sidebar (Level Manager, Script) and not a sub-page that a mode opens (Publish, New Level).</summary>
	bool IsModePage => true;

	/// <summary>
	/// Tells whether the project can show the page: the Plugin Manager is for the engines that have plugins.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns><see langword="true"/> when the page is offered for the project.</returns>
	bool IsAvailableFor(ProjectSessionViewModel session) => true;

	/// <summary>
	/// Creates the page for a session. The session keeps the page for as long as it is open, so the page is made once.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <returns>The page.</returns>
	ShellPageViewModel Create(ProjectSessionViewModel session);
}
