using System.Text.Json;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The source files of the built-in Light and Black themes in <c>Themes</c> (rework step R7) resolve completely and without an issue, every
/// token from the theme keys, their <c>darkui</c> overrides or a rule, never from the base theme.
/// </summary>
[TestClass]
public class ThemeSourceFileTests
{
    [TestMethod]
    [DataRow("darkui-light-color-theme.json", VsCodeThemeKind.Light, "DarkUI Light")]
    [DataRow("darkui-black-color-theme.json", VsCodeThemeKind.Dark, "DarkUI Black")]
    public void ASourceTheme_ResolvesCompletelyWithoutIssues(string file, VsCodeThemeKind kind, string name)
    {
        string text = BuiltInThemeSources.ReadText(file);
        var colors = BuiltInThemeSources.ReadColors(text);

        var definition = ThemeResolver.Resolve(file, kind, colors, DarkUiSectionReader.Read(text));

        using (var document = JsonDocument.Parse(text))
            Assert.AreEqual(name, document.RootElement.GetProperty("name").GetString());

        Assert.IsTrue(colors.Count > 0, "The theme file defines no colour.");

        foreach (var token in TokenTable.Instance.Tokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");

        foreach (var token in TokenTable.Instance.LegacyTokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");

        Assert.AreEqual(TokenTable.Instance.Tokens.Count + TokenTable.Instance.LegacyTokens.Count, definition.Colors.Count);
        Assert.AreEqual(0, definition.Issues.Count);
        CollectionAssert.AreEqual(Array.Empty<string>(), definition.BaseThemeTokens.ToArray(), "Tokens that took the colour of the base theme.");
    }
}
