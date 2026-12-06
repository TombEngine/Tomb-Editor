using System.IO;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The built-in theme list (R9, slice A3): the five theme files are embedded, listed with stable ids, and applied by id-bearing records instead of
/// the <see cref="Theme"/> enum.
/// </summary>
[TestClass]
public class BuiltInThemesTests
{
    private static readonly string[] s_ids = ["darkui.dark", "darkui.light", "darkui.black", "darkui.classic", "darkui.dark-original"];

    [TestMethod]
    public void TheList_HasFiveThemesWithUniqueIds_InTheDocumentedOrder()
    {
        CollectionAssert.AreEqual(s_ids, BuiltInThemes.All.Select(static theme => theme.Id).ToArray());
        CollectionAssert.AreEqual(
            new[] { BuiltInThemes.Dark, BuiltInThemes.Light, BuiltInThemes.Black, BuiltInThemes.Classic, BuiltInThemes.DarkOriginal },
            BuiltInThemes.All.ToArray());
        Assert.AreEqual(5, BuiltInThemes.All.Select(static theme => theme.FileName).Distinct(StringComparer.Ordinal).Count());
        Assert.IsNull(BuiltInThemes.DarkOriginal.Palette);
    }

    [TestMethod]
    public void TheEmbeddedText_EqualsTheFileOnDisk_ForEveryTheme()
    {
        foreach (var theme in BuiltInThemes.All)
            Assert.AreEqual(BuiltInThemeSources.ReadText(theme.FileName), theme.ReadText(), theme.Id);
    }

    [TestMethod]
    public void TheThemesFolderOnDisk_HasNoFileThatIsNotListed()
    {
        var onDisk = Directory.GetFiles(BuiltInThemeSources.ThemesFolder, "*.json").Select(static path => Path.GetFileName(path)).Order(StringComparer.Ordinal);
        var listed = BuiltInThemes.All.Select(static theme => theme.FileName).Order(StringComparer.Ordinal);

        CollectionAssert.AreEqual(listed.ToArray(), onDisk.ToArray());
    }

    [TestMethod]
    public void GetDefinition_OfAThemeWithAPalette_EqualsFromBuiltIn()
    {
        foreach (var theme in BuiltInThemes.All.Where(static theme => theme.Palette is not null))
        {
            var expected = ThemeDefinition.FromBuiltIn(theme.Palette!.Value);
            var actual = theme.GetDefinition();

            Assert.AreEqual(expected.Name, actual.Name, theme.Id);
            Assert.AreEqual(expected.Kind, actual.Kind, theme.Id);
            Assert.AreEqual(theme.Kind, actual.Kind, theme.Id);
            Assert.AreEqual(expected.BaseTheme, actual.BaseTheme, theme.Id);
            Assert.AreEqual(expected.TextRendering, actual.TextRendering, theme.Id);
            CollectionAssert.AreEquivalent(expected.Colors.ToList(), actual.Colors.ToList(), theme.Id);
            CollectionAssert.AreEquivalent(expected.Sources.ToList(), actual.Sources.ToList(), theme.Id);
            Assert.IsTrue(actual.IsDark == (theme.Kind is VsCodeThemeKind.Dark), theme.Id);
        }
    }

    [TestMethod]
    public void DarkOriginal_ResolvesFromItsFile_WithNoBaseThemeToken_AndIsKept()
    {
        var definition = BuiltInThemes.DarkOriginal.GetDefinition();

        Assert.AreEqual("Dark (Original)", definition.Name);
        Assert.AreEqual(VsCodeThemeKind.Dark, definition.Kind);
        Assert.AreEqual(0, definition.BaseThemeTokens.Count, "Tokens that took the colour of the base theme.");
        Assert.AreEqual(0, definition.Issues.Count);
        Assert.AreEqual(TokenTable.Instance.Tokens.Count + TokenTable.Instance.LegacyTokens.Count, definition.Colors.Count);
        Assert.AreSame(definition, BuiltInThemes.DarkOriginal.GetDefinition());
    }

    [TestMethod]
    public void FromLegacyName_MapsTheFourEnumNames_AndRejectsOthers()
    {
        Assert.AreSame(BuiltInThemes.Dark, BuiltInThemes.FromLegacyName("Dark"));
        Assert.AreSame(BuiltInThemes.Black, BuiltInThemes.FromLegacyName("Black"));
        Assert.AreSame(BuiltInThemes.Light, BuiltInThemes.FromLegacyName("Light"));
        Assert.AreSame(BuiltInThemes.Classic, BuiltInThemes.FromLegacyName("WinRoomEdit"));
        Assert.AreSame(BuiltInThemes.Light, BuiltInThemes.FromLegacyName(" light "));

        foreach (string? other in new[] { null, "", " ", "Classic", "darkui.dark", "1", "-1", "99", "Dark, Light", "Dark (Original)" })
            Assert.IsNull(BuiltInThemes.FromLegacyName(other), other ?? "null");
    }

    [TestMethod]
    public void Find_IgnoresCase_AndFromPalette_FindsEachPalette()
    {
        Assert.AreSame(BuiltInThemes.Black, BuiltInThemes.Find("DarkUI.Black"));
        Assert.AreSame(BuiltInThemes.DarkOriginal, BuiltInThemes.Find("darkui.dark-original"));
        Assert.IsNull(BuiltInThemes.Find("darkui.missing"));
        Assert.IsNull(BuiltInThemes.Find(null));
        Assert.IsNull(BuiltInThemes.FromPalette((Theme)42));

        foreach (var theme in Enum.GetValues<Theme>())
            Assert.AreEqual(theme, BuiltInThemes.FromPalette(theme)?.Palette);
    }

    [TestMethod]
    public void ReadWorkbenchColors_EqualsTheTestHelper_ForEveryFile()
    {
        foreach (var theme in BuiltInThemes.All)
        {
            string text = BuiltInThemeSources.ReadText(theme.FileName);
            var expected = BuiltInThemeSources.ReadColors(text);
            var actual = DarkUiSectionReader.ReadWorkbenchColors(text);

            Assert.IsTrue(expected.Count > 50, $"{theme.Id} has {expected.Count} colours.");
            CollectionAssert.AreEquivalent(expected.ToList(), actual.ToList(), theme.Id);
        }
    }

    [TestMethod]
    public void ReadWorkbenchColors_SkipsWhatItCannotRead_AndNeverThrowsOnBadText()
    {
        var colors = DarkUiSectionReader.ReadWorkbenchColors("""
            {
              // a comment
              "include": "./other.json",
              "colors": {
                "editor.background": "#102030",
                "editor.foreground": "#AABBCC80",
                "list.hoverBackground": "darken(#102030, 0.5)",
                "broken": 5,
                "alsoBroken": "#12",
              }
            }
            """);

        Assert.AreEqual(2, colors.Count);
        Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), colors["editor.background"]);
        Assert.AreEqual(Color.FromArgb(0x80, 0xAA, 0xBB, 0xCC), colors["editor.foreground"]);

        Assert.AreEqual(0, DarkUiSectionReader.ReadWorkbenchColors("{ not json").Count);
        Assert.AreEqual(0, DarkUiSectionReader.ReadWorkbenchColors("[]").Count);
        Assert.AreEqual(0, DarkUiSectionReader.ReadWorkbenchColors("""{ "name": "No colours" }""").Count);
        Assert.AreEqual(0, DarkUiSectionReader.ReadWorkbenchColors("""{ "colors": [] }""").Count);
    }

    [TestMethod]
    public void ApplyingABuiltInTheme_MakesItCurrent()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                foreach (var theme in BuiltInThemes.All)
                {
                    ThemeManager.Apply(theme);

                    var expected = theme.GetDefinition();

                    Assert.AreEqual(expected.Name, ThemeManager.Current.Name, theme.Id);
                    Assert.AreEqual(expected.BaseTheme, Defaults.CurrentTheme, theme.Id);
                    Assert.AreEqual(expected.Colors["Color_Control_Background"], ThemeManager.Current.Colors["Color_Control_Background"], theme.Id);
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
