namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// Makes the page of a session for an id. The shell asks every registered factory, so a new mode or sub-page is one class and one registration, and the navigation history only
/// holds ids. The first registered factory makes the page that a new session starts on.
/// </summary>
public interface ISessionPageFactory
{
	/// <summary>Gets the id of the page, which is what <see cref="Navigation.NavigationEntry.PageId"/> holds.</summary>
	string Id { get; }

	/// <summary>
	/// Creates the page for a session. The session keeps the page for as long as it is open, so the page is made once.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <returns>The page.</returns>
	ShellPageViewModel Create(ProjectSessionViewModel session);
}
