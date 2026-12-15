using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Windows.Input;
using TombIDE.Core.Engines;

namespace TombIDE.Presentation.Game;

/// <summary>
/// One shape in the menu of the screen shape chip (design U16): the shape, and what the game uses on a screen of it ("legal.webp, cropped at the sides").
/// </summary>
public sealed class ShapeMenuItemViewModel : ObservableObject
{
	/// <summary>
	/// Creates the item.
	/// </summary>
	/// <param name="shape">The shape.</param>
	/// <param name="detail">What the game uses on a screen of this shape.</param>
	/// <param name="isChosen">Whether the previews show this shape now.</param>
	/// <param name="isExtra">Whether the shape is a folder of versions that the page does not offer but the game uses (a <c>5x4</c> folder).</param>
	/// <param name="selectCommand">Chooses the shape for every preview of the page.</param>
	public ShapeMenuItemViewModel(ScreenShape shape, string detail, bool isChosen, bool isExtra, ICommand selectCommand)
	{
		Shape = shape;
		Detail = detail;
		IsChosen = isChosen;
		IsExtra = isExtra;
		SelectCommand = selectCommand;
	}

	/// <summary>Gets the shape.</summary>
	public ScreenShape Shape { get; }

	/// <summary>Gets the name of the shape: <c>16:9</c>.</summary>
	public string Name => Shape.Name;

	/// <summary>Gets what the game uses on a screen of this shape.</summary>
	public string Detail { get; }

	/// <summary>Gets a value indicating whether the previews show this shape now.</summary>
	public bool IsChosen { get; }

	/// <summary>Gets a value indicating whether the shape is listed only because the project has a folder of versions for it.</summary>
	public bool IsExtra { get; }

	/// <summary>Chooses the shape.</summary>
	public ICommand SelectCommand { get; }
}

/// <summary>
/// The menu of the screen shape chip of a slot (design U16, U17): the shapes with what the game uses on each, a note about the rule, and, for the chosen shape of a game that has versions of
/// pictures, Add a Version, Replace the Version and Remove the Version.
/// </summary>
public sealed class ShapeMenuViewModel : ObservableObject
{
	/// <summary>
	/// Creates the menu.
	/// </summary>
	/// <param name="chosen">The shape that the previews show.</param>
	/// <param name="items">The shapes.</param>
	/// <param name="note">The one line that explains the rule of the game.</param>
	/// <param name="addVersionText">The text of the command that adds or replaces the version of the chosen shape, or an empty text when the slot has no versions.</param>
	/// <param name="addVersionCommand">Asks for the picture of the version.</param>
	/// <param name="removeVersionText">The text of the command that removes the version of the chosen shape, or an empty text when there is none to remove.</param>
	/// <param name="removeVersionCommand">Removes the version.</param>
	public ShapeMenuViewModel(
		ScreenShape chosen,
		IReadOnlyList<ShapeMenuItemViewModel> items,
		string note,
		string addVersionText,
		ICommand addVersionCommand,
		string removeVersionText,
		ICommand removeVersionCommand)
	{
		Chosen = chosen;
		Items = items;
		Note = note;
		AddVersionText = addVersionText;
		AddVersionCommand = addVersionCommand;
		RemoveVersionText = removeVersionText;
		RemoveVersionCommand = removeVersionCommand;
	}

	/// <summary>Gets the shape that the previews show; its name is the text of the chip.</summary>
	public ScreenShape Chosen { get; }

	/// <summary>Gets the text of the chip: <c>16:9</c>.</summary>
	public string ChipText => Chosen.Name;

	/// <summary>Gets the shapes, with what the game uses on each.</summary>
	public IReadOnlyList<ShapeMenuItemViewModel> Items { get; }

	/// <summary>Gets the line that explains the rule of the game.</summary>
	public string Note { get; }

	/// <summary>Gets the text of Add a 4:3 Version... or Replace the 4:3 Version...; empty for a slot that has no versions.</summary>
	public string AddVersionText { get; }

	/// <summary>Gets a value indicating whether the menu adds or replaces versions.</summary>
	public bool HasAddVersion => AddVersionText.Length > 0;

	/// <summary>Asks for the picture of the version of the chosen shape.</summary>
	public ICommand AddVersionCommand { get; }

	/// <summary>Gets the text of Remove the 4:3 Version; empty when the chosen shape has no version.</summary>
	public string RemoveVersionText { get; }

	/// <summary>Gets a value indicating whether the menu removes a version.</summary>
	public bool HasRemoveVersion => RemoveVersionText.Length > 0;

	/// <summary>Removes the version of the chosen shape.</summary>
	public ICommand RemoveVersionCommand { get; }
}
