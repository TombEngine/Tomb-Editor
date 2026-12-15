using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// The text of the header of a menu item without its access key mark: the catalog writes an underscore before the access key (<c>_File</c>), and a doubled underscore is a literal one.
/// </summary>
internal static partial class MenuHeader
{
	[GeneratedRegex("_(.)", RegexOptions.CultureInvariant)]
	private static partial Regex Mark();

	/// <summary>
	/// Gets the header as it reads, without the mark of the access key.
	/// </summary>
	/// <param name="header">The <c>Header</c> of a menu item.</param>
	/// <returns>The plain text.</returns>
	public static string Of(object? header)
		=> header is string text ? Mark().Replace(text, "$1") : string.Empty;

	/// <summary>
	/// Lists the items of a menu that show: a command that its document cannot run is written as an item too, and hidden.
	/// </summary>
	/// <param name="menu">The menu bar or a menu item.</param>
	/// <returns>The visible menu items, in order, without the separators.</returns>
	public static IEnumerable<MenuItem> Shown(ItemsControl menu)
		=> menu.Items.OfType<MenuItem>().Where(static item => item.Visibility == Visibility.Visible);

	/// <summary>
	/// Lists the visible items of a menu and of its submenus, whatever the depth.
	/// </summary>
	/// <param name="menu">The menu bar or a menu item.</param>
	/// <returns>The visible menu items.</returns>
	public static IEnumerable<MenuItem> ShownDeep(ItemsControl menu)
		=> Shown(menu).SelectMany(static item => ShownDeep(item).Prepend(item));

	/// <summary>
	/// Gets the access key that the header marks, or <see langword="null"/> when it marks none.
	/// </summary>
	/// <param name="header">The <c>Header</c> of a menu item.</param>
	/// <returns>The character after the first single underscore.</returns>
	public static char? KeyOf(object? header)
	{
		if (header is not string text)
			return null;

		string unmarked = text.Replace("__", string.Empty, StringComparison.Ordinal);
		int mark = unmarked.IndexOf('_', StringComparison.Ordinal);

		return mark >= 0 && mark + 1 < unmarked.Length ? unmarked[mark + 1] : null;
	}
}
