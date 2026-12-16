using System.IO;
using System.Text.RegularExpressions;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The AvalonDock dictionary reads the dock brushes from the palette: it defines no brush under a <c>ResourceKeys</c> key that the
/// palette defines, because a local brush would shadow the palette key and make it dead data, and every palette key of the dock has a reader.
/// </summary>
[TestClass]
public partial class DockPaletteTests
{
    private const string Prefix = "[ResourceKeys.";

    // Read by OverlayButtons.xaml of AvalonDock.Themes.VS2013, which the dock dictionary merges (the docking guides), not by the dictionary itself.
    private static readonly string[] s_readByTheMergedGuides = ["DockingButtonForegroundArrowBrushKey", "DockingButtonForegroundBrushKey"];

    // Defined by the palette for the header of an active floating document window. The floating window template does not apply it, so no template reads it.
    private static readonly string[] s_withoutReader = ["DocumentWellTabSelectedActiveBackground"];

    [GeneratedRegex(@"x:Key=""\{x:Static reskeys:ResourceKeys\.(?<id>\w+)\}""")]
    private static partial Regex DefinitionPattern();

    [GeneratedRegex(@"\{x:Static reskeys:ResourceKeys\.(?<id>\w+)\}")]
    private static partial Regex ReferencePattern();

    [TestMethod]
    public void TheDockDictionary_ShadowsNoPaletteKey()
    {
        string text = ReadTheme();
        HashSet<string> palette = PaletteKeys();

        string[] shadowing = [.. DefinitionPattern().Matches(text).Select(static match => match.Groups["id"].Value).Where(palette.Contains)];

        CollectionAssert.AreEqual(Array.Empty<string>(), shadowing, "Brushes of the dock dictionary that shadow a palette key.");
        Assert.IsTrue(palette.Count > 50, $"Only {palette.Count} dock keys in the palette.");
    }

    [TestMethod]
    public void EveryDockKeyOfThePalette_HasAReaderInTheDockDictionary()
    {
        string text = ReadTheme();
        HashSet<string> read = [.. ReferencePattern().Matches(text).Select(static match => match.Groups["id"].Value)];

        string[] dead = [.. PaletteKeys().Where(id => !read.Contains(id) && !s_readByTheMergedGuides.Contains(id) && !s_withoutReader.Contains(id)).Order(StringComparer.Ordinal)];

        CollectionAssert.AreEqual(Array.Empty<string>(), dead, "Palette dock keys that nothing reads.");
    }

    private static HashSet<string> PaletteKeys()
        => [.. TokenTable.Instance.Aliases.Select(static alias => alias.Key).Concat(TokenTable.Instance.Compat.Select(static entry => entry.Key))
            .Where(static key => key.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(static key => key[Prefix.Length..^1])];

    private static string ReadTheme()
        => File.ReadAllText(Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Styles", "AvalonDock", "Theme.xaml"));
}
