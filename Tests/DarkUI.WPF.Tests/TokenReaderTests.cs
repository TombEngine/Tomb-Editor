using System.Text.RegularExpressions;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests;

/// <summary>
/// DarkUI's own templates read the component tokens of their family (review 3, M2), so a VS Code theme that sets <c>input.border</c>,
/// <c>statusBar.background</c> or <c>tab.activeForeground</c> changes what the control draws. Two scans guard it: every token that a VS Code key
/// maps to has a reader inside DarkUI.WPF, except a short and justified list; and the old alias keys are read no more often than the ceiling,
/// which can only go down.
/// </summary>
[TestClass]
public class TokenReaderTests
{
    private const string ProductFolder = "DarkUI/DarkUI.WPF";

    /// <summary>
    /// The number of reads of an old alias key (<c>Brush_Background</c>, <c>Color_Highlight</c>, <c>Dock_Gap</c> and the others of the alias list of
    /// <c>darkui-tokens.json</c>) inside DarkUI.WPF. It may be lowered, never raised: a template reads the token that owns the colour instead.
    /// </summary>
    private const int AliasReadCeiling = 0;

    // The palette files define keys, and the parity reference of the Dark palette (DarkColors, deleted after R3d) still names the old ones.
    private static readonly string[] s_paletteFiles =
    [
        "DarkUI/DarkUI.WPF/Dictionaries/DarkColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/DarkColors.xaml.cs",
        "DarkUI/DarkUI.WPF/Dictionaries/BlackColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/LightColors.xaml",
        "DarkUI/DarkUI.WPF/ClassicRoomEdit/ClassicColors.xaml",
        "DarkUI/DarkUI.WPF/Dictionaries/DesignTime.xaml"
    ];

    /// <summary>
    /// The tokens that a VS Code key maps to and that no DarkUI.WPF template reads, each with the cause. An entry may only be added with a cause that
    /// names what reads it later; the list must stay short.
    /// </summary>
    private static readonly Dictionary<string, string> s_unread = new(StringComparer.Ordinal)
    {
        ["Color_Accent"] = "No DarkUI template draws an accent stroke yet; the hosts read it (active editor tab bar, badges).",
        ["Color_Text_Error"] = "Status text: read by the hosts and the bridge only; DarkUI has no template that draws error text.",
        ["Color_Text_Warning"] = "Status text: read by the hosts and the bridge only; DarkUI has no template that draws warning text.",
        ["Color_Text_Info"] = "Status text: read by the hosts and the bridge only; DarkUI has no template that draws info text.",
        ["Color_Text_Highlight"] = "Matched text: read by the hosts only; DarkUI has no template that draws it.",
        ["Color_ProgressBar_Fill"] = "Blue on Light and Black, while the ProgressBar draws its percent text in Color_Text over the fill (3B3B3B on 005FB8 on Light): waits for a text on fill token (R7)."
    };

    [TestMethod]
    public void EveryTokenThatAVsCodeKeyMapsTo_HasAReaderInDarkUi_ExceptTheList()
    {
        var reads = ReadResourceKeys();
        var problems = new List<string>();

        foreach (var token in TokenTable.Instance.Tokens.Where(static token => token.VsCodeKeys.Count > 0))
        {
            bool read = reads.Contains(token.Name) || reads.Contains(ThemeDictionaryBuilder.BrushKey(token.Name)) || ReadsThroughTheDock(token.Name);

            if (!read && !s_unread.ContainsKey(token.Name))
                problems.Add($"{token.Name} ({string.Join(", ", token.VsCodeKeys)}) is read by no DarkUI.WPF template. Read it where its family draws it, or list it with a cause.");

            if (read && s_unread.ContainsKey(token.Name))
                problems.Add($"{token.Name} is read now: remove it from the list of unread tokens.");
        }

        foreach (string name in s_unread.Keys.Where(name => !TokenTable.Instance.Tokens.Any(token => token.Name == name && token.VsCodeKeys.Count > 0)))
            problems.Add($"{name} is on the list of unread tokens but is not a token with a VS Code key.");

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void TheUnreadList_StaysShort()
        => Assert.IsTrue(s_unread.Count <= 6, "The list of unread tokens grows: give the token a reader instead.");

    [TestMethod]
    public void TheOldAliasKeys_AreReadNoMoreOftenThanTheCeiling()
    {
        var aliases = TokenTable.Instance.Aliases.Select(static alias => alias.Key).Where(static key => !key.StartsWith('[')).ToHashSet(StringComparer.Ordinal);
        var found = new SortedDictionary<string, int>(StringComparer.Ordinal);

        foreach (SourceFile file in ProductFiles())
        {
            foreach (string key in ReadKeys(file).Where(aliases.Contains))
                found[$"{file.RelativePath}|{key}"] = found.GetValueOrDefault($"{file.RelativePath}|{key}") + 1;
        }

        int count = found.Values.Sum();

        Assert.IsTrue(
            count <= AliasReadCeiling,
            $"DarkUI.WPF reads old alias keys {count} time(s) and the ceiling is {AliasReadCeiling}. Read the token of the family instead:{Environment.NewLine}"
            + string.Join(Environment.NewLine, found.Select(static pair => $"{pair.Key} x{pair.Value}")));
    }

    [TestMethod]
    public void TheScans_FindTheReadsThatTheyShould()
    {
        // A scan that read nothing would pass both tests above.
        var reads = ReadResourceKeys();

        Assert.IsTrue(reads.Contains("Brush_Text"), "The scan does not see Brush_Text.");
        Assert.IsTrue(reads.Contains("Brush_Input_Border"), "The scan does not see Brush_Input_Border.");
        Assert.IsTrue(reads.Contains("Color_List_Header_Background"), "The scan does not see a colour read.");
        Assert.IsTrue(ProductFiles().Count(static file => file.IsXaml) > 30, "The scan reads too few XAML files.");
        Assert.IsTrue(ReadKeys(new SourceFile("a.cs", "x.SetResourceReference(p, \"Brush_Background\");")).Contains("Brush_Background"), "The scan does not see a key in C#.");
        Assert.IsTrue(ReadKeys(new SourceFile("a.xaml", "<Setter Value=\"{DynamicResource Brush_Background_Low}\" />")).Contains("Brush_Background_Low"), "The scan does not see a key in XAML.");
        Assert.IsFalse(ReadKeys(new SourceFile("a.xaml", "<SolidColorBrush x:Key=\"Dock_Gap\" />")).Any(), "The scan takes a definition for a read.");
        Assert.IsTrue(TokenTable.Instance.Aliases.Count(static alias => !alias.Key.StartsWith('[')) > 40, "The alias list is not read.");
    }

    // The files of the product below DarkUI.WPF that draw: without the palette files that define the keys, and without the theming code that names them.
    private static IEnumerable<SourceFile> ProductFiles()
        => SourceScanner.FilesBelow(ProductFolder).Where(static file => !s_paletteFiles.Contains(file.RelativePath, StringComparer.Ordinal)
            && !file.RelativePath.StartsWith($"{ProductFolder}/Theming/", StringComparison.Ordinal));

    private static HashSet<string> ReadResourceKeys()
        => [.. ProductFiles().SelectMany(ReadKeys)];

    // The dock reads a ResourceKeys brush by its member, and the palette defines the key as an alias of a token.
    private static bool ReadsThroughTheDock(string tokenName)
    {
        string[] members = [.. TokenTable.Instance.Aliases
            .Where(alias => alias.Key.StartsWith("[ResourceKeys.", StringComparison.Ordinal) && alias.Target == tokenName)
            .Select(static alias => alias.Key["[ResourceKeys.".Length..^1])];

        return members.Any(member => ProductFiles().Any(file => file.IsXaml && file.Code.Contains($"ResourceKeys.{member}}}", StringComparison.Ordinal)));
    }

    // The keys that a file reads: a resource reference in XAML, a string literal in C#. A definition with x:Key is not a read.
    private static IEnumerable<string> ReadKeys(SourceFile file)
        => file.IsXaml
            ? Regex.Matches(file.Code, @"\{\s*(?:DynamicResource|StaticResource)\s+(?:ResourceKey\s*=\s*)?(?<key>[A-Za-z]\w*)\s*\}").Select(static match => match.Groups["key"].Value)
            : Regex.Matches(file.Code, "\"(?<key>(?:Brush|Color|Opacity|Dock|DarkUI|DropShadow|Legacy)_?\\w*)\"").Select(static match => match.Groups["key"].Value);
}
