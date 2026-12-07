using ICSharpCode.AvalonEdit.Highlighting;
using System.Windows.Media;

namespace TombLib.Tests;

/// <summary>
/// Reads the colors that the legacy regex highlighters gave their rules, so a test can tell whether a scheme color was parsed.
/// </summary>
internal static class LegacyHighlightingProbe
{
	/// <summary>
	/// Tells whether any rule of the rule set colors its text with the given color.
	/// </summary>
	/// <param name="ruleSet">The rule set of a highlighter.</param>
	/// <param name="color">The color to look for.</param>
	/// <returns><see langword="true"/> when a rule has that foreground.</returns>
	public static bool HasForeground(HighlightingRuleSet ruleSet, Color color)
		=> ruleSet.Rules.Any(rule => rule.Color?.Foreground?.GetBrush(null) is SolidColorBrush brush && brush.Color == color);
}
