using Nickelony.CodeKit.Editor.AutoClosing;

namespace TombLib.Scripting.Wpf.Editing;

/// <summary>
/// Which kinds of auto-closing pair an editor closes. The switches narrow the pairs of the language configuration: a language
/// whose configuration has no pair for a bracket closes nothing for it, whatever the switch says.
/// </summary>
/// <param name="Parentheses">Whether <c>(</c> is closed with <c>)</c>.</param>
/// <param name="Braces">Whether <c>{</c> is closed with <c>}</c>.</param>
/// <param name="Brackets">Whether <c>[</c> is closed with <c>]</c>.</param>
/// <param name="Quotes">Whether a quote is closed with the same quote.</param>
public sealed record ScriptAutoClosingSwitches(bool Parentheses = true, bool Braces = true, bool Brackets = true, bool Quotes = true)
{
	/// <summary>
	/// Tells whether the editor closes a pair of the language configuration.
	/// </summary>
	/// <param name="pair">The pair.</param>
	/// <returns><see langword="false"/> when the switch of its kind is off; a pair of another kind (angle brackets) is not switched.</returns>
	public bool IsEnabled(AutoClosingPair pair)
	{
		if (pair.Kind == AutoClosingPairKind.Quote)
			return Quotes;

		return pair.Open switch
		{
			"(" => Parentheses,
			"{" => Braces,
			"[" => Brackets,
			_ => true
		};
	}
}
