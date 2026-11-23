using ICSharpCode.AvalonEdit.Highlighting;
using System.Windows.Media;

namespace TombLib.Tests;

/// <summary>
/// Reads the colours that the legacy regex highlighters gave their rules, so a test can tell whether a scheme colour was parsed.
/// </summary>
internal static class LegacyHighlightingProbe
{
	/// <summary>
	/// Tells whether any rule of the rule set colours its text with the given colour.
	/// </summary>
	/// <param name="ruleSet">The rule set of a highlighter.</param>
	/// <param name="color">The colour to look for.</param>
	/// <returns><see langword="true"/> when a rule has that foreground.</returns>
	public static bool HasForeground(HighlightingRuleSet ruleSet, Color color)
		=> ruleSet.Rules.Any(rule => rule.Color?.Foreground?.GetBrush(null) is SolidColorBrush brush && brush.Color == color);
}
