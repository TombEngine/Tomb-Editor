using System.Text.RegularExpressions;

namespace TombIDE.Presentation.PluginManager;

/// <summary>
/// Tells how the description of a plugin is shown. A description is the text file that the plugin ships, written by hand: most are plain text with their own line breaks, which a Markdown
/// renderer would join into one paragraph, and some are Markdown. The description is rendered when it has the marks of Markdown (a heading, a list, code, a link, emphasis, a table or a quote),
/// and shown as it is otherwise (design R1).
/// </summary>
public static partial class PluginDescription
{
	/// <summary>
	/// Tells whether a description looks like Markdown.
	/// </summary>
	/// <param name="text">The description.</param>
	/// <returns><see langword="true"/> when it has a mark of Markdown: an ATX heading, a list item, a fenced or inline piece of code, a link, bold text, a table, or a quote.</returns>
	public static bool LooksLikeMarkdown(string text)
		=> text.Length > 0 && MarkdownMarks().IsMatch(text);

	// A mark is looked for in the text as a whole, line by line: the start of a heading, a list item or a quote at the start of a line, and the inline forms anywhere.
	[GeneratedRegex(
		@"^[ ]{0,3}\#{1,6}[ \t]+\S"                        // # Heading
		+ @"|^[ ]{0,3}([-*+]|\d{1,9}[.)])[ \t]+\S"         // - item, 1. item
		+ @"|^[ ]{0,3}(`{3,}|~{3,})"                       // ```code
		+ @"|^[ ]{0,3}>[ \t]?\S"                           // > quote
		+ @"|^[ ]{0,3}\|?[ \t]*:?-{3,}:?[ \t]*\|"          // | --- | table rule
		+ @"|`[^`\r\n]+`"                                  // `inline code`
		+ @"|\[[^\]\r\n]+\]\([^)\s]+\)"                    // [text](address)
		+ @"|(\*\*|__)\S.*?\S(\*\*|__)",                   // **bold**
		RegexOptions.Multiline | RegexOptions.CultureInvariant)]
	private static partial Regex MarkdownMarks();
}
