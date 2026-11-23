using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using TextMateSharp.Grammars;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Lua;
using TombLib.Scripting.TRX;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The grammar files that the languages ship: they read, they tag text with the scopes of the token scope table of the themes
/// (<c>Themes/README.md</c>), never with a colour, and they colour while the user types (an unfinished string or comment does not
/// swallow the rest of the file).
/// </summary>
[TestClass]
public class ScriptGrammarTests
{
	private static readonly Dictionary<string, string> s_suffixes = new()
	{
		["classicscript"] = ".classicscript",
		["gameflow"] = ".gameflow",
		["trx"] = ".trx"
	};

	// The scope roots of the table, plus the generic ones a theme colours without a language suffix of its own.
	private static readonly string[] s_tableRoots =
	[
		"entity.name.tag.section",
		"support.function.command",
		"support.function.property",
		"entity.other.attribute-name.command",
		"entity.other.attribute-name.property",
		"entity.other.attribute-name.collection",
		"constant.language",
		"constant.numeric",
		"constant.character.escape",
		"keyword.control.directive",
		"keyword.operator.assignment",
		"string.unquoted.value",
		"string.quoted",
		"support.type.property-name",
		"comment"
	];

	public static IEnumerable<object[]> Languages =>
	[
		[new ClassicScriptLanguage()],
		[new GameFlowLanguage()],
		[new TrxLanguage()],
		[new LuaLanguage()]
	];

	[DataTestMethod]
	[DynamicData(nameof(Languages))]
	public void Grammar_OfEveryLanguage_ReadsAndNamesItsRootScope(IScriptLanguage language)
	{
		Assert.IsTrue(File.Exists(GrammarTokens.GetPath(language)), $"The grammar file of {language.DisplayName} is not in the program folder.");

		IGrammar grammar = GrammarTokens.Read(language);

		Assert.AreEqual(language.Assets.GrammarScopeName, grammar.GetScopeName());
	}

	[DataTestMethod]
	[DynamicData(nameof(Languages))]
	public void Grammar_OfEveryLanguage_NamesNoColour(IScriptLanguage language)
	{
		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(GrammarTokens.GetPath(language)));
		List<string> colourKeys = [];

		FindKeys(document.RootElement, static key => key is "foreground" or "background" or "fontStyle" or "settings" or "color", colourKeys);

		Assert.AreEqual(0, colourKeys.Count, "A grammar tags text with scopes only; the theme gives the colours: " + string.Join(", ", colourKeys));
	}

	[DataTestMethod]
	[DataRow("classicscript")]
	[DataRow("gameflow")]
	[DataRow("trx")]
	public void Grammar_OfTheTombIdeLanguages_EmitsOnlyScopesOfTheTokenTable(string suffixKey)
	{
		IScriptLanguage language = suffixKey switch
		{
			"classicscript" => new ClassicScriptLanguage(),
			"gameflow" => new GameFlowLanguage(),
			_ => new TrxLanguage()
		};

		string suffix = s_suffixes[suffixKey];

		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(GrammarTokens.GetPath(language)));
		List<string> names = [];

		FindNames(document.RootElement, names);

		Assert.IsTrue(names.Count > 5, "The grammar names scopes.");

		foreach (string name in names)
		{
			Assert.IsTrue(name.EndsWith(suffix, StringComparison.Ordinal), $"The scope '{name}' has no '{suffix}' suffix, so a theme could not tell the language apart.");

			string root = name[..^suffix.Length];

			Assert.IsTrue(
				s_tableRoots.Any(tableRoot => root == tableRoot || root.StartsWith(tableRoot + ".", StringComparison.Ordinal)),
				$"The scope '{name}' is not a scope of the token scope table (Themes/README.md).");
		}
	}

	// ClassicScript (the generic grammar of the language service).

	[TestMethod]
	public void ClassicScript_TagsSectionsCommandsMnemonicsHexValuesDirectivesAndComments()
	{
		IGrammar grammar = GrammarTokens.Read(new ClassicScriptLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "[Level]\nCustomize= CUST_KEEP_LARA_HP, $2A, 4 ; note\n#DEFINE FOO 1\n> NEXT_LINE_VALUE");

		Assert.AreEqual("entity.name.tag.section.classicscript", lines[0].InnermostAt("[Level]"));
		Assert.AreEqual("support.function.command.classicscript", lines[1].InnermostAt("Customize"));
		Assert.AreEqual("keyword.operator.assignment.classicscript", lines[1].InnermostAt("="));
		Assert.AreEqual("constant.language.mnemonic.classicscript", lines[1].InnermostAt("CUST_KEEP_LARA_HP"));
		Assert.AreEqual("constant.numeric.hex.classicscript", lines[1].InnermostAt("$2A"));
		Assert.AreEqual("comment.line.semicolon.classicscript", lines[1].InnermostAt("; note"));
		Assert.AreEqual("keyword.control.directive.classicscript", lines[2].InnermostAt("#DEFINE"));
		Assert.AreEqual("entity.other.attribute-name.command.classicscript", lines[3].InnermostAt(">"));
	}

	[TestMethod]
	public void ClassicScript_ColoursAnyUpperSnakeNameAsAMnemonic_SoANewConstantNeedsNoGrammarChange()
	{
		IGrammar grammar = GrammarTokens.Read(new ClassicScriptLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "AddEffect= 12, ADD_BRAND_NEW_FLAG, plain");

		Assert.AreEqual("constant.language.mnemonic.classicscript", lines[0].InnermostAt("ADD_BRAND_NEW_FLAG"));
		Assert.AreEqual("string.unquoted.value.classicscript", lines[0].InnermostAt("plain"));
	}

	// GameFlow.

	[TestMethod]
	public void GameFlow_TagsSectionsPropertiesConstantsValuesAndComments()
	{
		IGrammar grammar = GrammarTokens.Read(new GameFlowLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "LEVEL: Caves\n\tGAME: data/c.tr2\n\tSTARTINV: KEY1 // keys\nGameStrings: x");

		Assert.AreEqual("entity.name.tag.section.gameflow", lines[0].InnermostAt("LEVEL:"));
		Assert.AreEqual("string.unquoted.value.gameflow", lines[0].InnermostAt("Caves"));
		Assert.AreEqual("support.function.property.gameflow", lines[1].InnermostAt("GAME:"));
		Assert.AreEqual("string.unquoted.value.gameflow", lines[1].InnermostAt("data"));
		Assert.AreEqual("support.function.property.gameflow", lines[2].InnermostAt("STARTINV:"));
		Assert.AreEqual("constant.language.gameflow", lines[2].InnermostAt("KEY1"));
		Assert.AreEqual("comment.line.gameflow", lines[2].InnermostAt("// keys"));
		Assert.AreEqual("entity.other.attribute-name.property.gameflow", lines[3].InnermostAt("GameStrings:"));
	}

	[TestMethod]
	public void GameFlow_BlockComment_SpansLinesAndEndsWhereItEnds()
	{
		IGrammar grammar = GrammarTokens.Read(new GameFlowLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "/* first\nLEVEL: inside\nlast */ LEVEL: after");

		Assert.AreEqual("comment.block.gameflow", lines[1].InnermostAt("LEVEL: inside"));
		Assert.AreEqual("comment.block.gameflow", lines[2].InnermostAt("last */"));
		Assert.AreEqual("string.unquoted.value.gameflow", lines[2].InnermostAt("after"));
	}

	// TRX (JSON5).

	[TestMethod]
	public void Trx_TagsCollectionsPropertiesConstantsStringsNumbersAndComments()
	{
		IGrammar grammar = GrammarTokens.Read(new TrxLanguage());
		var lines = GrammarTokens.Tokenize(
			grammar,
			"""
			"levels": [
			  {"title": "Caves", "music_track": 16, "type": "level_complete", "ok": true, "x": -1.5e3}, // end
			]
			""");

		Assert.AreEqual("entity.other.attribute-name.collection.trx", lines[0].InnermostAt("\"levels\""));
		Assert.AreEqual("support.type.property-name.trx", lines[1].InnermostAt("\"title\""));
		Assert.AreEqual("string.quoted.trx", lines[1].InnermostAt("\"Caves\""));
		Assert.AreEqual("constant.numeric.trx", lines[1].InnermostAt("16"));
		Assert.AreEqual("constant.language.trx", lines[1].InnermostAt("\"level_complete\""));
		Assert.AreEqual("constant.numeric.trx", lines[1].InnermostAt("true"));
		Assert.AreEqual("constant.numeric.trx", lines[1].InnermostAt("-1.5e3"));
		Assert.AreEqual("comment.trx", lines[1].InnermostAt("// end"));
	}

	[TestMethod]
	public void Trx_AKeywordAsAValueIsAString_AndAKeyWithoutQuotesOrWithSingleQuotesStillColours()
	{
		IGrammar grammar = GrammarTokens.Read(new TrxLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "{\"name\": \"levels\", 'title': 1, music_track: 2}");

		Assert.AreEqual("support.type.property-name.trx", lines[0].InnermostAt("\"name\""));
		Assert.AreEqual("string.quoted.trx", lines[0].InnermostAt("\"levels\""), "a collection name that is a value is only a string");
		Assert.AreEqual("support.type.property-name.trx", lines[0].InnermostAt("'title'"));
		Assert.AreEqual("support.type.property-name.trx", lines[0].InnermostAt("music_track"));
	}

	[TestMethod]
	public void Trx_Strings_TagTheirEscapesAndSurviveAnEscapedQuote()
	{
		IGrammar grammar = GrammarTokens.Read(new TrxLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "\"a \\\"quoted\\\" \\n \\u00e9 word\", 1");
		GrammarTokens.GrammarLine line = lines[0];

		Assert.AreEqual("constant.character.escape.trx", line.InnermostAt("\\\""));
		Assert.AreEqual("constant.character.escape.trx", line.InnermostAt("\\n"));
		Assert.AreEqual("constant.character.escape.trx", line.InnermostAt("\\u00e9"));
		Assert.AreEqual("string.quoted.trx", line.InnermostAt("quoted"), "the escaped quote did not end the string");
		Assert.AreEqual("string.quoted.trx", line.InnermostAt(" word"));
		Assert.AreEqual("constant.numeric.trx", line.InnermostAt("1", fromEnd: true), "the string ended at its real closing quote");
	}

	[TestMethod]
	public void Trx_BlockComment_SpansLinesAndEndsWhereItEnds()
	{
		IGrammar grammar = GrammarTokens.Read(new TrxLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "/* a\n\"title\": 1,\nb */ \"title\": 2");

		Assert.AreEqual("comment.trx", lines[1].InnermostAt("\"title\": 1,"));
		Assert.AreEqual("comment.trx", lines[2].InnermostAt("b */"));
		Assert.AreEqual("support.type.property-name.trx", lines[2].InnermostAt("\"title\""));
	}

	[TestMethod]
	public void Trx_AnUnfinishedString_EndsAtTheEndOfItsLine_SoTheNextLinesKeepTheirColours()
	{
		IGrammar grammar = GrammarTokens.Read(new TrxLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "\"title\": \"Caves,\n\"music_track\": 16");

		Assert.AreEqual("string.quoted.trx", lines[0].InnermostAt("\"Caves,"));
		Assert.AreEqual("support.type.property-name.trx", lines[1].InnermostAt("\"music_track\""));
		Assert.AreEqual("constant.numeric.trx", lines[1].InnermostAt("16"));
	}

	// Lua keeps the grammar it had.

	[TestMethod]
	public void Lua_TagsKeywordsStringsAndCommentsWithItsOwnScopes()
	{
		IGrammar grammar = GrammarTokens.Read(new LuaLanguage());
		var lines = GrammarTokens.Tokenize(grammar, "local function f()\n  return \"x\" -- note\nend\n--[[ long\ncomment ]] local y = 1");

		Assert.IsTrue(lines[0].ScopesAt("function").Any(static scope => scope.StartsWith("keyword.control", StringComparison.Ordinal)));
		Assert.IsTrue(lines[1].ScopesAt("\"x\"").Any(static scope => scope.StartsWith("string.quoted", StringComparison.Ordinal)));
		Assert.IsTrue(lines[1].ScopesAt("-- note").Any(static scope => scope.StartsWith("comment", StringComparison.Ordinal)));
		Assert.IsTrue(lines[4].ScopesAt("comment ]]").Any(static scope => scope.StartsWith("comment", StringComparison.Ordinal)), "a long comment spans lines");
	}

	[TestMethod]
	public void Grammars_ShipNextToTheirLanguage_AndNoLegacyLocationHoldsOne()
	{
		foreach (IScriptLanguage language in new IScriptLanguage[] { new ClassicScriptLanguage(), new GameFlowLanguage(), new TrxLanguage(), new LuaLanguage() })
		{
			string path = GrammarTokens.GetPath(language);

			StringAssert.Contains(path, Path.Combine("Configs", "Languages", language.DisplayName), $"The grammar of {language.DisplayName} is not below Configs/Languages/<Language>.");
		}

		Assert.IsFalse(Directory.Exists(Path.Combine(AppContext.BaseDirectory, "Configs", "TextEditors", "Grammars")), "The Lua grammar moved next to the Lua language.");
	}

	private static void FindKeys(JsonElement element, Func<string, bool> isForbidden, List<string> found)
	{
		switch (element.ValueKind)
		{
			case JsonValueKind.Object:
				foreach (JsonProperty property in element.EnumerateObject())
				{
					// The keys of the repository are rule names and are free; only the keys of a rule count.
					if (isForbidden(property.Name) && property.Value.ValueKind is not JsonValueKind.Object)
						found.Add(property.Name);

					FindKeys(property.Value, isForbidden, found);
				}

				break;

			case JsonValueKind.Array:
				foreach (JsonElement item in element.EnumerateArray())
					FindKeys(item, isForbidden, found);

				break;
		}
	}

	private static void FindNames(JsonElement element, List<string> names)
	{
		switch (element.ValueKind)
		{
			case JsonValueKind.Object:
				foreach (JsonProperty property in element.EnumerateObject())
				{
					if (property.Name == "name" && property.Value.ValueKind == JsonValueKind.String && element.TryGetProperty("scopeName", out _) is false)
						names.Add(property.Value.GetString().Required());

					FindNames(property.Value, names);
				}

				break;

			case JsonValueKind.Array:
				foreach (JsonElement item in element.EnumerateArray())
					FindNames(item, names);

				break;
		}
	}
}
