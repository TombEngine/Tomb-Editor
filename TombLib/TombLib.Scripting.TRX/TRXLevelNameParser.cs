using System.Text.RegularExpressions;
using TombLib.Scripting.TRX.Resources;

namespace TombLib.Scripting.TRX;

/// <summary>
/// Parses level names from TRX title property lines.
/// </summary>
public static class TRXLevelNameParser
{
	/// <summary>
	/// Matches a TRX title property line. The pattern has no <c>^</c> anchor, so
	/// leading whitespace before the title property is tolerated.
	/// </summary>
	public static readonly Regex LevelPropertyRegex = new(TrxPatterns.LevelProperty, RegexOptions.IgnoreCase);

	private static readonly Regex s_levelCommentRegex = new(@"^\s*//\s*(?:Level\s+)?\d+\s*[:.]\s*(?<name>.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>
	/// Extracts the level name from a title property line, e.g. <c>"title": "MyLevel",</c>
	/// returns <c>MyLevel</c>.
	/// </summary>
	public static string ExtractTitleName(string lineText)
		=> LevelPropertyRegex.Replace(lineText, string.Empty).Trim().TrimEnd(',').Trim('"');

	/// <summary>
	/// Reads the level name from a comment line that names the level below it, as the templates of the engine have them, e.g. <c>// Level 3: Caves</c> or <c>// 3. Caves</c>.
	/// </summary>
	/// <param name="lineText">The text of the line, without its terminator.</param>
	/// <returns>The name, or <see langword="null"/> when the line is no such comment.</returns>
	public static string? ReadLevelComment(string lineText)
		=> s_levelCommentRegex.Match(lineText) is { Success: true } match ? match.Groups["name"].Value : null;
}
