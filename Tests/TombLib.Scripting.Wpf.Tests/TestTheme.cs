using Nickelony.CodeKit.Themes;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// A dark colour theme of known colours for the ClassicScript scopes, for the tests that look at the colours of the text.
/// </summary>
internal static class ScriptHighlightingTestsTheme
{
	public const string SectionColor = "#4682B4";
	public const string CommandColor = "#66CDAA";
	public const string ValueColor = "#CE9178";
	public const string CommentColor = "#57A64A";
	public const string MnemonicColor = "#DA70D6";

	public static ColorTheme Create(string sectionColor = SectionColor)
	{
		string json = $$"""
			{
			  "name": "test", "type": "dark",
			  "colors": { "editor.background": "#1E1E1E", "editor.foreground": "#D4D4D4" },
			  "tokenColors": [
			    { "scope": ["entity.name.tag.section.classicscript"], "settings": { "foreground": "{{sectionColor}}" } },
			    { "scope": ["support.function.command.classicscript"], "settings": { "foreground": "{{CommandColor}}" } },
			    { "scope": ["string.unquoted.value.classicscript"], "settings": { "foreground": "{{ValueColor}}" } },
			    { "scope": ["comment.line.semicolon.classicscript", "comment"], "settings": { "foreground": "{{CommentColor}}" } },
			    { "scope": ["constant.language.mnemonic.classicscript", "constant.numeric.hex.classicscript", "keyword.operator.assignment.classicscript"], "settings": { "foreground": "{{MnemonicColor}}" } },
			    { "scope": ["string.quoted"], "settings": { "foreground": "{{ValueColor}}" } },
			    { "scope": ["constant.language", "keyword.control", "entity.other.attribute-name"], "settings": { "foreground": "{{MnemonicColor}}" } }
			  ]
			}
			""";

		ColorThemeReadResult result = new ColorThemeReader().Read(json);

		Assert.IsTrue(result.Succeeded, result.Issue?.Message);

		return result.Theme.Required();
	}
}
