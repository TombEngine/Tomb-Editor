using System.Windows.Media;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>The top-level <c>darkui</c> object of a VS Code theme file reads into token overrides, and problems become issues instead of exceptions.</summary>
[TestClass]
public class DarkUiSectionReaderTests
{
    [TestMethod]
    public void Read_TakesTheTypeAndTheOverrides_WithCommentsAndTrailingCommas()
    {
        const string text = """
            {
              // A comment.
              "type": "light",
              "colors": { "foreground": "#112233", },
              "darkui": {
                "Color_Focus": "#FF000080", /* alpha last, as in VS Code */
                "Color_Surface": "#abc",
              },
            }
            """;

        var section = DarkUiSectionReader.Read(text);

        Assert.AreEqual(VsCodeThemeKind.Light, section.Kind);
        Assert.AreEqual(0, section.Issues.Count);
        Assert.AreEqual(2, section.Overrides.Count);
        Assert.AreEqual(Color.FromArgb(0x80, 0xFF, 0x00, 0x00), section.Overrides["Color_Focus"]);
        Assert.AreEqual(Color.FromRgb(0xAA, 0xBB, 0xCC), section.Overrides["Color_Surface"]);
    }

    [TestMethod]
    [DataRow("dark", VsCodeThemeKind.Dark)]
    [DataRow("light", VsCodeThemeKind.Light)]
    [DataRow("hc", VsCodeThemeKind.HighContrastDark)]
    [DataRow("hcDark", VsCodeThemeKind.HighContrastDark)]
    [DataRow("hcLight", VsCodeThemeKind.HighContrastLight)]
    public void Read_KnowsTheThemeTypes(string type, VsCodeThemeKind expected)
    {
        var section = DarkUiSectionReader.Read($"{{ \"type\": \"{type}\" }}");

        Assert.AreEqual(expected, section.Kind);
        Assert.AreEqual(0, section.Issues.Count);
    }

    [TestMethod]
    public void Read_WithoutTheMembers_GivesNoKindAndNoOverrides()
    {
        var section = DarkUiSectionReader.Read("{ \"colors\": { } }");

        Assert.IsNull(section.Kind);
        Assert.AreEqual(0, section.Overrides.Count);
        Assert.AreEqual(0, section.Issues.Count);
        Assert.IsNull(section.Base);
    }

    [TestMethod]
    [DataRow("darkui.dark")]
    [DataRow("DarkUI.Light")]
    [DataRow("darkui.black")]
    public void Read_TakesTheBase_ByTheIdOfABuiltInTheme_NotAsAToken(string id)
    {
        var section = DarkUiSectionReader.Read($$"""{ "type": "dark", "darkui": { "base": "{{id}}", "Color_Focus": "#FF0000" } }""");

        Assert.AreEqual(BuiltInThemes.Find(id), section.Base);
        Assert.AreEqual(1, section.Overrides.Count, "base is not a token");
        Assert.AreEqual(0, section.Issues.Count);
    }

    [TestMethod]
    [DataRow("\"darkui.sepia\"")]
    [DataRow("42")]
    public void Read_ReportsABaseThatIsNoBuiltInTheme_AndHasNoBase(string value)
    {
        var section = DarkUiSectionReader.Read($$"""{ "darkui": { "base": {{value}} } }""");

        Assert.IsNull(section.Base);
        Assert.AreEqual(ThemeIssueKind.UnknownBase, section.Issues.Single().Kind);
    }

    [TestMethod]
    public void Read_ReportsUnknownNamesAndBadColours_AndKeepsTheGoodOnes()
    {
        const string text = """
            {
              "type": "sepia",
              "darkui": {
                "Color_Focus": "#FF0000",
                "Color_DoesNotExist": "#FF0000",
                "Color_Text": "red",
                "Color_Selection": "#12",
                "Color_Border": 5,
                "Color_Surface": "@Color_Text"
              }
            }
            """;

        var section = DarkUiSectionReader.Read(text);

        Assert.IsNull(section.Kind);
        CollectionAssert.AreEquivalent(new[] { "Color_Focus" }, section.Overrides.Keys.ToArray());
        Assert.AreEqual(1, section.Issues.Count(static issue => issue.Kind == ThemeIssueKind.InvalidType));
        Assert.AreEqual(1, section.Issues.Count(static issue => issue.Kind == ThemeIssueKind.UnknownToken && issue.Subject == "Color_DoesNotExist"));

        string[] badColours = [.. section.Issues.Where(static issue => issue.Kind == ThemeIssueKind.InvalidColor).Select(static issue => issue.Subject)];

        CollectionAssert.AreEquivalent(new[] { "Color_Text", "Color_Selection", "Color_Border", "Color_Surface" }, badColours);
    }

    [TestMethod]
    public void Read_AcceptsLegacyTokenNames()
    {
        var section = DarkUiSectionReader.Read("{ \"darkui\": { \"Legacy_Color_Border_Low\": \"#010203\" } }");

        Assert.AreEqual(0, section.Issues.Count);
        Assert.AreEqual(Color.FromRgb(1, 2, 3), section.Overrides["Legacy_Color_Border_Low"]);
    }

    [TestMethod]
    public void Read_ReportsInvalidJsonAndAWrongSection_WithoutThrowing()
    {
        var broken = DarkUiSectionReader.Read("{ \"darkui\": ");
        var notObject = DarkUiSectionReader.Read("[ 1, 2 ]");
        var wrongSection = DarkUiSectionReader.Read("{ \"darkui\": [ \"Color_Focus\" ] }");

        Assert.AreEqual(ThemeIssueKind.InvalidJson, broken.Issues.Single().Kind);
        Assert.AreEqual(ThemeIssueKind.InvalidJson, notObject.Issues.Single().Kind);
        Assert.AreEqual(ThemeIssueKind.InvalidSection, wrongSection.Issues.Single().Kind);
        Assert.AreEqual(0, broken.Overrides.Count + notObject.Overrides.Count + wrongSection.Overrides.Count);
    }

    [TestMethod]
    [DataRow("auto", ThemeTextRendering.Auto)]
    [DataRow("grayscale", ThemeTextRendering.Grayscale)]
    [DataRow("cleartype", ThemeTextRendering.ClearType)]
    [DataRow("aliased", ThemeTextRendering.Aliased)]
    [DataRow("Aliased", ThemeTextRendering.Aliased)]
    [DataRow("ClearType", ThemeTextRendering.ClearType)]
    public void Read_TakesTheTextRenderingOfTheDarkUiObject_WithoutAnIssue(string value, ThemeTextRendering expected)
    {
        var section = DarkUiSectionReader.Read($"{{ \"darkui\": {{ \"textRendering\": \"{value}\", \"Color_Focus\": \"#FF0000\" }} }}");

        Assert.AreEqual(expected, section.TextRendering);
        Assert.AreEqual(0, section.Issues.Count);
        CollectionAssert.AreEquivalent(new[] { "Color_Focus" }, section.Overrides.Keys.ToArray());
    }

    [TestMethod]
    public void Read_WithoutTextRendering_IsAuto()
    {
        Assert.AreEqual(ThemeTextRendering.Auto, DarkUiSectionReader.Read("{ \"darkui\": { \"Color_Focus\": \"#FF0000\" } }").TextRendering);
        Assert.AreEqual(ThemeTextRendering.Auto, DarkUiSectionReader.Read("{ \"type\": \"dark\" }").TextRendering);
        Assert.AreEqual(ThemeTextRendering.Auto, DarkUiSectionReader.Read("{ \"darkui\": [ ] }").TextRendering);
    }

    [TestMethod]
    [DataRow("\"sharp\"")]
    [DataRow("\"\"")]
    [DataRow("true")]
    [DataRow("3")]
    [DataRow("null")]
    public void Read_FallsBackToAutoAndReportsAnIssue_ForAnInvalidTextRendering(string json)
    {
        var section = DarkUiSectionReader.Read($"{{ \"darkui\": {{ \"textRendering\": {json}, \"Color_Focus\": \"#FF0000\" }} }}");

        Assert.AreEqual(ThemeTextRendering.Auto, section.TextRendering);

        var issue = section.Issues.Single();

        Assert.AreEqual(ThemeIssueKind.InvalidTextRendering, issue.Kind);
        Assert.AreEqual("textRendering", issue.Subject);
        CollectionAssert.AreEquivalent(new[] { "Color_Focus" }, section.Overrides.Keys.ToArray(), "The other members are kept.");
    }

    [TestMethod]
    public void TheResolver_CarriesTheTextRenderingToTheDefinition_AndKeepsTheIssue()
    {
        var aliased = ThemeResolver.Resolve(
            "Aliased", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), DarkUiSectionReader.Read("{ \"darkui\": { \"textRendering\": \"aliased\" } }"));
        var invalid = ThemeResolver.Resolve(
            "Invalid", VsCodeThemeKind.Dark, new Dictionary<string, Color>(), DarkUiSectionReader.Read("{ \"darkui\": { \"textRendering\": \"sharp\" } }"));

        Assert.AreEqual(ThemeTextRendering.Aliased, aliased.TextRendering);
        Assert.AreEqual(ThemeTextRendering.Auto, invalid.TextRendering);
        Assert.AreEqual(ThemeIssueKind.InvalidTextRendering, invalid.Issues.Single().Kind);
    }
}
