using Nickelony.CodeKit.LanguageFeatures.Markup;
using System;
using System.Linq;

namespace TombLib.Scripting.UI.Rendering;

/// <summary>
/// Turns server markup into the text a plain text block shows.
/// </summary>
public static class MarkupDisplayText
{
	/// <summary>
	/// Returns the markup value without the code fence lines a server sends around a code sample, or <see langword="null"/> when no
	/// text remains.
	/// </summary>
	/// <param name="markup">The markup to show.</param>
	public static string? ToPlainText(MarkupContent? markup)
	{
		if (markup is null || string.IsNullOrWhiteSpace(markup.Value))
			return null;

		var lines = markup.Value
			.Replace("\r\n", "\n", StringComparison.Ordinal)
			.Split('\n')
			.Where(line => !line.TrimStart().StartsWith("```", StringComparison.Ordinal));

		string text = string.Join(Environment.NewLine, lines).Trim();
		return text.Length == 0 ? null : text;
	}
}
