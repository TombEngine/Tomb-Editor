namespace TombLib.Scripting.Lua.Editing;

/// <summary>
/// Reads the leading whitespace of a text for the Lua indentation rules.
/// </summary>
internal static class LuaIndentationText
{
	/// <summary>
	/// Returns the run of spaces and tabs at the start of <paramref name="text"/>.
	/// </summary>
	public static string GetLeadingWhitespace(string? text)
		=> string.IsNullOrEmpty(text) ? string.Empty : text[..GetLeadingWhitespaceLength(text)];

	/// <summary>
	/// Returns the length of the run of spaces and tabs at the start of <paramref name="text"/>.
	/// </summary>
	public static int GetLeadingWhitespaceLength(string? text)
	{
		if (string.IsNullOrEmpty(text))
			return 0;

		int length = 0;

		while (length < text.Length && text[length] is ' ' or '\t')
			length++;

		return length;
	}
}
