using System;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Icons;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Makes the items of the row menus of the Script Catalog (the pane and the table tab), so the two menus build an item the same way.
/// </summary>
internal static class CatalogMenuItems
{
	/// <summary>
	/// Creates a menu item with an icon that runs an action when it is clicked.
	/// </summary>
	/// <param name="header">The text of the item.</param>
	/// <param name="action">What the item does.</param>
	/// <param name="icon">The icon, by default the one of the copy items (<see cref="CatalogMenuIcons.Copy"/>).</param>
	/// <returns>The item.</returns>
	public static MenuItem Create(string header, Action action, string icon = CatalogMenuIcons.Copy)
	{
		var item = new MenuItem { Header = header, Icon = new SvgIconImage { Icon = icon } };

		item.Click += (_, _) => action();

		return item;
	}
}
