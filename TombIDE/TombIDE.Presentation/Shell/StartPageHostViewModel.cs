using CommunityToolkit.Mvvm.ComponentModel;
using TombIDE.Presentation.StartPage;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The pages of the start host.
/// </summary>
public enum StartPageKind
{
	/// <summary>The start page: the open and recent projects (step 5.1).</summary>
	Home,

	/// <summary>The page that creates a new project (steps 5.2).</summary>
	NewProject,

	/// <summary>The page that imports a game folder as a project (step 5.3).</summary>
	ImportProject
}

/// <summary>
/// What the main region shows while no project is in front: the host of the start pages (phase 5). The start page is built (step 5.1); New Project and Import Project show a placeholder under
/// their heading until steps 5.2 and 5.3 replace it.
/// </summary>
public sealed class StartPageHostViewModel : ObservableObject
{
	private StartPageKind _kind;

	/// <summary>
	/// Creates the host.
	/// </summary>
	/// <param name="home">The start page.</param>
	public StartPageHostViewModel(StartPageViewModel home)
		=> Home = home;

	/// <summary>Gets the start page: the open and recent projects.</summary>
	public StartPageViewModel Home { get; }

	/// <summary>
	/// Connects the pages of the host to the shell.
	/// </summary>
	/// <param name="shell">The shell.</param>
	internal void Attach(ShellViewModel shell)
		=> Home.Attach(shell);

	/// <summary>Gets the page that the host shows.</summary>
	public StartPageKind Kind
	{
		get => _kind;
		private set => SetProperty(ref _kind, value);
	}

	/// <summary>
	/// Shows a page of the host.
	/// </summary>
	/// <param name="kind">The page.</param>
	public void Show(StartPageKind kind)
	{
		Kind = kind;

		// The page of the projects is read again each time it is shown: a project file may be gone, or another process may have changed the list.
		if (kind == StartPageKind.Home)
			_ = Home.RefreshAsync();
	}
}
