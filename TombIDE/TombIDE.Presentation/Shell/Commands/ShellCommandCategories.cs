using System;
using System.Collections.Generic;

namespace TombIDE.Presentation.Shell.Commands;

/// <summary>
/// The categories of the commands of the shell. Each is the name of a text in <c>Shell.Commands.Categories</c> of <c>TombIDE.json</c>; <see cref="Order"/> is the order in which the list of
/// keyboard shortcuts shows the groups.
/// </summary>
public static class ShellCommandCategories
{
	/// <summary>Opening, creating, switching and closing projects, and leaving the program.</summary>
	public const string Project = "Project";

	/// <summary>Moving between pages, projects and commands.</summary>
	public const string Navigation = "Navigation";

	/// <summary>Running the game of the project.</summary>
	public const string Game = "Game";

	/// <summary>The levels of the Level Manager: open, rename, remove, reorder, build.</summary>
	public const string Levels = "Levels";

	/// <summary>The plugins of the Plugin Manager: install, refresh, open the folder, remove, download more.</summary>
	public const string Plugins = "Plugins";

	/// <summary>Updates, the keyboard shortcuts and About.</summary>
	public const string Help = "Help";

	/// <summary>Gets the categories in the order that the groups of the list of shortcuts have.</summary>
	public static IReadOnlyList<string> Order { get; } = [Project, Navigation, Game, Levels, Plugins, Help];

	/// <summary>
	/// Gets the place of a category in <see cref="Order"/>.
	/// </summary>
	/// <param name="category">The category.</param>
	/// <returns>The place, or <c>-1</c> when the category is not in the list.</returns>
	public static int GetOrder(string category)
	{
		for (int i = 0; i < Order.Count; i++)
		{
			if (string.Equals(Order[i], category, StringComparison.Ordinal))
				return i;
		}

		return -1;
	}
}
