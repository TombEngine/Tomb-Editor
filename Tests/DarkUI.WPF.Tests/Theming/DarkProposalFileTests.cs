using System.IO;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The Dark refinement proposals in <c>Themes/proposals</c> (rework step R7) are proposals, not built-in themes, but each resolves
/// completely and without an issue, so that the owner can try them as theme files.
/// </summary>
[TestClass]
public class DarkProposalFileTests
{
    [TestMethod]
    [DataRow("darkui-dark-refined-a-color-theme.json")]
    [DataRow("darkui-dark-refined-b-color-theme.json")]
    public void ADarkProposal_ResolvesCompletelyWithoutIssues(string file)
    {
        string text = File.ReadAllText(Path.Combine(BuiltInThemeSources.ThemesFolder, "proposals", file));
        var colors = BuiltInThemeSources.ReadColors(text);

        var definition = ThemeResolver.Resolve(file, VsCodeThemeKind.Dark, colors, DarkUiSectionReader.Read(text));

        Assert.IsTrue(colors.Count > 0, "The proposal file defines no colour.");
        Assert.AreEqual(TokenTable.Instance.Tokens.Count + TokenTable.Instance.LegacyTokens.Count, definition.Colors.Count);
        Assert.AreEqual(0, definition.Issues.Count);
        CollectionAssert.AreEqual(Array.Empty<string>(), definition.BaseThemeTokens.ToArray(), "Tokens that took the colour of the base theme.");

        foreach (var token in TokenTable.Instance.Tokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");
    }
}
