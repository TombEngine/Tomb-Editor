using ICSharpCode.AvalonEdit.Highlighting;
using System.Windows.Media;
using TombLib.Scripting.ClassicScript.Mnemonics;
using TombLib.Scripting.UI.ClassicScript.Highlighting;
using TombLib.Scripting.UI.Highlighting;

namespace TombLib.Tests;

[TestClass]
public class ClassicScriptSyntaxHighlightingTests
{
	[TestMethod]
	public void MainRuleSet_IsRebuiltWhenMnemonicCatalogReloads()
	{
		var highlighting = new ClassicScriptSyntaxHighlighting(new ClassicScriptColorScheme());
		HighlightingRuleSet first = highlighting.MainRuleSet;

		// Reloading the shared catalog bumps the snapshot version, which must invalidate the cache.
		int versionBefore = ClassicScriptMnemonicCatalogService.CurrentSnapshotVersion;
		new ClassicScriptMnemonicCatalogService().Reload();
		int versionAfter = ClassicScriptMnemonicCatalogService.CurrentSnapshotVersion;

		Assert.AreNotEqual(versionBefore, versionAfter);
		Assert.AreNotSame(first, highlighting.MainRuleSet);
	}

	[TestMethod]
	public void MainRuleSet_CommandAndSectionRegexesComeFromCatalog()
	{
		var highlighting = new ClassicScriptSyntaxHighlighting(new ClassicScriptColorScheme());
		HighlightingRuleSet ruleSet = highlighting.MainRuleSet;

		HighlightingRule sectionsRule = ruleSet.Rules.First(rule => rule.Regex.IsMatch("[Level]"));
		HighlightingRule oldCommandsRule = ruleSet.Rules.First(rule => rule.Regex.IsMatch("Legend=") && !rule.Regex.IsMatch("[Level]"));
		HighlightingRule newCommandsRule = ruleSet.Rules.First(rule => rule.Regex.IsMatch("AddEffect=") && !rule.Regex.IsMatch("Legend="));

		Assert.IsTrue(sectionsRule.Regex.IsMatch("[Options]"));
		Assert.IsTrue(sectionsRule.Regex.IsMatch("[Title]"));

		Assert.IsTrue(oldCommandsRule.Regex.IsMatch("AnimatingMIP="));
		Assert.IsTrue(oldCommandsRule.Regex.IsMatch("Cut=")); // A classic command without help text is still a classic command.
		Assert.IsTrue(oldCommandsRule.Regex.IsMatch("FMV=")); // FMV is one classic command in the compiler.

		Assert.IsTrue(newCommandsRule.Regex.IsMatch("AddEffect="));
		Assert.IsFalse(newCommandsRule.Regex.IsMatch("FMV="));

		Assert.IsFalse(newCommandsRule.Regex.IsMatch("#DEFINE=")); // Directives are not command alternatives.
	}

	[TestMethod]
	public void MainRuleSet_MalformedHighlightingColors_DoesNotThrow()
	{
		var scheme = new ClassicScriptColorScheme
		{
			Background = "not-a-color",
			Foreground = "not-a-color",
			Comments = new HighlightingObject { HtmlColor = "not-a-color" },
			Sections = new HighlightingObject { HtmlColor = "not-a-color" },
			NewCommands = new HighlightingObject { HtmlColor = "not-a-color" }
		};

		var highlighting = new ClassicScriptSyntaxHighlighting(scheme);

		// Malformed user-edited color data must not prevent the rule set from being built.
		Assert.IsNotNull(highlighting.MainRuleSet);
		Assert.IsTrue(highlighting.MainRuleSet.Rules.Count > 0);
	}

	[TestMethod]
	public void MainRuleSet_HtmlColorNamesOfTheScheme_ColourTheRules()
	{
		// The default schemes (VS15, NG Center) name their colours in HTML words; the parser of the highlighter must read them as well as #hex.
		var scheme = new ClassicScriptColorScheme
		{
			Sections = new HighlightingObject { HtmlColor = "SteelBlue" },
			Comments = new HighlightingObject { HtmlColor = "#336699" }
		};

		HighlightingRuleSet ruleSet = new ClassicScriptSyntaxHighlighting(scheme).MainRuleSet;

		Assert.IsTrue(LegacyHighlightingProbe.HasForeground(ruleSet, Colors.SteelBlue), "a named colour");
		Assert.IsTrue(LegacyHighlightingProbe.HasForeground(ruleSet, Color.FromRgb(0x33, 0x66, 0x99)), "a hex colour");
	}

	[TestMethod]
	public void HighlightingContract_AllIHighlightingDefinitionMembersAreUsable()
	{
		var highlighting = new ClassicScriptSyntaxHighlighting(new ClassicScriptColorScheme());

		Assert.AreEqual("ClassicScript Rules", highlighting.Name);
		Assert.IsNotNull(highlighting.MainRuleSet);
		Assert.IsFalse(highlighting.NamedHighlightingColors.Any());
		Assert.IsNotNull(highlighting.Properties);
		Assert.AreEqual(0, highlighting.Properties.Count);
		Assert.IsNull(highlighting.GetNamedColor("anything"));
		Assert.IsNull(highlighting.GetNamedRuleSet("DoesNotExist"));
		Assert.IsNotNull(highlighting.GetNamedRuleSet(highlighting.Name));
	}
}
