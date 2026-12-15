using CommunityToolkit.Mvvm.Input;
using System;
using System.Windows.Input;
using TombIDE.Core.Settings;

namespace TombIDE.Presentation.Shell.Sidebar;

/// <summary>
/// A program shortcut of the sidebar ([SHELL-SHORTCUTS]): the icon of the program in 28 px, and its name as the tooltip. Choosing it starts the program. A shortcut of the user can be removed
/// and dragged to another place; the FLEP shortcut of a project that has FLEP is fixed at the top.
/// </summary>
public sealed class SidebarShortcutViewModel
{
	/// <summary>
	/// Creates the shortcut.
	/// </summary>
	/// <param name="path">The program.</param>
	/// <param name="isFlep">Whether it is the FLEP shortcut of the project, which is not part of the list that the user keeps.</param>
	/// <param name="launch">Starts the program.</param>
	/// <param name="remove">Takes the shortcut off the list, or <see langword="null"/> for FLEP.</param>
	public SidebarShortcutViewModel(string path, bool isFlep, Action<SidebarShortcutViewModel> launch, Action<SidebarShortcutViewModel>? remove)
	{
		Path = path;
		IsFlep = isFlep;
		Name = isFlep ? "FLEP" : SidebarShortcutRules.GetDisplayName(path);

		LaunchCommand = new RelayCommand(() => launch(this));
		RemoveCommand = new RelayCommand(() => remove?.Invoke(this), () => remove is not null);
	}

	/// <summary>Gets the full path of the program.</summary>
	public string Path { get; }

	/// <summary>Gets a value indicating whether it is the FLEP shortcut of the project.</summary>
	public bool IsFlep { get; }

	/// <summary>Gets the name of the program, which is the tooltip.</summary>
	public string Name { get; }

	/// <summary>Gets a value indicating whether the user can remove or drag the shortcut: it is a shortcut of the user's list and not FLEP.</summary>
	public bool IsEditable => !IsFlep;

	/// <summary>Starts the program.</summary>
	public ICommand LaunchCommand { get; }

	/// <summary>Takes the shortcut off the list (the context menu of the shortcut).</summary>
	public ICommand RemoveCommand { get; }
}
