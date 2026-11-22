using Nickelony.CodeKit.LanguageFeatures.Editing;
using Nickelony.CodeKit.Text;
using System.Text.RegularExpressions;

namespace TombLib.Scripting.Editing;

/// <summary>
/// Provides stock-level-name assignment for language writers that share the TRX slot convention: a language file
/// reserves numbered "EMPTY STRING SLOT" lines, and a new level name takes over the first of them.
/// </summary>
public static class StockLevelNameWriter
{
	private static readonly Regex s_stringSlotRegex = new(@"EMPTY\sSTRING\sSLOT\s\d+");

	/// <summary>
	/// Gets the text that replaces a line when it is a string slot line.
	/// </summary>
	/// <param name="lineText">The text of the line, without its line terminator.</param>
	/// <param name="levelName">The level name to write into the slot.</param>
	/// <returns><paramref name="levelName"/> when the line holds a string slot; otherwise, <see langword="null"/>.</returns>
	public static string? GetStringSlotReplacement(string lineText, string levelName)
		=> s_stringSlotRegex.IsMatch(lineText) ? levelName : null;

	/// <summary>
	/// Creates the edit that assigns <paramref name="levelName"/> to the first string slot line of a document.
	/// </summary>
	/// <param name="snapshot">The text of the language file.</param>
	/// <param name="levelName">The level name to write into the slot.</param>
	/// <returns>
	/// An edit that replaces the whole slot line, or <see langword="null"/> when the document has no string slot line.
	/// </returns>
	public static TextEdit? CreateStringSlotEdit(ITextSnapshot snapshot, string levelName)
	{
		foreach (ITextLine line in snapshot.Lines)
		{
			string lineText = snapshot.GetText(line.Offset, line.Length);

			if (GetStringSlotReplacement(lineText, levelName) is not { } replacement)
				continue;

			int lineIndex = line.LineNumber - 1;
			var range = new TextPositionRange(new TextPosition(lineIndex, 0), new TextPosition(lineIndex, line.Length));

			return new TextEdit(range, replacement);
		}

		return null;
	}
}
