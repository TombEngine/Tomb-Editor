using Nickelony.CodeKit.LanguageFeatures.SemanticTokens;
using Nickelony.CodeKit.Text;
using Nickelony.CodeKit.Themes;
using System.Windows;
using System.Windows.Media;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.ClassicScript.Features;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Languages;
using TombLib.Scripting.TRX;
using TombLib.Scripting.Wpf.Theming;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// How a theme colours the tokens of the languages: the six ClassicScript categories in every bundled theme, and the rules that the
/// host resolver follows (the semantic rules of the theme first, then the scope of the token type through the token rules).
/// </summary>
[TestClass]
public class ScriptTokenResolutionTests
{
	private const string Sample = "[Level]\nName= Caves ; note\nCustomize= CUST_KEEP_LARA_HP";

	// The one bundled theme whose old scheme gave every category but the comments the same colour (black, told apart by bold and italic).
	private const string MonochromeThemeId = "tombide.ng-center";

	public static IEnumerable<object[]> BundledThemes
		=> ThemeProbe.Catalog.Themes.Select(static theme => new object[] { theme.Id });

	[TestMethod]
	public void EveryBundledTheme_IsReadWithoutAnIssue_SoTheResolutionTestsCoverAllOfThem()
	{
		Assert.AreEqual(0, ThemeProbe.Catalog.Issues.Count, string.Join(Environment.NewLine, ThemeProbe.Catalog.Issues));
		Assert.IsTrue(ThemeProbe.Catalog.Themes.Count >= 17);
	}

	[DataTestMethod]
	[DynamicData(nameof(BundledThemes))]
	public void ClassicScript_EveryBundledTheme_GivesTheCategoriesAtLeastFourDistinctColours(string id)
	{
		if (id == MonochromeThemeId)
			return;

		ColorTheme theme = ThemeProbe.GetTheme(id);
		IScriptLanguage language = new ClassicScriptLanguage();
		var lines = GrammarTokens.Tokenize(GrammarTokens.Read(language), Sample);

		// The categories that the old schemes coloured differently, the way the editor reaches them: the grammar for sections, values,
		// comments and the commands it tags, and the semantic tokens of the language service for what only it knows.
		Dictionary<string, ThemeProbe.Look> categories = new()
		{
			["Sections"] = ThemeProbe.At(theme, lines[0], "[Level]"),
			["StandardCommands"] = ThemeProbe.Semantic(language, theme, "classicCommand"),
			["NewCommands"] = ThemeProbe.Semantic(language, theme, "ngCommand"),
			["References"] = ThemeProbe.Semantic(language, theme, "constant"),
			["Values"] = ThemeProbe.At(theme, lines[1], "Caves"),
			["Comments"] = ThemeProbe.At(theme, lines[1], "; note")
		};

		// The same categories through the grammar alone (what shows before the semantic tokens arrive) must not differ in kind.
		Dictionary<string, ThemeProbe.Look> grammarOnly = new()
		{
			["Sections"] = categories["Sections"],
			["StandardCommands"] = ThemeProbe.At(theme, lines[1], "Name"),
			["References"] = ThemeProbe.At(theme, lines[2], "CUST_KEEP_LARA_HP"),
			["Values"] = categories["Values"],
			["Comments"] = categories["Comments"]
		};

		ThemeProbe.Look plain = ThemeProbe.Plain(theme, language);
		string foreground = ThemeProbe.GetForeground(theme);

		foreach ((string category, ThemeProbe.Look look) in categories.Concat(grammarOnly))
		{
			if (category == "Values")
				continue;

			// A token falls back to the plain text when no rule of the theme styles it.
			Assert.IsTrue(look.Color is not null && look.Color != plain.Color && !(plain.Color is null && look.Color == foreground),
				$"{theme.Name}: {category} falls back to the plain text colour ({look}).");
		}

		string?[] distinct = [.. categories.Values.Select(static look => look.Color).Distinct()];

		Assert.IsTrue(distinct.Length >= 4, $"{theme.Name}: the six categories have only {distinct.Length} distinct colours: {string.Join(", ", categories.Select(static pair => $"{pair.Key} {pair.Value}"))}");
	}

	public static IEnumerable<object[]> TombIdeThemes
		=> ThemeProbe.Catalog.Themes
			.Where(static theme => theme.Origin == "TombIDE" && theme.Id != MonochromeThemeId)
			.Select(static theme => new object[] { theme.Id });

	[DataTestMethod]
	[DynamicData(nameof(TombIdeThemes))]
	public void GameFlowAndTrx_EveryTombIdeTheme_ColoursEveryCategoryAndTellsMostApart(string id)
	{
		ColorTheme theme = ThemeProbe.GetTheme(id);
		var gameFlow = GrammarTokens.Tokenize(GrammarTokens.Read(new GameFlowLanguage()), "LEVEL: Caves\n\tGAME: data/c.tr2\n\tSTARTINV: KEY1 // keys\nGameStrings: x");
		var trx = GrammarTokens.Tokenize(GrammarTokens.Read(new TrxLanguage()), "\"levels\": [{\"title\": \"Caves \\n\", \"type\": \"level_complete\", \"n\": 16}, // end");

		Dictionary<string, ThemeProbe.Look> gameFlowCategories = new()
		{
			["Sections"] = ThemeProbe.At(theme, gameFlow[0], "LEVEL:"),
			["Properties"] = ThemeProbe.At(theme, gameFlow[1], "GAME:"),
			["SpecialProperties"] = ThemeProbe.At(theme, gameFlow[3], "GameStrings:"),
			["Constants"] = ThemeProbe.At(theme, gameFlow[2], "KEY1"),
			["Values"] = ThemeProbe.At(theme, gameFlow[0], "Caves"),
			["Comments"] = ThemeProbe.At(theme, gameFlow[2], "// keys")
		};

		Dictionary<string, ThemeProbe.Look> trxCategories = new()
		{
			["Collections"] = ThemeProbe.At(theme, trx[0], "\"levels\""),
			["Properties"] = ThemeProbe.At(theme, trx[0], "\"title\""),
			["Strings"] = ThemeProbe.At(theme, trx[0], "\"Caves"),
			["Escapes"] = ThemeProbe.At(theme, trx[0], "\\n"),
			["Constants"] = ThemeProbe.At(theme, trx[0], "\"level_complete\""),
			["Values"] = ThemeProbe.At(theme, trx[0], "16"),
			["Comments"] = ThemeProbe.At(theme, trx[0], "// end")
		};

		foreach ((string name, Dictionary<string, ThemeProbe.Look> categories) in new[] { ("GameFlow", gameFlowCategories), ("TRX", trxCategories) })
		{
			foreach ((string category, ThemeProbe.Look look) in categories)
				Assert.IsNotNull(look.Color, $"{theme.Name}: {name} {category} has no colour.");

			string?[] distinct = [.. categories.Values.Select(static look => look.Color).Distinct()];

			Assert.IsTrue(distinct.Length >= 4, $"{theme.Name}: the {name} categories have only {distinct.Length} distinct colours.");
		}
	}

	[TestMethod]
	public void ClassicScript_TheMonochromeTheme_TellsTheCategoriesApartByBoldItalicAndTheComments()
	{
		ColorTheme theme = ThemeProbe.GetTheme(MonochromeThemeId);
		IScriptLanguage language = new ClassicScriptLanguage();

		ThemeProbe.Look section = ThemeProbe.Semantic(language, theme, "section");
		ThemeProbe.Look reference = ThemeProbe.Semantic(language, theme, "constant");
		ThemeProbe.Look command = ThemeProbe.Semantic(language, theme, "classicCommand");
		var lines = GrammarTokens.Tokenize(GrammarTokens.Read(language), Sample);
		ThemeProbe.Look comment = ThemeProbe.At(theme, lines[1], "; note");

		Assert.IsTrue(section.IsBold);
		Assert.IsTrue(reference.IsItalic);
		Assert.IsFalse(command.IsBold || command.IsItalic);
		Assert.AreNotEqual(command.Color, comment.Color);
	}

	// The host resolver.

	[TestMethod]
	public void Resolver_WithoutATheme_StylesNothing()
	{
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance);

		Assert.IsFalse(resolver.Resolve(Token("ngCommand")).HasFormatting);

		resolver.Theme = ThemeProbe.GetTheme("tombide.vs15");

		Assert.IsTrue(resolver.Resolve(Token("ngCommand")).HasFormatting);

		resolver.Theme = null;

		Assert.IsFalse(resolver.Resolve(Token("ngCommand")).HasFormatting);
	}

	[TestMethod]
	public void Resolver_ANewTheme_RestylesTheNextToken()
	{
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance)
		{
			Theme = ThemeProbe.GetTheme("tombide.vs15")
		};

		Assert.AreEqual("#00FF7F", Hex(resolver.Resolve(Token("ngCommand"))));

		resolver.Theme = ThemeProbe.GetTheme("tombide.monokai");

		Assert.AreEqual("#66D9EF", Hex(resolver.Resolve(Token("ngCommand"))));
	}

	[TestMethod]
	public void Resolver_ATokenTheGrammarColours_GetsNoStyle()
	{
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance)
		{
			Theme = ThemeProbe.GetTheme("tombide.vs15")
		};

		// Number and text tokens have no scope (ClassicScriptSemanticTokenScopes), so they keep the colours of the grammar.
		Assert.IsFalse(resolver.Resolve(Token("number")).HasFormatting);
		Assert.IsFalse(resolver.Resolve(Token("text")).HasFormatting);
	}

	[TestMethod]
	public void Resolver_ATokenOfADialectThatLacksIt_TakesTheErrorScopeOfTheTheme()
	{
		ColorTheme theme = ThemeProbe.GetTheme("vscode.dark-modern");
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance) { Theme = theme };

		string? deprecated = Hex(resolver.Resolve(Token("ngCommand", ClassicScriptSemanticTokenScopes.NotInDialectModifier)));
		string? ordinary = Hex(resolver.Resolve(Token("ngCommand")));

		Assert.IsNotNull(deprecated);
		Assert.AreEqual(ThemeProbe.Scopes(theme, ["source.classicscript", "invalid.deprecated.classicscript"]).Color, deprecated);
		Assert.AreNotEqual(ordinary, deprecated);
	}

	[TestMethod]
	public void Resolver_AnUnknownCommand_TakesTheInvalidScopeOfTheTheme()
	{
		ColorTheme theme = ThemeProbe.GetTheme("vscode.dark-modern");
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance) { Theme = theme };

		Assert.AreEqual(
			ThemeProbe.Scopes(theme, ["source.classicscript", "invalid.illegal.command.classicscript"]).Color,
			Hex(resolver.Resolve(Token("unknownCommand"))));
	}

	[TestMethod]
	public void Resolver_ASemanticRuleOfTheTheme_WinsOverTheScopeOfTheTokenType()
	{
		ColorTheme theme = Read("""
			{
			  "name": "t", "type": "dark",
			  "colors": { "editor.background": "#101010", "editor.foreground": "#EEEEEE" },
			  "semanticTokenColors": { "ngCommand": "#112233", "classicCommand:otherlanguage": "#445566" },
			  "tokenColors": [
			    { "scope": "entity.other.attribute-name.command.classicscript", "settings": { "foreground": "#AA0000" } },
			    { "scope": "support.function.command.classicscript", "settings": { "foreground": "#00AA00" } }
			  ]
			}
			""");
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance) { Theme = theme };

		Assert.AreEqual("#112233", Hex(resolver.Resolve(Token("ngCommand"))), "the semantic rule of the theme");
		Assert.AreEqual("#00AA00", Hex(resolver.Resolve(Token("classicCommand"))), "a rule for another language does not apply, so the token rule does");
	}

	[TestMethod]
	public void Resolver_ALanguageWithoutAScopeMap_UsesTheSemanticRulesOnly()
	{
		ColorTheme theme = ThemeProbe.GetTheme("tombide.vs15");
		ScriptSemanticTokenStyleResolver resolver = new("lua", "source.lua") { Theme = theme };

		Assert.AreEqual("#DCDCAA", Hex(resolver.Resolve(Token("function"))));
		Assert.IsFalse(resolver.Resolve(Token("ngCommand")).HasFormatting, "no map, no scope");
	}

	[TestMethod]
	public void Resolver_AThemeWithABlankScopeRule_KeepsTheGrammarColourOfATokenItDoesNotStyle()
	{
		// Most themes of VS Code begin with a rule that has no scope and sets the default foreground; the TextMate resolver starts
		// every scope from it, so a scope that no rule styles must not come out in that colour and paint over the grammar.
		ColorTheme theme = Read("""
			{
			  "name": "t", "type": "dark",
			  "colors": { "editor.background": "#101010", "editor.foreground": "#D4D4D4" },
			  "tokenColors": [
			    { "settings": { "foreground": "#D4D4D4" } },
			    { "scope": "support.function.command.classicscript", "settings": { "foreground": "#00AA00" } },
			    { "scope": "entity.name.tag.section.classicscript", "settings": { "fontStyle": "bold" } }
			  ]
			}
			""");
		ScriptSemanticTokenStyleResolver resolver = new("classicScript", "source.classicscript", ClassicScriptSemanticTokenScopeMap.Instance) { Theme = theme };

		// A rule that styles the scope still wins ...
		Assert.AreEqual("#00AA00", Hex(resolver.Resolve(Token("classicCommand"))));

		// ... a rule that only sets the font style paints that style and leaves the colour of the grammar ...
		Nickelony.CodeKit.Editor.Wpf.Rendering.TextRunStyle section = resolver.Resolve(Token("section"));

		Assert.IsNull(Hex(section), "no colour of its own");
		Assert.IsTrue(section.IsBold);

		// ... and a scope that no rule styles paints nothing, so the colour of the grammar shows through.
		foreach (string type in new[] { "unknownCommand", "ngCommand", "unknownSection", "unknownName", "directive", "constant" })
		{
			Nickelony.CodeKit.Editor.Wpf.Rendering.TextRunStyle style = resolver.Resolve(Token(type));

			Assert.IsFalse(style.HasFormatting, $"'{type}' takes no style from the default rule of the theme");
			Assert.IsNull(Hex(style), type);
		}
	}

	[TestMethod]
	public void Resolver_ALanguageSelectorOfTheTheme_AppliesOnlyToThatLanguage()
	{
		ColorTheme theme = Read("""
			{
			  "name": "t", "type": "dark",
			  "colors": { "editor.background": "#101010", "editor.foreground": "#EEEEEE" },
			  "semanticTokenColors": { "function": "#111111", "function:lua": "#222222" },
			  "tokenColors": []
			}
			""");

		Assert.AreEqual("#222222", Hex(new ScriptSemanticTokenStyleResolver("lua", "source.lua") { Theme = theme }.Resolve(Token("function"))));
		Assert.AreEqual("#111111", Hex(new ScriptSemanticTokenStyleResolver("other", "source.other") { Theme = theme }.Resolve(Token("function"))));
	}

	[TestMethod]
	public void Resolver_ADeprecatedLuaToken_IsStruckThroughInTheConvertedThemes()
	{
		ScriptSemanticTokenStyleResolver resolver = new("lua", "source.lua") { Theme = ThemeProbe.GetTheme("tombide.vs15") };

		Nickelony.CodeKit.Editor.Wpf.Rendering.TextRunStyle style = resolver.Resolve(Token("function", "deprecated"));

		Assert.AreEqual("#DCDCAA", Hex(style));
		Assert.IsTrue(style.TextDecorations is { Count: > 0 } decorations && decorations.Any(static decoration => decoration.Location == TextDecorationLocation.Strikethrough), "the old Lua editor struck deprecated tokens through");
	}

	[TestMethod]
	public void ClassicScript_EveryTokenTypeOfTheLegendWithAScope_TakesTheColourOfAThemeThatOnlyHasTokenRules()
	{
		// A VS Code theme knows nothing of the token types of ClassicScript; the scope table is what makes its colours reach them.
		ColorTheme theme = ThemeProbe.GetTheme("vscode.dark-modern");
		IScriptLanguage language = new ClassicScriptLanguage();

		foreach (string type in new[] { "section", "directive", "classicCommand", "ngCommand", "constant", "pluginConstant", "slot", "staticObject", "define" })
		{
			ThemeProbe.Look look = ThemeProbe.Semantic(language, theme, type);

			Assert.IsNotNull(look.Color, $"The token type '{type}' has no colour in {theme.Name}.");
		}
	}

	private static SemanticToken Token(string type, params string[] modifiers)
		=> new(new TextRange(0, 1), type, modifiers);

	private static string? Hex(Nickelony.CodeKit.Editor.Wpf.Rendering.TextRunStyle style)
		=> style.Foreground is SolidColorBrush brush ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}" : null;

	private static ColorTheme Read(string json)
	{
		ColorThemeReadResult result = new ColorThemeReader().Read(json);

		Assert.IsTrue(result.Succeeded, result.Issue?.Message);

		return result.Theme ?? throw new AssertFailedException("The theme was not read.");
	}
}
