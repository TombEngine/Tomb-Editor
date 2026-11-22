using System;

namespace TombLib.Scripting.GameFlowScript;

/// <summary>
/// Names the sections of a GameFlow script that open a block and are closed by <c>END:</c>.
/// </summary>
public static class GameFlowSections
{
	/// <summary>
	/// The keyword that closes a block section.
	/// </summary>
	public const string End = "END";

	/// <summary>
	/// The keyword of a level section, whose name is what the language file and the level automation refer to.
	/// </summary>
	public const string Level = "LEVEL";

	private static readonly string[] s_blockSections = ["OPTIONS", "TITLE", "FRONTEND", "GYM", "LEVEL", "SEQUENCE", "DEMOLEVEL"];

	/// <summary>
	/// Determines whether a section keyword opens a block that <c>END:</c> closes.
	/// </summary>
	/// <param name="keyword">The section keyword, without its colon.</param>
	/// <returns>
	/// <see langword="true"/> for <c>OPTIONS</c>, <c>TITLE</c>, <c>FRONTEND</c>, <c>GYM</c>, <c>LEVEL</c>, <c>SEQUENCE</c> and <c>DEMOLEVEL</c>; the string
	/// sections and <c>END</c> are not blocks.
	/// </returns>
	public static bool IsBlockSection(string keyword)
		=> Array.Exists(s_blockSections, section => section.Equals(keyword, StringComparison.OrdinalIgnoreCase));
}
