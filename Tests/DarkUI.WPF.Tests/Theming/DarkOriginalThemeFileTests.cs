using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// <c>darkui-dark-original-color-theme.json</c> is the Dark theme as it was before the refinement of its border and hover tokens, kept as a bundled theme file (it is not a
/// member of the <see cref="Theme"/> enum). It resolves completely, without an issue, to the pre-refinement Dark token values. The built-in
/// Dark is the refined theme: it differs from the original in exactly the border and hover overlay tokens listed here.
/// </summary>
[TestClass]
public class DarkOriginalThemeFileTests
{
    private const string FileName = "darkui-dark-original-color-theme.json";

    // The tokens that the refined A Dark changed, with the pre-refinement value (the original file) and the refined value (the built-in Dark).
    private static readonly (string Token, string Original, string Refined)[] s_refined =
    [
        ("Color_Border", "#5C5C5C", "#4F5355"),
        ("Color_Button_Border", "#5C5C5C", "#4F5355"),
        ("Color_Input_Border", "#5C5C5C", "#4F5355"),
        ("Color_Dropdown_Border", "#5C5C5C", "#4F5355"),
        ("Color_Menu_Separator", "#5C5C5C", "#4F5355"),
        ("Color_ScrollBar_Thumb", "#5C5C5C", "#4F5355"),
        ("Color_Toolbar_Border_Overlay_Hover", "#FF5C5C5C", "#FF4F5355"),
        ("Color_StatusBar_Border", "#5C5C5C", "#4F5355"),
        ("Color_Overlay_Hover", "#26FFFFFF", "#1AFFFFFF"),
        ("Color_Button_Overlay_Hover", "#26FFFFFF", "#1AFFFFFF"),
        ("Color_Button_Default_Overlay_Hover", "#26FFFFFF", "#1AFFFFFF"),
        ("Color_List_Overlay_Hover", "#26FFFFFF", "#1AFFFFFF"),
        ("Color_Menu_Overlay_Hover", "#26FFFFFF", "#1AFFFFFF"),
        ("Color_MenuBar_Overlay_Hover", "#26FFFFFF", "#1AFFFFFF")
    ];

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
    public void TheOriginalFile_ReproducesThePreRefinementDarkValuesExactly_AndTheBuiltInDarkDiffersOnlyInTheRefinedTokens()
    {
        var definition = Resolve(BuiltInThemeSources.ReadText(FileName));
        var builtIn = ThemeDefinition.FromBuiltIn(Theme.Dark);
        var refined = s_refined.ToDictionary(static entry => entry.Token, StringComparer.Ordinal);

        foreach (var pair in builtIn.Colors)
        {
            if (refined.TryGetValue(pair.Key, out var entry))
            {
                Assert.AreEqual(TokenTable.ParseColor(entry.Original), definition.Colors[pair.Key], $"{pair.Key} in the original file");
                Assert.AreEqual(TokenTable.ParseColor(entry.Refined), pair.Value, $"{pair.Key} in the built-in Dark");
            }
            else
            {
                Assert.AreEqual(pair.Value, definition.Colors[pair.Key], pair.Key);
            }
        }
    }

    private static ThemeDefinition Resolve(string text)
        => ThemeResolver.Resolve(FileName, VsCodeThemeKind.Dark, BuiltInThemeSources.ReadColors(text), DarkUiSectionReader.Read(text));
}
