using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// The region of the title bar (steps 4.2a and 4.2b): the logo switcher with the open projects, Launch Game, Help, the Command Center and Back and Forward. The region has the title
/// and the list of projects that the switcher shows; the steps add their commands here.
/// </summary>
public sealed class TitleBarViewModel : ObservableObject
{
	private readonly ShellViewModel _shell;

	/// <summary>
	/// Creates the region.
	/// </summary>
	/// <param name="shell">The shell that the region belongs to.</param>
	public TitleBarViewModel(ShellViewModel shell)
	{
		_shell = shell;
		_shell.PropertyChanged += OnShellPropertyChanged;
	}

	/// <summary>Gets the title of the window.</summary>
	public string Title => _shell.WindowTitle;

	/// <summary>Gets the open projects, for the list of the logo switcher.</summary>
	public ReadOnlyObservableCollection<ProjectSessionViewModel> Projects => _shell.Sessions;

	/// <summary>Gets the project in front, or <see langword="null"/> when the start page is shown.</summary>
	public ProjectSessionViewModel? ActiveSession => _shell.ActiveSession;

	private void OnShellPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == nameof(ShellViewModel.WindowTitle))
			OnPropertyChanged(nameof(Title));
		else if (e.PropertyName == nameof(ShellViewModel.ActiveSession))
			OnPropertyChanged(nameof(ActiveSession));
	}
}
