namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The page of a session in a shell that registers no mode page: an empty page with the name of the project. The application registers its mode pages and does not use it.
/// </summary>
public sealed class EmptySessionPageViewModel : ShellPageViewModel
{
	/// <summary>
	/// Creates the page.
	/// </summary>
	/// <param name="session">The session that the page is for.</param>
	public EmptySessionPageViewModel(ProjectSessionViewModel session)
	{
		Session = session;
		Title = session.Name;
	}

	/// <summary>Gets the session that the page is for.</summary>
	public ProjectSessionViewModel Session { get; }
}
