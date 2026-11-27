using CommunityToolkit.Mvvm.ComponentModel;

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
/// What the main region shows while no project is in front: the host of the start pages (phase 5). The pages are not built yet, so each shows a placeholder under its heading; the start
/// page, New Project and Import Project replace them in phase 5.
/// </summary>
public sealed class StartPageHostViewModel : ObservableObject
{
	private StartPageKind _kind;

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
		=> Kind = kind;
}
