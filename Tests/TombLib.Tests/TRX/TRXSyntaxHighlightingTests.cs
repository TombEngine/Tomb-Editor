using ICSharpCode.AvalonEdit.Highlighting;
using System.Text.RegularExpressions;
using System.Windows.Media;
using TombLib.Scripting.TRX;
using TombLib.Scripting.TRX.Resources;
using TombLib.Scripting.TRX.Services;
using TombLib.Scripting.UI.Highlighting;
using TombLib.Scripting.UI.TRX.Highlighting;

namespace TombLib.Tests;

[TestClass]
public class TRXSyntaxHighlightingTests
{
	[TestMethod]
	public void HighlightingContract_AllIHighlightingDefinitionMembersAreUsable()
	{
		var schemaService = new TRXGameFlowSchemaService(TRXResourcePaths.GetGameFlowSchemaPath());
		var highlighting = new TrxSyntaxHighlighting(new TrxColorScheme(), schemaService);

		Assert.AreEqual("TRX Rules", highlighting.Name);
		Assert.IsNotNull(highlighting.MainRuleSet);
		Assert.IsFalse(highlighting.NamedHighlightingColors.Any());
		Assert.IsNotNull(highlighting.Properties);
		Assert.AreEqual(0, highlighting.Properties.Count);
		Assert.IsNull(highlighting.GetNamedColor("anything"));
		Assert.IsNull(highlighting.GetNamedRuleSet("DoesNotExist"));
		Assert.IsNotNull(highlighting.GetNamedRuleSet(highlighting.Name));
	}

	[TestMethod]
	public void Patterns_BuildsWithRegexSpecialKeywords_WithoutThrowing()
	{
		string path = WriteFixture("gameflow-regex-keywords.json", RegexSpecialKeywordFixture);

		try
		{
			var schemaService = new TRXGameFlowSchemaService(path);
			var patterns = new TrxPatterns(schemaService);

			// Schema-derived keywords are regex-escaped, so the pattern matches them literally.
			Assert.IsTrue(patterns.Properties.Contains(Regex.Escape("level.foo(")));
			Assert.IsTrue(patterns.Properties.Contains(Regex.Escape("path[0]")));
			Assert.IsTrue(patterns.Properties.Contains(Regex.Escape("cost(1)")));
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public void SyntaxHighlighting_MalformedKeywords_DoesNotThrow()
	{
		string path = WriteFixture("gameflow-regex-keywords.json", RegexSpecialKeywordFixture);

		try
		{
			var schemaService = new TRXGameFlowSchemaService(path);
			var highlighting = new TrxSyntaxHighlighting(new TrxColorScheme(), schemaService);

			// Building the rule set must not throw because schema text produced an invalid regex.
			Assert.IsNotNull(highlighting.MainRuleSet);
			Assert.IsTrue(highlighting.MainRuleSet.Rules.Count > 0);
		}
		finally
		{
			File.Delete(path);
		}
	}

	[TestMethod]
	public void MainRuleSet_HtmlColorNamesOfTheScheme_ColourTheRules()
	{
		var schemaService = new TRXGameFlowSchemaService(TRXResourcePaths.GetGameFlowSchemaPath());
		var scheme = new TrxColorScheme
		{
			Comments = new HighlightingObject { HtmlColor = "SteelBlue" },
			Properties = new HighlightingObject { HtmlColor = "#336699" }
		};

		HighlightingRuleSet ruleSet = new TrxSyntaxHighlighting(scheme, schemaService).MainRuleSet;

		Assert.IsTrue(LegacyHighlightingProbe.HasForeground(ruleSet, Colors.SteelBlue), "a named colour");
		Assert.IsTrue(LegacyHighlightingProbe.HasForeground(ruleSet, Color.FromRgb(0x33, 0x66, 0x99)), "a hex colour");
	}

	[TestMethod]
	public void MainRuleSet_MalformedHighlightingColors_DoesNotThrow()
	{
		var schemaService = new TRXGameFlowSchemaService(TRXResourcePaths.GetGameFlowSchemaPath());
		var scheme = new TrxColorScheme
		{
			Background = "not-a-color",
			Foreground = "not-a-color",
			Comments = new HighlightingObject { HtmlColor = "not-a-color" },
			Properties = new HighlightingObject { HtmlColor = "not-a-color" },
			Values = new HighlightingObject { HtmlColor = "not-a-color" }
		};

		var highlighting = new TrxSyntaxHighlighting(scheme, schemaService);

		// Malformed user-edited color data must not prevent the rule set from being built.
		Assert.IsNotNull(highlighting.MainRuleSet);
		Assert.IsTrue(highlighting.MainRuleSet.Rules.Count > 0);
	}

	private static string WriteFixture(string fileName, string content)
	{
		string path = Path.Combine(Path.GetTempPath(), fileName);

		File.WriteAllText(path, content);

		return path;
	}

	private const string RegexSpecialKeywordFixture =
		"""
		{
		  "type": "object",
		  "properties": {
		    "level.foo(": { "type": "string" },
		    "path[0]": { "type": "string" },
		    "cost(1)": { "type": "integer" }
		  }
		}
		""";
}
