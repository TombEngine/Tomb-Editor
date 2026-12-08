using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;
using TombIDE.Core.Recents;

namespace TombIDE.Presentation.Shell.Switcher;

/// <summary>
/// A row of the list of the logo button for a recent project that is not open: the icon of its game, its name, the badge of its engine, and its folder in a muted column. Choosing it opens the project.
/// </summary>
public sealed class SwitcherRecentViewModel : SwitcherEntry
{
	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="project">The recent project.</param>
	/// <param name="summary">What its project file says about it.</param>
	/// <param name="shell">The shell that opens the project.</param>
	public SwitcherRecentViewModel(RecentProject project, RecentProjectSummary summary, ShellViewModel shell)
	{
		ProjectFile = project.ProjectFile;
		Name = summary.Name;
		EngineName = summary.EngineName;
		EngineBadge = summary.LevelBadge;
		Folder = project.Folder;
		LauncherPath = summary.LauncherPath;

		OpenCommand = new AsyncRelayCommand(async () => await shell.OpenProjectAsync(project.ProjectFile));
	}

	/// <summary>Gets the path of the project file.</summary>
	public string ProjectFile { get; }

	/// <summary>Gets the name of the project.</summary>
	public string Name { get; }

	/// <summary>Gets the display name of its engine, or <see langword="null"/>.</summary>
	public string? EngineName { get; }

	/// <summary>Gets the name of the picture of the badge of its engine, or <see langword="null"/> for a project whose file cannot be read.</summary>
	public string? EngineBadge { get; }

	/// <summary>Gets the program that starts the game of the project, whose icon the row shows (the logo when it has none), or <see langword="null"/>.</summary>
	public string? LauncherPath { get; }

	/// <summary>Gets the folder of the project.</summary>
	public string Folder { get; }

	/// <summary>Opens the project and brings it to the front.</summary>
	public ICommand OpenCommand { get; }

	/// <inheritdoc/>
	public override bool IsSelectable => true;

	/// <inheritdoc/>
	public override ICommand? Command => OpenCommand;
}
