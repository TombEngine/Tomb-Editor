using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;

namespace TombIDE.Presentation.LevelManager;

/// <summary>
/// What kind of file a resource is: it decides the picture of its row and the program that opens it.
/// </summary>
public enum LevelResourceKind
{
	/// <summary>A texture file.</summary>
	Texture,

	/// <summary>A wad file, which opens in the Wad Tool.</summary>
	Wad,

	/// <summary>An imported geometry file.</summary>
	Geometry
}

/// <summary>
/// A resource file of the selected level in the Resources tab: the file name, the folder it comes from, and "File not found" when it is gone.
/// </summary>
public sealed class LevelResourceViewModel : ObservableObject
{
	/// <summary>
	/// Creates the row.
	/// </summary>
	/// <param name="path">The absolute path of the file.</param>
	/// <param name="kind">What kind of file it is.</param>
	/// <param name="exists">Whether the file is there.</param>
	/// <param name="folderText">The folder the file comes from, as the row shows it, or the "File not found" text when the file is gone.</param>
	public LevelResourceViewModel(string path, LevelResourceKind kind, bool exists, string folderText)
	{
		Path = path;
		Kind = kind;
		Exists = exists;
		FolderText = folderText;
		Name = System.IO.Path.GetFileName(path);
	}

	/// <summary>Gets the absolute path of the file.</summary>
	public string Path { get; }

	/// <summary>Gets what kind of file it is.</summary>
	public LevelResourceKind Kind { get; }

	/// <summary>Gets a value indicating whether the file is there.</summary>
	public bool Exists { get; }

	/// <summary>Gets a value indicating whether the file is gone.</summary>
	public bool IsMissing => !Exists;

	/// <summary>Gets the name of the file.</summary>
	public string Name { get; }

	/// <summary>Gets the text after the name: the folder the file comes from, or "File not found".</summary>
	public string FolderText { get; }
}

/// <summary>
/// A group of the Resources tab ("Textures (3)"): a plain tree row with a chevron, over its files.
/// </summary>
public sealed class LevelResourceGroupViewModel : ObservableObject
{
	private bool _isExpanded = true;

	/// <summary>
	/// Creates the group.
	/// </summary>
	/// <param name="title">The title of the group ("Textures").</param>
	/// <param name="items">The files of the group.</param>
	public LevelResourceGroupViewModel(string title, IReadOnlyList<LevelResourceViewModel> items)
	{
		Title = title;
		Items = items;
	}

	/// <summary>Gets the title of the group.</summary>
	public string Title { get; }

	/// <summary>Gets the files of the group.</summary>
	public IReadOnlyList<LevelResourceViewModel> Items { get; }

	/// <summary>Gets the number of files of the group, which the tab shows in brackets.</summary>
	public int Count => Items.Count;

	/// <summary>Gets or sets a value indicating whether the files of the group are shown.</summary>
	public bool IsExpanded
	{
		get => _isExpanded;
		set => SetProperty(ref _isExpanded, value);
	}
}

/// <summary>
/// A program of the sidebar in the menu of a resource: "Open with" and its name.
/// </summary>
public sealed class ResourceProgramViewModel
{
	/// <summary>
	/// Creates the entry.
	/// </summary>
	/// <param name="path">The program.</param>
	/// <param name="header">The text of the entry.</param>
	/// <param name="open">Opens a resource with the program.</param>
	public ResourceProgramViewModel(string path, string header, Action<LevelResourceViewModel> open)
	{
		Path = path;
		Header = header;
		OpenCommand = new RelayCommand<LevelResourceViewModel>(resource => open(resource!), static resource => resource is { Exists: true });
	}

	/// <summary>Gets the full path of the program.</summary>
	public string Path { get; }

	/// <summary>Gets the text of the entry.</summary>
	public string Header { get; }

	/// <summary>Opens a resource with the program.</summary>
	public IRelayCommand<LevelResourceViewModel> OpenCommand { get; }
}
