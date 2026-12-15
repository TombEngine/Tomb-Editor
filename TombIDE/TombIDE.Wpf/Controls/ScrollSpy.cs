using System.Collections.Generic;

namespace TombIDE.Wpf.Controls;

/// <summary>
/// The rule of the scroll spy of the Game page (design U01): the jump bar underlines the section whose title is nearest the top of the viewport. A section is the current one from the moment
/// its title is within a small slack of the top; at the very bottom of the page the last section is the current one, so that a short last section can be reached.
/// </summary>
public static class ScrollSpy
{
	/// <summary>How far under the top of the viewport a title may be and still count as the one in view.</summary>
	public const double Slack = 48;

	/// <summary>
	/// Finds the section that is in view.
	/// </summary>
	/// <param name="sections">The sections, from the top of the page down, each with the offset of its title from the top of the content.</param>
	/// <param name="offset">The vertical offset of the viewport.</param>
	/// <param name="isAtBottom">Whether the viewport is scrolled to the end of the content.</param>
	/// <returns>The id of the section, or <see langword="null"/> when there is none.</returns>
	public static string? FindCurrent(IReadOnlyList<(string Id, double Top)> sections, double offset, bool isAtBottom)
	{
		if (sections.Count == 0)
			return null;

		if (isAtBottom && offset > 0)
			return sections[^1].Id;

		string current = sections[0].Id;

		foreach ((string id, double top) in sections)
		{
			if (top <= offset + Slack)
				current = id;
		}

		return current;
	}
}
