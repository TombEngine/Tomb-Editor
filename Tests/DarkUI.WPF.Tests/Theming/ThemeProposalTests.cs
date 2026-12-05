using System.IO;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>The R7 proposal themes in <c>Themes/proposals</c> resolve completely and without an issue.</summary>
[TestClass]
public class ThemeProposalTests
{
    [TestMethod]
    [DataRow("darkui-light-proposal-color-theme.json", VsCodeThemeKind.Light)]
    [DataRow("darkui-black-proposal-color-theme.json", VsCodeThemeKind.Dark)]
    public void AProposalTheme_ResolvesCompletelyWithoutIssues(string file, VsCodeThemeKind kind)
    {
        string path = Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Themes", "proposals", file);
        string text = File.ReadAllText(path);
        var colors = ReadColors(text);

        var definition = ThemeResolver.Resolve(file, kind, colors, DarkUiSectionReader.Read(text));

        Assert.IsTrue(colors.Count > 0, "The theme file defines no colour.");

        foreach (var token in TokenTable.Instance.Tokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");

        foreach (var token in TokenTable.Instance.LegacyTokens)
            Assert.IsTrue(definition.Colors.ContainsKey(token.Name), $"{token.Name} has no colour.");

        Assert.AreEqual(TokenTable.Instance.Tokens.Count + TokenTable.Instance.LegacyTokens.Count, definition.Colors.Count);
        Assert.AreEqual(0, definition.Issues.Count);
    }

    private static Dictionary<string, Color> ReadColors(string text)
    {
        var options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        using var document = JsonDocument.Parse(text, options);
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var member in document.RootElement.GetProperty("colors").EnumerateObject())
        {
            if (VsCodeColorExpressionParser.Parse(member.Value.GetString() ?? string.Empty) is VsCodeLiteralExpression literal)
                colors[member.Name] = literal.Color;
        }

        return colors;
    }
}