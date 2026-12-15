using Nickelony.CodeKit.TextMate;
using Nickelony.CodeKit.ColorThemes;
using System.Text.Json;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.TRX;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The converted TombIDE themes against the legacy color scheme files: every category of every language has the color (and the bold and
/// italic) that the legacy scheme gave it, read through the real grammar of the language and the token resolution of the host.
/// </summary>
/// <remarks>
/// The golden values are in <c>LegacySchemeGoldens.json</c>, extracted from the scheme files of the legacy editors (IrisScript,
/// GameFlowScript and TRX <c>ColorSchemes/*.json</c>, Lua <c>Themes/*.json</c>) with the HTML color names resolved, so the test outlives
/// the legacy project. Three of the seven converted themes (SharpLua Classic, Tomorrow, Tomorrow Night) had only a Lua scheme.
/// </remarks>
[TestClass]
public class ScriptThemeGoldenTests
{
	private const string IrisScriptSample = """
		[Level]
		Name= Caves ; note
		Level= "Data\\Caves", 105 // other note
		Customize= CUST_KEEP_LARA_HP, $248, 5
		#DEFINE FOO 1
		> NEXT_LINE_VALUE
		""";

	private const string GameFlowSample = """
		LEVEL: Caves
		    GAME: data/c.tr2
		    STARTINV: KEY1 // line note
		GameStrings: x
		/* block
		note */
		""";

	private const string TrxSample = """
		"levels": [
		  {"title": "Caves \n x", "type": "level_complete", "music_track": 16, "ok": true}, // note
		  /* block */
		]
		""";

	// Lua code with a token of every old rule.
	private const string LuaSample = """
		-- comment
		local name = "text \n escape"
		local count = 0x1F + 3
		local ok = nil == false
		function Add(first, second)
		  return first + second
		end
		local item = obj:Method(name)
		local nested = { key = value }
		goto done
		::done::
		""";

	// The color that the NG Center theme gives the commands that TRNG added: blue on the black text of its legacy scheme.
	private const string NgCenterNewCommandColor = "#0000CD";

	public static IEnumerable<object[]> FamilySchemes =>
	[
		["monokai"],
		["ng-center"],
		["obsidian"],
		["vs15"]
	];

	public static IEnumerable<object[]> LuaSchemes =>
	[
		["monokai"],
		["ng-center"],
		["obsidian"],
		["vs15"],
		["sharplua-classic"],
		["tomorrow"],
		["tomorrow-night"]
	];

	[DataTestMethod]
	[DynamicData(nameof(FamilySchemes))]
	public void IrisScript_EveryCategoryKeepsTheColorsOfTheLegacyScheme(string id)
	{
		JsonElement golden = Golden.Get(id, "irisscript");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);
		IScriptLanguage language = new IrisScriptLanguage();
		var lines = GrammarTokens.Tokenize(GrammarTokens.Read(language), IrisScriptSample);
		List<string> failures = [];

		// The legacy NG Center scheme colored the new commands black, as it did the classic ones; the theme tells them apart now, the one deliberate difference.
		string? newCommandColor = id == "ng-center" ? NgCenterNewCommandColor : null;

		void Check(string category, string how, ThemeProbe.Look actual)
			=> Golden.Compare(failures, golden, category, how, actual, category == "NewCommands" ? newCommandColor : null);

		// What the grammar tags.
		Check("Sections", "[Level]", ThemeProbe.At(theme, lines[0], "[Level]"));
		Check("StandardCommands", "Name=", ThemeProbe.At(theme, lines[1], "Name"));
		Check("Values", "Caves", ThemeProbe.At(theme, lines[1], "Caves"));
		Check("Comments", "; note", ThemeProbe.At(theme, lines[1], "; note"));
		Check("Values", "quoted string", ThemeProbe.At(theme, lines[2], "\"Data"));
		Check("Comments", "// note", ThemeProbe.At(theme, lines[2], "// other note"));
		Check("Values", "number", ThemeProbe.At(theme, lines[2], "105"));
		Check("References", "mnemonic", ThemeProbe.At(theme, lines[3], "CUST_KEEP_LARA_HP"));
		Check("References", "hex value", ThemeProbe.At(theme, lines[3], "$248"));
		Check("References", "directive", ThemeProbe.At(theme, lines[4], "#DEFINE"));
		Check("NewCommands", "next line key", ThemeProbe.At(theme, lines[5], ">"));

		// What the semantic tokens of the language service add on top.
		Check("Sections", "token section", ThemeProbe.Semantic(language, theme, "section"));
		Check("StandardCommands", "token classicCommand", ThemeProbe.Semantic(language, theme, "classicCommand"));
		Check("NewCommands", "token ngCommand", ThemeProbe.Semantic(language, theme, "ngCommand"));
		Check("References", "token directive", ThemeProbe.Semantic(language, theme, "directive"));

		foreach (string type in new[] { "constant", "pluginConstant", "slot", "staticObject", "define" })
			Check("References", "token " + type, ThemeProbe.Semantic(language, theme, type));

		Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
		Assert.AreEqual(Golden.Background(golden), ThemeProbe.GetBackground(theme), "background");
		Assert.AreEqual(Golden.Foreground(golden), ThemeProbe.GetForeground(theme), "foreground");

		// The assignment sign had no rule of its own: it kept the plain text color, and no rule of another language may leak into it.
		ThemeProbe.Look assignment = ThemeProbe.At(theme, lines[1], "=");

		Assert.AreEqual(Golden.Foreground(golden), assignment.Color ?? ThemeProbe.GetForeground(theme), "the assignment sign keeps the plain text colour");
		Assert.IsFalse(assignment.IsBold || assignment.IsItalic, "the assignment sign is plain");
	}

	[DataTestMethod]
	[DynamicData(nameof(FamilySchemes))]
	public void GameFlow_EveryCategoryKeepsTheColorsOfTheLegacyScheme(string id)
	{
		JsonElement golden = Golden.Get(id, "gameflow");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);
		var lines = GrammarTokens.Tokenize(GrammarTokens.Read(new GameFlowLanguage()), GameFlowSample);
		List<string> failures = [];

		void Check(string category, string how, ThemeProbe.Look actual)
			=> Golden.Compare(failures, golden, category, how, actual);

		Check("Sections", "LEVEL:", ThemeProbe.At(theme, lines[0], "LEVEL:"));
		Check("Values", "Caves", ThemeProbe.At(theme, lines[0], "Caves"));
		Check("Properties", "GAME:", ThemeProbe.At(theme, lines[1], "GAME:"));
		Check("Values", "path", ThemeProbe.At(theme, lines[1], "data"));
		Check("Properties", "STARTINV:", ThemeProbe.At(theme, lines[2], "STARTINV:"));
		Check("Constants", "KEY1", ThemeProbe.At(theme, lines[2], "KEY1"));
		Check("Comments", "// line note", ThemeProbe.At(theme, lines[2], "// line note"));
		Check("SpecialProperties", "GameStrings:", ThemeProbe.At(theme, lines[3], "GameStrings:"));
		Check("Comments", "block comment", ThemeProbe.At(theme, lines[4], "/* block"));
		Check("Comments", "block comment, second line", ThemeProbe.At(theme, lines[5], "note */"));

		Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
		Assert.AreEqual(Golden.Background(golden), ThemeProbe.GetBackground(theme), "background");
		Assert.AreEqual(Golden.Foreground(golden), ThemeProbe.GetForeground(theme), "foreground");
	}

	[DataTestMethod]
	[DynamicData(nameof(FamilySchemes))]
	public void Trx_EveryCategoryKeepsTheColorsOfTheLegacyScheme(string id)
	{
		JsonElement golden = Golden.Get(id, "trx");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);
		var lines = GrammarTokens.Tokenize(GrammarTokens.Read(new TrxLanguage()), TrxSample);
		List<string> failures = [];

		void Check(string category, string how, ThemeProbe.Look actual)
			=> Golden.Compare(failures, golden, category, how, actual);

		Check("Collections", "\"levels\"", ThemeProbe.At(theme, lines[0], "\"levels\""));
		Check("Properties", "\"title\"", ThemeProbe.At(theme, lines[1], "\"title\""));
		Check("Strings", "\"Caves\"", ThemeProbe.At(theme, lines[1], "\"Caves"));
		Check("Strings", "escape in a string", ThemeProbe.At(theme, lines[1], "\\n"));
		Check("Constants", "\"level_complete\"", ThemeProbe.At(theme, lines[1], "\"level_complete\""));
		Check("Values", "number", ThemeProbe.At(theme, lines[1], "16"));
		Check("Values", "true", ThemeProbe.At(theme, lines[1], "true"));
		Check("Comments", "// note", ThemeProbe.At(theme, lines[1], "// note"));
		Check("Comments", "block comment", ThemeProbe.At(theme, lines[2], "/* block */"));

		Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
		Assert.AreEqual(Golden.Background(golden), ThemeProbe.GetBackground(theme), "background");
		Assert.AreEqual(Golden.Foreground(golden), ThemeProbe.GetForeground(theme), "foreground");
	}

	[DataTestMethod]
	[DynamicData(nameof(LuaSchemes))]
	public void Lua_EveryRuleOfTheLegacyThemeKeepsItsColor(string id)
	{
		JsonElement golden = Golden.Get(id, "lua");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);

		// The old rules through the same resolution of scopes: a rule with no font style inherits it from a broader rule, as in VS Code.
		TextMateScopeResolver oldResolver = new(new TextMateTokenTheme { Rules = [.. ReadOldRules(golden)] });
		List<string> failures = [];

		foreach (JsonElement rule in golden.GetProperty("rules").EnumerateArray())
		{
			foreach (string selector in rule.GetProperty("scope").GetString().Required().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
			{
				TokenStyle old = oldResolver.Resolve(["source.lua", selector]);
				ThemeProbe.Look actual = ThemeProbe.Scopes(theme, ["source.lua", selector]);
				string expectedColor = rule.GetProperty("foreground").GetString().Required();

				Assert.AreEqual(expectedColor, ThemeProbe.Hex(old.Foreground.RequiredValue()), $"the legacy rule '{selector}' in the golden values");

				if (actual.Color != expectedColor || actual.IsBold != old.IsBold || actual.IsItalic != old.IsItalic)
					failures.Add($"{selector}: expected {expectedColor}{(old.IsBold ? " bold" : string.Empty)}{(old.IsItalic ? " italic" : string.Empty)}, got {actual}");
			}
		}

		Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
	}

	[DataTestMethod]
	[DynamicData(nameof(LuaSchemes))]
	public void Lua_EveryTokenOfTheRealGrammarGetsWhatTheLegacyThemeGaveIt(string id)
	{
		JsonElement golden = Golden.Get(id, "lua");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);

		// The legacy theme, through the same resolution of scopes; text that no rule styles has the legacy default color.
		TextMateTokenTheme oldTheme = new() { Rules = [.. ReadOldRules(golden)] };
		TextMateScopeResolver oldResolver = new(oldTheme);
		string oldForeground = Golden.Foreground(golden);

		List<string> failures = [];
		int checkedTokens = 0;

		foreach (GrammarTokens.GrammarLine line in GrammarTokens.Tokenize(GrammarTokens.Read(new LuaLanguage()), LuaSample))
		{
			foreach (GrammarTokens.Token token in line.Tokens)
			{
				string text = line.Text[token.Start..Math.Min(token.End, line.Text.Length)];

				if (string.IsNullOrWhiteSpace(text))
					continue;

				TokenStyle old = oldResolver.Resolve(token.Scopes);
				ThemeProbe.Look actual = ThemeProbe.Scopes(theme, token.Scopes);
				string expectedColor = old.Foreground is { } color ? ThemeProbe.Hex(color) : oldForeground;

				checkedTokens++;

				if ((actual.Color ?? ThemeProbe.GetForeground(theme)) != expectedColor || actual.IsBold != old.IsBold || actual.IsItalic != old.IsItalic)
					failures.Add($"'{text}' ({string.Join(' ', token.Scopes)}): the legacy theme gave {expectedColor}{(old.IsBold ? " bold" : string.Empty)}{(old.IsItalic ? " italic" : string.Empty)}, now {actual}");
			}
		}

		Assert.IsTrue(checkedTokens > 40, "the sample has tokens of every rule");
		Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
	}

	[DataTestMethod]
	[DynamicData(nameof(LuaSchemes))]
	public void Lua_EverySemanticCategoryKeepsTheColorOfTheLegacyTheme(string id)
	{
		JsonElement semantic = Golden.Get(id, "lua").GetProperty("semantic");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);
		IScriptLanguage language = new LuaLanguage();
		List<string> failures = [];

		void Check(string category, string type, bool bold, params string[] modifiers)
		{
			string expected = semantic.GetProperty(category).GetString().Required();
			ThemeProbe.Look actual = ThemeProbe.Semantic(language, theme, type, modifiers);

			if (actual.Color != expected || actual.IsBold != bold)
				failures.Add($"{type} {string.Join('.', modifiers)} ({category}): expected {expected}{(bold ? " bold" : string.Empty)}, got {actual}");
		}

		// The mapping of token types to categories is the one of the legacy resolver of the Lua editor, modifiers included.
		foreach (string type in new[] { "namespace", "type", "class", "enum", "interface", "struct", "typeParameter" })
			Check("Type", type, bold: false);

		Check("Method", "function", bold: false);
		Check("Method", "method", bold: false);
		Check("Method", "function", bold: true, "declaration");
		Check("Method", "method", bold: true, "declaration");
		Check("Type", "function", bold: false, "defaultLibrary");
		Check("Type", "method", bold: false, "defaultLibrary");
		Check("Variable", "parameter", bold: false);
		Check("Variable", "event", bold: false);
		Check("Variable", "variable", bold: false);
		Check("Variable", "variable", bold: false, "declaration");
		Check("Type", "variable", bold: false, "defaultLibrary");
		Check("Type", "variable", bold: false, "defaultLibrary", "global");
		Check("Property", "variable", bold: false, "global");
		Check("Property", "property", bold: false);
		Check("Constant", "enumMember", bold: false);
		Check("Keyword", "decorator", bold: false);
		Check("Keyword", "macro", bold: false);

		Assert.AreEqual(0, failures.Count, Environment.NewLine + string.Join(Environment.NewLine, failures));
	}

	[DataTestMethod]
	[DynamicData(nameof(LuaSchemes))]
	public void Lua_TheEditorColorsAreTheOnesOfTheLegacyTheme(string id)
	{
		JsonElement golden = Golden.Get(id, "lua");
		ColorTheme theme = ThemeProbe.GetTheme("tombide." + id);

		// The converted theme has one background for the four languages; the Visual Studio 2015 scheme of Lua differed from the other three
		// by two shades (#1E1E1E instead of #202020), and the conversion kept the background of the other three.
		string expectedBackground = id == "vs15" ? Golden.Background(Golden.Get(id, "irisscript")) : Golden.Background(golden);

		Assert.AreEqual(expectedBackground, ThemeProbe.GetBackground(theme), "background");
		Assert.AreEqual(Golden.Foreground(golden), ThemeProbe.Plain(theme, new LuaLanguage()).Color ?? ThemeProbe.GetForeground(theme), "the text of Lua that no rule styles");
	}

	private static IEnumerable<TextMateTokenThemeRule> ReadOldRules(JsonElement golden)
	{
		foreach (JsonElement rule in golden.GetProperty("rules").EnumerateArray())
		{
			string fontStyle = Golden.FontStyle(rule);

			yield return new TextMateTokenThemeRule
			{
				Scope = rule.GetProperty("scope").GetString().Required(),
				Foreground = rule.GetProperty("foreground").GetString() ?? string.Empty,
				FontStyle = string.IsNullOrEmpty(fontStyle) ? null : fontStyle
			};
		}
	}

	// The golden values of the schemes.
	private static class Golden
	{
		private static readonly JsonElement s_root = Read();

		public static JsonElement Get(string id, string language)
			=> s_root.GetProperty("schemes").GetProperty(id).GetProperty(language);

		public static string Background(JsonElement language)
			=> language.GetProperty("background").GetString().Required();

		public static string Foreground(JsonElement language)
			=> language.GetProperty("foreground").GetString().Required();

		public static string FontStyle(JsonElement rule)
			=> rule.TryGetProperty("fontStyle", out JsonElement style) ? style.GetString() ?? string.Empty : string.Empty;

		public static void Compare(List<string> failures, JsonElement language, string category, string how, ThemeProbe.Look actual, string? colorOverride = null)
		{
			JsonElement expected = language.GetProperty("categories").GetProperty(category);
			string color = colorOverride ?? expected.GetProperty("color").GetString().Required();
			bool bold = expected.GetProperty("bold").GetBoolean();
			bool italic = expected.GetProperty("italic").GetBoolean();

			if (actual.Color != color || actual.IsBold != bold || actual.IsItalic != italic)
				failures.Add($"{category} ({how}): the legacy scheme has {color}{(bold ? " bold" : string.Empty)}{(italic ? " italic" : string.Empty)}, now {actual}");
		}

		private static JsonElement Read()
		{
			string path = Path.Combine(AppContext.BaseDirectory, "Theming", "LegacySchemeGoldens.json");

			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));

			return document.RootElement.Clone();
		}
	}
}
