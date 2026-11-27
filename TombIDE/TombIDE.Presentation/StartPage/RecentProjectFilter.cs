using System;

namespace TombIDE.Presentation.StartPage;

/// <summary>
/// The rule of the filter of the recent projects, for the start page and the switcher of the shell: a project matches when the text is in its name or in its folder, without regard to case.
/// </summary>
internal static class RecentProjectFilter
{
	/// <summary>
	/// Tells whether a project matches a filter.
	/// </summary>
	/// <param name="name">The name of the project.</param>
	/// <param name="folder">The folder (or the path) of the project.</param>
	/// <param name="filter">The text that the user typed; an empty one matches every project.</param>
	/// <returns><see langword="true"/> when the filter is empty or is a part of the name or of the folder.</returns>
	public static bool Matches(string name, string folder, string filter)
		=> filter.Length == 0
			|| name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
			|| folder.Contains(filter, StringComparison.CurrentCultureIgnoreCase);
}
