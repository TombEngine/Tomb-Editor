using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The VS Code exporter (rework step R4, "one theme for the chrome and the code editors") writes the built-in Dark theme as a VS Code colour
/// theme. The round trip reads the file back with the resolver: with the <c>darkui</c> object it must give the built-in values exactly, and
/// that object holds only what the VS Code keys cannot carry, so an edit of <c>colors</c> takes effect. The result is also committed as
/// <c>darkui-dark-color-theme.json</c> for VS Code.
/// </summary>
[TestClass]
public class VsCodeThemeWriterTests
{
    private const string ThemeFileName = "darkui-dark-color-theme.json";

    private static readonly JsonDocumentOptions s_options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private static readonly Lazy<VsCodeThemeExport> s_export = new(ExportDark);

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public void TheDarkExport_ResolvesToExactlyTheBuiltInValues_WithTheDarkUiSection()
    {
        var export = s_export.Value;
        var builtIn = ThemeDefinition.FromBuiltIn(Theme.Dark);

        var definition = Resolve(export.Text, withDarkUiSection: true);

        Assert.AreEqual(VsCodeThemeKind.Dark, definition.Kind);
        Assert.AreEqual(0, definition.Issues.Count);
        Assert.AreEqual(builtIn.Colors.Count, definition.Colors.Count);

        foreach (var pair in builtIn.Colors)
            Assert.AreEqual(pair.Value, definition.Colors[pair.Key], pair.Key);
    }

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.WinRoomEdit)]
    public void EveryBuiltInExport_ResolvesToExactlyTheBuiltInValues_WithTheDarkUiSection(Theme theme)
    {
        // Light and Black are sourced from their theme files (R7), so their exports are not committed: the file in Themes is the source.
        // The exporter still round-trips them, with and without the code colours of the script theme. Classic (WinRoomEdit) has no file at all.
        var builtIn = ThemeDefinition.FromBuiltIn(theme);

        foreach (VsCodeCodeColors? codeColors in new[] { null, VsCodeCodeColors.Read(DefaultDarkScriptThemePath()) })
        {
            string text = VsCodeThemeWriter.Write(builtIn, codeColors).Text;
            var section = DarkUiSectionReader.Read(text);

            var definition = ThemeResolver.Resolve("export", section.Kind ?? VsCodeThemeKind.Dark, ReadColors(text), section);

            Assert.AreEqual(builtIn.Kind, definition.Kind);
            Assert.AreEqual(0, definition.Issues.Count);

            foreach (var pair in builtIn.Colors)
                Assert.AreEqual(pair.Value, definition.Colors[pair.Key], $"{theme}, code colours {codeColors is not null}: {pair.Key}");
        }
    }

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.WinRoomEdit)]
    public void TheDarkUiSection_HoldsOnlyWhatTheVsCodeKeysCannotCarry(Theme theme)
    {
        var builtIn = ThemeDefinition.FromBuiltIn(theme);
        string text = VsCodeThemeWriter.Write(builtIn, VsCodeCodeColors.Read(DefaultDarkScriptThemePath())).Text;
        var section = DarkUiSectionReader.Read(text);
        var colors = ReadColors(text);

        Assert.IsTrue(section.Overrides.Count < builtIn.Colors.Count / 2, $"{theme}: {section.Overrides.Count} of {builtIn.Colors.Count} tokens are in the darkui section.");

        // Every mapped token that is not in the section is carried by its VS Code key alone.
        var withoutSection = ThemeResolver.Resolve("export", builtIn.Kind, colors, new Dictionary<string, Color>());

        foreach (var token in TokenTable.Instance.Tokens.Where(token => token.VsCodeKeys.Count > 0 && !section.Overrides.ContainsKey(token.Name)))
            Assert.AreEqual(builtIn.Colors[token.Name], withoutSection.Colors[token.Name], $"{theme}: {token.Name} is not carried by the keys and not in the section.");

        // Every token in the section is needed: without it the theme no longer resolves to the built-in values.
        foreach (string name in section.Overrides.Keys)
        {
            var others = section.Overrides.Where(pair => pair.Key != name).ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.Ordinal);
            var resolved = ThemeResolver.Resolve("export", builtIn.Kind, colors, others);

            Assert.IsTrue(builtIn.Colors.Any(pair => resolved.Colors[pair.Key] != pair.Value), $"{theme}: {name} is in the section but not needed.");
        }
    }

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.WinRoomEdit)]
    public void EditingColorsOfAnExportedTheme_TakesEffect(Theme theme)
    {
        var builtIn = ThemeDefinition.FromBuiltIn(theme);
        string text = VsCodeThemeWriter.Write(builtIn, null).Text;
        var section = DarkUiSectionReader.Read(text);
        var colors = ReadColors(text);
        var surface = TokenTable.Instance.Tokens.Single(static token => token.Name == "Color_Surface");
        var edited = Color.FromRgb(0x12, 0x34, 0x56);

        Assert.IsFalse(section.Overrides.ContainsKey(surface.Name), $"{theme}: Color_Surface is pinned by the darkui section.");

        colors[surface.VsCodeKeys[0]] = edited;

        var definition = ThemeResolver.Resolve("edited", section.Kind ?? VsCodeThemeKind.Dark, colors, section);

        Assert.AreEqual(edited, definition.Colors[surface.Name], $"{theme}: an edit of {surface.VsCodeKeys[0]} did not reach Color_Surface.");
    }

    [TestMethod]
    public void TheDarkExport_WithoutTheDarkUiSection_CarriesEveryMappedSurfaceAndTextTokenInTheVsCodeKeys()
    {
        var export = s_export.Value;
        var table = TokenTable.Instance;
        var builtIn = ThemeDefinition.FromBuiltIn(Theme.Dark);

        var definition = Resolve(export.Text, withDarkUiSection: false);

        var different = table.Tokens
            .Concat<object>(table.LegacyTokens)
            .Select(static item => item is ColorToken token ? token.Name : ((LegacyToken)item).Name)
            .Where(name => definition.Colors[name] != builtIn.Colors[name])
            .ToArray();

        var report = new StringBuilder();
        report.AppendLine($"VS Code keys only: {different.Length} of {builtIn.Colors.Count} tokens differ from the built-in Dark theme.");

        foreach (string name in different)
            report.AppendLine($"  {name}: built-in {VsCodeThemeWriter.FormatColor(builtIn.Colors[name])}, resolved {VsCodeThemeWriter.FormatColor(definition.Colors[name])} ({definition.Sources[name]})");

        TestContext.WriteLine(report.ToString());

        // The tokens that no VS Code key maps to (raised and accent surfaces, state layers, ...) come from rules in this case, so they may differ.
        var notCarried = table.Tokens
            .Where(static token => token.VsCodeKeys.Count > 0 && token.Kind is TokenKind.Surface or TokenKind.Text)
            .Where(token => different.Contains(token.Name))
            .Select(static token => token.Name)
            .ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), notCarried, "Surface and text tokens with VS Code keys that the keys do not carry.");
    }

    [TestMethod]
    public void TheExport_ReportsTheConflictsOfSharedKeys()
    {
        var export = s_export.Value;

        TestContext.WriteLine($"VS Code keys written: {export.Colors.Count}; conflicts: {export.Conflicts.Count}.");

        foreach (var conflict in export.Conflicts)
        {
            TestContext.WriteLine(
                $"  {conflict.Key}: {conflict.Winner} {VsCodeThemeWriter.FormatColor(conflict.WinnerColor)} kept, {conflict.Loser} {VsCodeThemeWriter.FormatColor(conflict.LoserColor)} skipped");
        }

        // Every key holds a colour that some token of its chain has.
        var builtIn = ThemeDefinition.FromBuiltIn(Theme.Dark);

        foreach (var token in TokenTable.Instance.Tokens.Where(static token => token.VsCodeKeys.Count > 0))
        {
            string primary = export.Colors[token.VsCodeKeys[0]];
            bool lost = export.Conflicts.Any(conflict => conflict.Key == token.VsCodeKeys[0] && conflict.Loser == token.Name);

            if (!lost)
                Assert.AreEqual(VsCodeThemeWriter.FormatColor(builtIn.Colors[token.Name]), primary, token.Name);
        }
    }

    [TestMethod]
    public void TheExport_IsAValidAsciiVsCodeThemeWithTheCodeColorsOfTheDefaultDarkScriptTheme()
    {
        string text = s_export.Value.Text;

        Assert.IsTrue(text.All(static character => character is '\n' or (>= ' ' and <= '~')), "The file has a character that is not ASCII.");

        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;

        Assert.AreEqual("DarkUI Dark", root.GetProperty("name").GetString());
        Assert.AreEqual("dark", root.GetProperty("type").GetString());
        Assert.IsTrue(root.GetProperty("colors").EnumerateObject().Any());
        Assert.IsTrue(root.GetProperty("tokenColors").GetArrayLength() > 0);
        Assert.IsTrue(root.GetProperty("semanticTokenColors").EnumerateObject().Any());
        Assert.IsTrue(root.GetProperty("darkui").EnumerateObject().Count() < (TokenTable.Instance.Tokens.Count + TokenTable.Instance.LegacyTokens.Count) / 2);

        var code = VsCodeCodeColors.Read(DefaultDarkScriptThemePath());

        Assert.AreEqual(code.TokenColors?.ToJsonString(), JsonDocumentToNodeText(root.GetProperty("tokenColors")));
        Assert.AreEqual(code.SemanticTokenColors?.ToJsonString(), JsonDocumentToNodeText(root.GetProperty("semanticTokenColors")));
    }

    [TestMethod]
    public void TheCommittedVsCodeThemeFile_IsTheExportOfTheDarkTheme()
    {
        string path = Path.Combine(RepoPaths.Root, "DarkUI", "DarkUI.WPF", "Themes", ThemeFileName);
        string expected = s_export.Value.Text;

        if (GoldenFiles.Regenerating)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, expected.Replace("\n", "\r\n", StringComparison.Ordinal), new UTF8Encoding(false));

            return;
        }

        Assert.IsTrue(File.Exists(path), $"{RepoPaths.Relative(path)} does not exist. Set {GoldenFiles.RegenerateVariable}=1 and run this test class to write it.");

        string actual = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);

        Assert.AreEqual(expected, actual, $"{RepoPaths.Relative(path)} differs from the export of the Dark theme. If the change is intended, set {GoldenFiles.RegenerateVariable}=1 and run this test class, then commit the file.");
    }

    private static VsCodeThemeExport ExportDark()
        => VsCodeThemeWriter.Write(ThemeDefinition.FromBuiltIn(Theme.Dark), VsCodeCodeColors.Read(DefaultDarkScriptThemePath()));

    // The theme that the script editors use for the Dark chrome: themes.json names it as the default dark theme.
    private static string DefaultDarkScriptThemePath()
    {
        string folder = Path.Combine(RepoPaths.Root, "TombLib", "TombLib.Scripting.Wpf", "Themes");

        using var catalog = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "themes.json")), s_options);
        string id = catalog.RootElement.GetProperty("defaults").GetProperty("dark").GetString() ?? string.Empty;

        string relative = catalog.RootElement.GetProperty("themes").EnumerateArray()
            .Single(theme => theme.GetProperty("id").GetString() == id)
            .GetProperty("path").GetString() ?? string.Empty;

        return Path.Combine(folder, relative);
    }

    private static string JsonDocumentToNodeText(JsonElement element)
        => System.Text.Json.Nodes.JsonNode.Parse(element.GetRawText())?.ToJsonString() ?? string.Empty;

    private static ThemeDefinition Resolve(string text, bool withDarkUiSection)
    {
        var section = DarkUiSectionReader.Read(text);
        var colors = ReadColors(text);

        Assert.AreEqual(VsCodeThemeKind.Dark, section.Kind);

        return withDarkUiSection
            ? ThemeResolver.Resolve("DarkUI Dark", section.Kind ?? VsCodeThemeKind.Dark, colors, section)
            : ThemeResolver.Resolve("DarkUI Dark", section.Kind ?? VsCodeThemeKind.Dark, colors, new Dictionary<string, Color>());
    }

    private static Dictionary<string, Color> ReadColors(string text)
    {
        using var document = JsonDocument.Parse(text, s_options);
        var colors = new Dictionary<string, Color>(StringComparer.Ordinal);

        foreach (var member in document.RootElement.GetProperty("colors").EnumerateObject())
            colors[member.Name] = ((VsCodeLiteralExpression)VsCodeColorExpressionParser.Parse(member.Value.GetString() ?? string.Empty)).Color;

        return colors;
    }
}
