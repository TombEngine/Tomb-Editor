using Nickelony.Toolkit.EditorGroups;
using System.Collections.Generic;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// Helpers for the lists of tabs of a group.
/// </summary>
internal static class EditorTabLists
{
	/// <summary>
	/// Gets the place of a tab in a list.
	/// </summary>
	/// <param name="tabs">The tabs of a group.</param>
	/// <param name="tab">The tab.</param>
	/// <returns>The index, or <c>-1</c> when the list does not hold the tab.</returns>
	public static int IndexOf(IReadOnlyList<EditorTab> tabs, EditorTab tab)
	{
		for (int i = 0; i < tabs.Count; i++)
		{
			if (ReferenceEquals(tabs[i], tab))
				return i;
		}

		return -1;
	}
}
