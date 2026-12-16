using System;

namespace TombLib.Scripting.Languages;

/// <summary>
/// Tells whether a name that a person writes names a language, as a fenced code block of Markdown does.
/// </summary>
public static class ScriptLanguageNames
{
	/// <summary>
	/// Tells whether a name is the identifier or the display name of a language, whatever the letter case.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <param name="name">The name, such as the <c>lua</c> of a fence.</param>
	/// <returns><see langword="true"/> when the name is the identifier or the display name of the language.</returns>
	public static bool IsNamed(this IScriptLanguage language, string name)
		=> string.Equals(language.Id.Value, name, StringComparison.OrdinalIgnoreCase) || string.Equals(language.DisplayName, name, StringComparison.OrdinalIgnoreCase);
}
