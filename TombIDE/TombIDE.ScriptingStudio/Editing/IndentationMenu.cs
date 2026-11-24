using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombLib.Scripting.Wpf.Editor;
using TombLib.WPF.Services.Abstract;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The menu of the indentation item of the status bar: Indent Using Spaces, Indent Using Tabs, Change Tab Size, Detect Indentation from Content, and the two
/// conversions of the text. Built when it opens, so the check marks name what the editor does now.
/// </summary>
/// <param name="indentation">What the entries do.</param>
/// <param name="localization">The texts of the entries.</param>
internal sealed class IndentationMenu(IndentationService indentation, ILocalizationService localization)
{
	/// <summary>
	/// The columns per level that the menu offers; the editor accepts the same range.
	/// </summary>
	public static readonly int[] Sizes = [1, 2, 3, 4, 5, 6, 7, 8];

	/// <summary>
	/// Builds the whole menu for an editor.
	/// </summary>
	/// <param name="view">The editor the entries act on.</param>
	/// <param name="target">The element the menu opens above.</param>
	/// <returns>The menu, closed.</returns>
	public ContextMenu Create(ScriptEditorView view, UIElement target)
	{
		var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Top };
		bool spaces = view.Indentation.InsertSpaces;

		_ = menu.Items.Add(Item("~TombIDE.StatusBar.IndentUsingSpaces", spaces, () => indentation.Use(view, insertSpaces: true, view.Indentation.Size)));
		_ = menu.Items.Add(Item("~TombIDE.StatusBar.IndentUsingTabs", !spaces, () => indentation.Use(view, insertSpaces: false, view.Indentation.Size)));
		_ = menu.Items.Add(CreateSizes(view));
		_ = menu.Items.Add(new Separator());
		_ = menu.Items.Add(Item("~TombIDE.StatusBar.DetectIndentation", isChecked: null, () => indentation.Detect(view)));

		// A conversion changes the text, so it is off for an editor that is read-only.
		bool canEdit = !view.Editor.IsReadOnly;

		_ = menu.Items.Add(Item("~TombIDE.StatusBar.ConvertIndentationToSpaces", isChecked: null, () => _ = indentation.ConvertToSpaces(view), isEnabled: canEdit));
		_ = menu.Items.Add(Item("~TombIDE.StatusBar.ConvertIndentationToTabs", isChecked: null, () => _ = indentation.ConvertToTabs(view), isEnabled: canEdit));

		return menu;
	}

	/// <summary>
	/// Builds the menu that lists only the sizes, for the Change Tab Size command.
	/// </summary>
	/// <param name="view">The editor the entries act on.</param>
	/// <param name="target">The element the menu opens above.</param>
	/// <returns>The menu, closed.</returns>
	public ContextMenu CreateSizeMenu(ScriptEditorView view, UIElement target)
	{
		var menu = new ContextMenu { PlacementTarget = target, Placement = PlacementMode.Top };

		foreach (int size in Sizes)
			_ = menu.Items.Add(CreateSize(view, size));

		return menu;
	}

	private MenuItem CreateSizes(ScriptEditorView view)
	{
		var sizes = new MenuItem { Header = localization["~TombIDE.StatusBar.ChangeTabSize"] };

		foreach (int size in Sizes)
			_ = sizes.Items.Add(CreateSize(view, size));

		return sizes;
	}

	private MenuItem CreateSize(ScriptEditorView view, int size)
		=> Item(size.ToString(CultureInfo.CurrentCulture), view.Indentation.Size == size, () => indentation.Use(view, view.Indentation.InsertSpaces, size), isKey: false);

	// The theme draws a check mark only for an item that can be checked, so an item with a state is checkable; an item that is only a command has no mark.
	private MenuItem Item(string text, bool? isChecked, Action action, bool isKey = true, bool isEnabled = true)
	{
		var item = new MenuItem { Header = isKey ? localization[text] : text, IsCheckable = isChecked is not null, IsChecked = isChecked == true, IsEnabled = isEnabled };

		item.Click += (_, _) => action();

		return item;
	}
}
