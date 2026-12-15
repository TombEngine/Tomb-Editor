namespace TombIDE.Presentation.Shell.Pages;

/// <summary>
/// The page that every session has before the modes of the sidebar exist (step 4.3): an empty page with the name of the project.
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
