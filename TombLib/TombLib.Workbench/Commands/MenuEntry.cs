namespace TombLib.Workbench.Commands;

/// <summary>
/// One row of a menu table: which command stands in which menu, and in which group of it. The rows of a table are in the order of the menus and of the items.
/// </summary>
/// <param name="CommandId">
/// The id of the command, or the start of the ids of a family of commands followed by <c>*</c> (<c>view.layout.user.*</c>); a family keeps the order in which its commands are registered.
/// </param>
/// <param name="Path">The menu, or the path of a submenu whose names a slash separates (<c>View/Appearance</c>).</param>
/// <param name="Group">
/// The group of the row inside its top-level menu: a divider is drawn where the group changes between two successive rows of the menu (the rows of its submenus count), and the numbers need only differ.
/// </param>
public sealed record MenuEntry(string CommandId, string Path, int Group = 0);
