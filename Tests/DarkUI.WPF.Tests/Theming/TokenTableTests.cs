using System.IO;
using System.Windows.Media;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The embedded color token table (rework step R3b) reads into records, and its rules hold: four built-in values per token, an existing
/// target for every alias, and no alpha in a surface.
/// </summary>
[TestClass]
public class TokenTableTests
{
    private static readonly Theme[] s_themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

    [TestMethod]
    public void EveryTokenNamedByAMinimumContrast_IsInTheTable()
    {
        var table = TokenTable.Instance;
        var names = table.Tokens.Select(static token => token.Name).ToHashSet(StringComparer.Ordinal);

        foreach (ColorToken token in table.Tokens)
        {
            if (token.MinContrastOver is { } over)
                Assert.IsTrue(names.Contains(over), $"{token.Name}: minContrastOver names {over}, which is not a token.");

            foreach (string state in token.MinContrastStates ?? [])
                Assert.IsTrue(names.Contains(state), $"{token.Name}: minContrastStates names {state}, which is not a token.");

            if (token.MinContrastOver is not null || token.MinContrastStates is { Count: > 0 })
                Assert.IsNotNull(token.MinContrast, $"{token.Name}: it names what the contrast is measured over but has no minContrast.");
        }
    }
    [TestMethod]
    public void TheTable_HasTheCountsOfTheTokenTable()
    {
        var table = TokenTable.Instance;

        Assert.AreEqual(101, table.Tokens.Count);
        Assert.AreEqual(116, table.Aliases.Count);
        Assert.AreEqual(5, table.LegacyTokens.Count);
    }

    [TestMethod]
    public void EveryToken_HasAValueOnEveryTheme()
    {
        var table = TokenTable.Instance;

        foreach (var token in table.Tokens)
        {
            foreach (var theme in s_themes)
                Assert.IsTrue(token.Values.ContainsKey(theme), $"{token.Name} has no value on {theme}.");
        }

        foreach (var token in table.LegacyTokens)
        {
            foreach (var theme in s_themes)
                Assert.IsTrue(token.Values.ContainsKey(theme), $"{token.Name} has no value on {theme}.");
        }
    }

    [TestMethod]
    public void TokenNames_AreUnique()
    {
        var table = TokenTable.Instance;
        string[] names = [.. table.Tokens.Select(static token => token.Name), .. table.LegacyTokens.Select(static token => token.Name)];

        Assert.AreEqual(names.Length, names.Distinct(StringComparer.Ordinal).Count());
    }

    [TestMethod]
    public void NoTwoTokens_ShareAPrimaryVsCodeKey()
    {
        // The resolver writes a darkui override into the primary key of its token (step a), so two tokens with the same primary key would
        // read each other's override (review 3, S1).
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var token in TokenTable.Instance.Tokens.Where(static token => token.VsCodeKeys.Count > 0))
        {
            string primary = token.VsCodeKeys[0];

            Assert.IsTrue(owners.TryAdd(primary, token.Name), $"{token.Name} and {owners.GetValueOrDefault(primary)} share the primary key {primary}.");
        }
    }

    [TestMethod]
    public void EveryAlias_PointsAtAnExistingToken()
    {
        var table = TokenTable.Instance;
        HashSet<string> names = [.. table.Tokens.Select(static token => token.Name), .. table.LegacyTokens.Select(static token => token.Name)];

        foreach (var alias in table.Aliases)
            Assert.IsTrue(names.Contains(alias.Target), $"{alias.Key} reads {alias.Target}, which is not a token.");

        foreach (var token in table.LegacyTokens.Where(static token => token.Base is not null))
            Assert.IsTrue(names.Contains(token.Base ?? string.Empty), $"{token.Name} follows {token.Base}, which is not a token.");

        Assert.AreEqual(table.Aliases.Count, table.Aliases.Select(static alias => alias.Key).Distinct(StringComparer.Ordinal).Count());
    }

    [TestMethod]
    public void NoSurface_HasAlpha_AndEveryParentIsASurface()
    {
        var table = TokenTable.Instance;
        var byName = table.Tokens.ToDictionary(static token => token.Name, StringComparer.Ordinal);

        foreach (var token in table.Tokens.Where(static token => token.Kind == TokenKind.Surface))
        {
            foreach ((var theme, Color color) in token.Values)
                Assert.AreEqual((byte)255, color.A, $"{token.Name} on {theme} has alpha.");

            if (token.Parent is not null)
                Assert.AreEqual(TokenKind.Surface, byName[token.Parent].Kind, $"{token.Name} has a parent that is not a surface.");
        }
    }

    [TestMethod]
    public void ParseColor_ReadsBothForms()
    {
        Assert.AreEqual(Color.FromRgb(0x3C, 0x3F, 0x41), TokenTable.ParseColor("#3C3F41"));
        Assert.AreEqual(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF), TokenTable.ParseColor("#26FFFFFF"));
        Assert.ThrowsException<InvalidDataException>(() => TokenTable.ParseColor("3C3F41"));
    }
}
