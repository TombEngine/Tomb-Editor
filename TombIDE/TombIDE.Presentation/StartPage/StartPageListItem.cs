using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Windows.Input;

namespace TombIDE.Presentation.StartPage;

/// <summary>
/// One row of the list of the start page. The list is one flat sequence, so that the arrow keys walk the whole of it and each kind of row has its own template; a group heading is
/// a row that cannot be chosen.
/// </summary>
public abstract class StartPageListItem : ObservableObject
{
	/// <summary>Gets a value indicating whether the row can be chosen.</summary>
	public virtual bool IsSelectable => false;
}

/// <summary>
/// The title of a group of projects: Open projects, Today, Yesterday, This week, Older.
/// </summary>
/// <param name="Title">The title.</param>
public sealed class StartPageGroupHeading(string Title) : StartPageListItem
{
	/// <summary>Gets the title.</summary>
	public string Title { get; } = Title;
}

/// <summary>
/// A project of the list (design V01, V27): its name with the badge of its engine, its folder (or its state), the chips, and the actions of the row. A project that is open is
/// marked; a project whose file is gone is marked as missing and offers Browse, Open Folder and Remove from List only.
/// </summary>
public sealed class StartPageProjectRow : StartPageListItem
{
	/// <summary>The name of the picture of Remove from List.</summary>
	public const string RemoveFromListIconKey = "General/list-remove";

	/// <summary>The name of the picture of Close Project.</summary>
	public const string CloseProjectIconKey = "General/close";

	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="projectFile">The full path of the project file.</param>
	/// <param name="name">The name of the project.</param>
	/// <param name="folder">The folder of the project file.</param>
	/// <param name="lastOpenedUtc">When the project was last opened, or <see langword="null"/>.</param>
	public StartPageProjectRow(string projectFile, string name, string folder, DateTime? lastOpenedUtc)
	{
		ProjectFile = projectFile;
		Name = name;
		Folder = folder;
		LastOpenedUtc = lastOpenedUtc;
	}

	/// <summary>Gets the full path of the project file, which tells the project.</summary>
	public string ProjectFile { get; }

	/// <summary>Gets the name of the project, as the user typed it.</summary>
	public string Name { get; }

	/// <summary>Gets the folder of the project.</summary>
	public string Folder { get; }

	/// <summary>Gets when the project was last opened, or <see langword="null"/> when the list holds no time for it.</summary>
	public DateTime? LastOpenedUtc { get; }

	/// <summary>Gets the display name of the engine, which the badge shows as its tooltip, or <see langword="null"/> when the project file could not be read.</summary>
	public string? EngineName { get; init; }

	/// <summary>Gets the name of the picture of the badge of the engine, or <see langword="null"/>.</summary>
	public string? EngineBadge { get; init; }

	/// <summary>Gets the file whose icon the row shows (the launcher, or the engine executable), or <see langword="null"/>.</summary>
	public string? LauncherPath { get; init; }

	/// <summary>Gets a number that changes when the icon inside the launcher changed, so that the icon of an open project is read again though its path is the same.</summary>
	public int LauncherIconVersion { get; init; }

	/// <summary>Gets a value indicating whether the project file is not there: the row is muted and offers Browse, Open Folder and Remove from List.</summary>
	public bool IsMissing { get; init; }

	/// <summary>Gets a value indicating whether the project is open in a session.</summary>
	public bool IsOpen { get; init; }

	/// <summary>Gets a value indicating whether the project has the legacy project structure (a chip says so; it opens normally).</summary>
	public bool IsLegacyStructure { get; init; }

	/// <summary>Gets a value indicating whether the project is the one in front: the row shows the "Active" mark.</summary>
	public bool IsActive { get; init; }

	/// <summary>Gets a value indicating whether the studio of the open project has unsaved documents.</summary>
	public bool HasUnsavedWork { get; init; }

	/// <summary>Gets the second line of the row: the folder, with the state of an open project in front of it, or the folder with "folder not found" for a missing project.</summary>
	public string Detail { get; init; } = string.Empty;

	/// <summary>Gets the text of the chip after the name ("Active", "Not available", "Legacy project structure"), or an empty text.</summary>
	public string ChipText { get; init; } = string.Empty;

	/// <summary>Gets the tooltip of the chip.</summary>
	public string ChipTooltip { get; init; } = string.Empty;

	/// <summary>Gets the text of the "Active" mark of the project in front, or an empty text.</summary>
	public string ActiveText { get; init; } = string.Empty;

	/// <summary>Gets the tooltip of the Rename Project button.</summary>
	public string RenameTooltip { get; init; } = string.Empty;

	/// <summary>Gets the tooltip of the Open Folder button.</summary>
	public string OpenFolderTooltip { get; init; } = string.Empty;

	/// <summary>Gets the tooltip of the remove button: Remove from List, or Close Project for the project that is open.</summary>
	public string RemoveTooltip { get; init; } = string.Empty;

	/// <summary>Gets the text of the remove item of the context menu: Remove from List, or Close Project for the project that is open.</summary>
	public string RemoveMenuText { get; init; } = string.Empty;

	/// <summary>Gets the name of the picture of the remove button.</summary>
	public string RemoveIconKey { get; init; } = RemoveFromListIconKey;

	/// <summary>Gets the tooltip of the Browse button of a missing project.</summary>
	public string BrowseTooltip { get; init; } = string.Empty;

	/// <summary>Gets the text of the first item of the context menu: Open, Switch to Project for an open project, Browse... for a missing one.</summary>
	public string OpenMenuText { get; init; } = string.Empty;

	/// <summary>Gets the command that opens the project, or switches to it when it is open; for a missing project it browses for it.</summary>
	public ICommand OpenCommand { get; init; } = NoCommand.Instance;

	/// <summary>Gets the command that opens the rename dialog.</summary>
	public ICommand RenameCommand { get; init; } = NoCommand.Instance;

	/// <summary>Gets the command that shows the folder of the project (the nearest folder that exists for a missing project).</summary>
	public ICommand OpenFolderCommand { get; init; } = NoCommand.Instance;

	/// <summary>Gets the command that removes the entry from the list, or closes the project when it is open; the files of the project are not touched.</summary>
	public ICommand RemoveCommand { get; init; } = NoCommand.Instance;

	/// <summary>Gets the command that asks for the folder that a missing project moved to.</summary>
	public ICommand BrowseCommand { get; init; } = NoCommand.Instance;

	/// <inheritdoc/>
	public override bool IsSelectable => true;

	/// <summary>Gets a value indicating whether the row has a Rename Project button: a missing project cannot be renamed.</summary>
	public bool HasRenameButton => !IsMissing;

	private sealed class NoCommand : ICommand
	{
		public static readonly NoCommand Instance = new();

		public event EventHandler? CanExecuteChanged
		{
			add { }
			remove { }
		}

		public bool CanExecute(object? parameter)
			=> false;

		public void Execute(object? parameter)
		{ }
	}
}
