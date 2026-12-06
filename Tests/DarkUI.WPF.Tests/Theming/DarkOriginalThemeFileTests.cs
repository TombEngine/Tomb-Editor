using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// <c>darkui-dark-original-color-theme.json</c> is the Dark theme as it was before the R7 refinement, kept as a bundled theme file (it is not a
/// member of the <see cref="Theme"/> enum). It resolves completely, without an issue, to the pre-refinement Dark token values.
/// </summary>
[TestClass]
public class DarkOriginalThemeFileTests
{
    private const string FileName = "darkui-dark-original-color-theme.json";

    [TestMethod]
    public void TheOriginalFile_IsNamedAndResolvesCompletelyWithoutIssues()
    {
        string text = BuiltInThemeSources.ReadText(FileName);

        using var document = JsonDocument.Parse(text);

        Assert.AreEqual("DarkUI Dark (Original)", document.RootElement.GetProperty("name").GetString());

        var definition = Resolve(text);

        Assert.AreEqual(VsCodeThemeKind.Dark, definition.Kind);
        Assert.AreEqual(TokenTable.Instance.Tokens.Count + TokenTable.Instance.LegacyTokens.Count, definition.Colors.Count);
        Assert.AreEqual(0, definition.Issues.Count);
        CollectionAssert.AreEqual(Array.Empty<string>(), definition.BaseThemeTokens.ToArray(), "Tokens that took the colour of the base theme.");
    }

    [TestMethod]
    public void TheOriginalFile_ReproducesThePreRefinementDarkValuesExactly()
    {
        var definition = Resolve(BuiltInThemeSources.ReadText(FileName));
        var builtIn = ThemeDefinition.FromBuiltIn(Theme.Dark);

        foreach (var pair in builtIn.Colors)
            Assert.AreEqual(pair.Value, definition.Colors[pair.Key], pair.Key);
    }

    private static ThemeDefinition Resolve(string text)
        => ThemeResolver.Resolve(FileName, VsCodeThemeKind.Dark, BuiltInThemeSources.ReadColors(text), DarkUiSectionReader.Read(text));
}
