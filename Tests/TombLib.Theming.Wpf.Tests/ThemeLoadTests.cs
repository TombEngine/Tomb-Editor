using DarkUI.WPF;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using System.Text.RegularExpressions;
using System.Windows.Media;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// One theme file to a <see cref="ThemeDefinition"/> (slice B3): the colours of the file, its <c>darkui</c> section and its text
/// rendering reach the chrome, the kind is the one of CodeKit, the problems of the file and of the section are listed, and the seam is
/// the only reader of what differs between the CodeKit packages.
/// </summary>
[TestClass]
public class ThemeLoadTests
{
    private const string Surface = "Color_Surface";
    private const string Focus = "Color_Focus";

    [TestMethod]
    public void AUserFile_WithColors_ADarkUiOverrideAndAliasedText_ResolvesWithAllThree()
    {
        ThemeDefinition definition = ResolveUserFile(
            """
            {
              "name": "Midnight",
              "type": "dark",
              "colors": { "sideBar.background": "#102030", "editor.foreground": "#CCCCFF" },
              "darkui": { "Color_Focus": "#FF8800", "textRendering": "aliased" }
            }
            """);

        Assert.AreEqual("Midnight", definition.Name);
        Assert.AreEqual(VsCodeThemeKind.Dark, definition.Kind);
        Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), definition.Colors[Surface], "a colour of the file");
        Assert.AreEqual(Color.FromRgb(0xFF, 0x88, 0x00), definition.Colors[Focus], "the override of the darkui section");
        Assert.AreEqual(TokenSource.Override, definition.Sources[Focus]);
        Assert.AreEqual(ThemeTextRendering.Aliased, definition.TextRendering);
        Assert.AreEqual(0, definition.Issues.Count, string.Join(Environment.NewLine, definition.Issues));
        Assert.IsFalse(definition.IsBuiltIn, "a resolved file is never the built-in table");
    }

    [TestMethod]
    public void AFile_WithoutTextRendering_RendersAuto()
    {
        ThemeDefinition definition = ResolveUserFile("""{ "name": "Plain", "type": "dark", "colors": { "sideBar.background": "#102030" } }""");

        Assert.AreEqual(ThemeTextRendering.Auto, definition.TextRendering);
    }

    [TestMethod]
    [DataRow("hc", VsCodeThemeKind.HighContrastDark, true, Theme.Black)]
    [DataRow("hcLight", VsCodeThemeKind.HighContrastLight, false, Theme.Light)]
    public void AHighContrastFile_ResolvesWithTheHighContrastDefaults(string type, VsCodeThemeKind expected, bool isDark, Theme baseTheme)
    {
        const string colors = """ "colors": { "editor.background": "#000000" } """;
        string text = $$"""{ "name": "Contrast", "type": "{{type}}", {{colors}} }""";

        ThemeDefinition definition = ResolveUserFile(text);
        ThemeDefinition expectedDefaults = ThemeResolver.Resolve("Contrast", expected, DarkUiSectionReader.ReadWorkbenchColors(text), new Dictionary<string, Color>());
        ThemeDefinition darkDefaults = ThemeResolver.Resolve("Contrast", VsCodeThemeKind.Dark, DarkUiSectionReader.ReadWorkbenchColors(text), new Dictionary<string, Color>());

        Assert.AreEqual(expected, definition.Kind);
        Assert.AreEqual(isDark, definition.IsDark);
        Assert.AreEqual(baseTheme, definition.BaseTheme);

        foreach ((string name, Color color) in expectedDefaults.Colors)
            Assert.AreEqual(color, definition.Colors[name], name);

        Assert.AreNotEqual(darkDefaults.Colors[Focus], definition.Colors[Focus], "the focus border is not the one of the plain dark defaults");
    }

    [TestMethod]
    public void AFile_WithoutAType_TakesTheKindOfCodeKit()
    {
        // CodeKit decides from the luminance of the background; the type of the darkui section is not used.
        ThemeDefinition light = ResolveUserFile("""{ "name": "Paper", "colors": { "editor.background": "#FAFAFA" } }""");
        ThemeDefinition dark = ResolveUserFile("""{ "name": "Ink", "colors": { "editor.background": "#101010" } }""");
        ThemeDefinition ignoredSectionType = ResolveUserFile("""{ "name": "Ink", "colors": { "editor.background": "#101010" }, "darkui": { "type": "light" } }""");

        Assert.AreEqual(VsCodeThemeKind.Light, light.Kind);
        Assert.IsFalse(light.IsDark);
        Assert.AreEqual(VsCodeThemeKind.Dark, dark.Kind);
        Assert.IsTrue(dark.IsDark);
        Assert.AreEqual(VsCodeThemeKind.Dark, ignoredSectionType.Kind);
    }

    [TestMethod]
    public void TheUiThemeOfTheManifest_DecidesTheKindOfTheDefinition()
    {
        using var folder = new TempFolder();

        folder.Write("themes.json", """{ "themes": [ { "id": "day", "label": "Day", "uiTheme": "vs", "path": "day.json" } ] }""");
        folder.Write("day.json", """{ "type": "dark", "colors": { "editor.background": "#FAFAFA" } }""");

        ThemeCatalogEntry entry = new ThemeFileLoader().ReadBundled(folder.Path).Entries.Single();
        ThemeDefinition definition = ThemeLoad.Resolve(entry.Label, entry.Loaded.Required());

        Assert.AreEqual(VsCodeThemeKind.Light, definition.Kind);
        Assert.AreEqual(entry.Kind, definition.Kind, "the entry and the definition agree");
    }

    [TestMethod]
    public void EveryBundledTheme_Resolves_WithoutAnIssue_AndTheKindOfItsEntry()
    {
        var bundled = new ThemeFileLoader().ReadBundled(AppThemeOptions.DefaultBundledFolder);

        foreach (ThemeCatalogEntry entry in bundled.Entries)
        {
            ThemeDefinition definition = ThemeLoad.Resolve(entry.Label, entry.Loaded.Required());

            Assert.AreEqual(entry.Kind, definition.Kind, entry.Id);
            Assert.AreEqual(entry.IsDark, definition.IsDark, entry.Id);
            Assert.AreEqual(0, definition.Issues.Count, entry.Id + ": " + string.Join(Environment.NewLine, definition.Issues));
            Assert.AreEqual(0, definition.BaseThemeTokens.Count, entry.Id + ": every token takes a colour from the file or the defaults");
        }
    }

    [TestMethod]
    public void TheProblemsOfTheFileAndOfItsSection_AreListed_AndTheThemeStaysUsable()
    {
        using var folder = new TempFolder();

        folder.Write("broken.json", "{\n  \"name\": \"Broken\",\n  \"colors\": { oops }\n}");
        folder.Write("sloppy.json", """{ "name": "Sloppy", "type": "dark", "darkui": { "textRendering": "sharp", "Color_Nope": "#FFFFFF", "Color_Focus": "red" } }""");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        // CodeKit's fault: the file is not a theme, with its place; the fault of the section: the theme is listed and the fault is beside it.
        Assert.IsTrue(user.Issues.Any(static issue => issue.File.EndsWith("broken.json", StringComparison.Ordinal) && issue.Line > 0), "the broken file");
        Assert.AreEqual(1, user.Entries.Count, "only the sloppy theme is listed");
        Assert.AreEqual(3, user.Issues.Count(static issue => issue.File.EndsWith("sloppy.json", StringComparison.Ordinal)), "bad text rendering, unknown token, bad colour");

        ThemeDefinition definition = ThemeLoad.Resolve("Sloppy", user.Entries.Single().Loaded.Required());

        Assert.AreEqual(3, definition.Issues.Count);
        Assert.IsTrue(definition.Issues.Any(static issue => issue.Kind == ThemeIssueKind.InvalidTextRendering));
        Assert.AreEqual(ThemeTextRendering.Auto, definition.TextRendering, "an invalid value renders as auto");
    }

    [TestMethod]
    public void AFile_WhoseColorsSitInAnIncludedFile_ResolvesTheIncludedColors()
    {
        using var folder = new TempFolder();

        folder.Write("child.json", """{ "name": "Child", "type": "dark", "include": "./parent.txt.json" }""");
        folder.Write("parent.txt.json", """{ "colors": { "sideBar.background": "#102030" } }""");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);
        ThemeCatalogEntry child = user.Entries.Single(static entry => entry.Label == "Child");

        Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), ThemeLoad.Resolve(child.Label, child.Loaded.Required()).Colors[Surface]);
    }

    [TestMethod]
    [DataRow("darkui.dark", "dark", Theme.Dark)]
    [DataRow("darkui.light", "light", Theme.Light)]
    public void ACodeTheme_WithADarkUiBase_TakesTheChromeOfTheBuiltInTheme_ExceptWhatItsOwnKeysDefine(string baseId, string type, Theme palette)
    {
        // The shape of the TombIDE code themes: editor keys only.
        string text = $$"""
            {
              "name": "Code", "type": "{{type}}",
              "darkui": { "base": "{{baseId}}" },
              "colors": { "editor.background": "#2C2C2A", "editor.foreground": "#DCDCDC", "descriptionForeground": "#75715E", "editorHoverWidget.foreground": "#F8F8F2" }
            }
            """;

        ThemeDefinition definition = ResolveUserFile(text);
        ThemeDefinition builtIn = ThemeDefinition.FromBuiltIn(palette);
        HashSet<string> fileKeys = [.. DarkUiSectionReader.ReadWorkbenchColors(text).Keys];
        var different = builtIn.Colors.Where(pair => definition.Colors[pair.Key] != pair.Value).Select(static pair => pair.Key).ToList();

        Assert.AreEqual(0, definition.Issues.Count, string.Join(Environment.NewLine, definition.Issues));
        Assert.AreEqual(0, definition.BaseThemeTokens.Count);
        Assert.AreEqual(builtIn.Colors[Surface], definition.Colors[Surface], "the panels are the built-in theme's, not the editor background");

        // A token that differs from the built-in theme takes a key of the file, or is derived (a rule or a VS Code default) from one; nothing else moves.
        foreach (string name in different)
        {
            TokenSource source = definition.Sources[name];

            Assert.IsTrue(source is TokenSource.ThemeKey or TokenSource.Rule or TokenSource.VsCodeDefault, $"{name} differs and comes from {source}");

            if (source == TokenSource.ThemeKey)
                Assert.IsTrue(TokenTable.Instance.Tokens.Single(token => token.Name == name).VsCodeKeys.Any(fileKeys.Contains), name + " takes a key of the file");
        }

        Assert.IsTrue(different.Count < builtIn.Colors.Count / 10, $"most of the chrome is the built-in theme's; {different.Count} tokens differ: {string.Join(", ", different)}");
    }

    [TestMethod]
    public void ACodeTheme_WithoutABase_TakesVsCodeDefaults_AndAnUnknownBaseIsAnIssue()
    {
        const string colors = """ "colors": { "editor.background": "#2C2C2A" } """;
        ThemeDefinition plain = ResolveUserFile($$"""{ "name": "Plain", "type": "dark", {{colors}} }""");
        ThemeDefinition unknown = ResolveUserFile($$"""{ "name": "Unknown", "type": "dark", "darkui": { "base": "darkui.sepia" }, {{colors}} }""");
        ThemeDefinition dark = ThemeDefinition.FromBuiltIn(Theme.Dark);

        Assert.AreNotEqual(dark.Colors["Color_StatusBar_Background"], plain.Colors["Color_StatusBar_Background"], "VS Code's status bar, not Dark's");
        Assert.AreEqual(ThemeIssueKind.UnknownBase, unknown.Issues.Single().Kind);
        CollectionAssert.AreEquivalent(plain.Colors.ToList(), unknown.Colors.ToList(), "an unknown base falls back to VS Code's defaults");
    }

    [TestMethod]
    public void ABase_InAnIncludedFile_IsNotRead()
    {
        // Only the darkui section of the file itself is read, as for its overrides.
        using var folder = new TempFolder();

        folder.Write("child.json", """{ "name": "Child", "type": "dark", "include": "./parent.txt.json", "colors": { "editor.background": "#2C2C2A" } }""");
        folder.Write("parent.txt.json", """{ "darkui": { "base": "darkui.dark" } }""");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);
        ThemeCatalogEntry child = user.Entries.Single(static entry => entry.Label == "Child");
        ThemeDefinition definition = ThemeLoad.Resolve(child.Label, child.Loaded.Required());

        Assert.AreNotEqual(ThemeDefinition.FromBuiltIn(Theme.Dark).Colors["Color_StatusBar_Background"], definition.Colors["Color_StatusBar_Background"]);
    }

    [TestMethod]
    public void EveryTombIdeBundledTheme_NamesTheDarkUiBaseOfItsKind()
    {
        var bundled = new ThemeFileLoader().ReadBundled(AppThemeOptions.DefaultBundledFolder);
        var tombIde = bundled.Entries.Where(static entry => entry.Id.StartsWith("tombide.", StringComparison.Ordinal)).ToList();

        Assert.AreEqual(7, tombIde.Count);

        foreach (ThemeCatalogEntry entry in tombIde)
            Assert.AreEqual(entry.IsDark ? BuiltInThemes.Dark : BuiltInThemes.Light, entry.Loaded.Required().Section.Base, entry.Id);
    }

    [TestMethod]
    public void TheBundledDarkModern_ResolvesTheColorsOfItsIncludeChain()
    {
        // Dark Modern includes Dark+ and Dark VS; the chrome keys that only the bases define must reach the definition, not the defaults.
        ThemeCatalogEntry entry = new ThemeFileLoader().ReadBundled(AppThemeOptions.DefaultBundledFolder).Entries.Single(static entry => entry.Id == "vscode.dark-modern");
        LoadedTheme loaded = entry.Loaded.Required();
        ThemeDefinition definition = ThemeLoad.Resolve(entry.Label, loaded);
        var topFile = DarkUiSectionReader.ReadWorkbenchColors(loaded.Text);
        ThemeDefinition topFileOnly = ThemeResolver.Resolve(entry.Label, ThemeKinds.ToVsCode(loaded.Theme.Kind), topFile, loaded.Section);

        int keyed = definition.Sources.Values.Count(static source => source == TokenSource.ThemeKey);
        int keyedByTopFile = topFileOnly.Sources.Values.Count(static source => source == TokenSource.ThemeKey);

        Assert.IsTrue(loaded.WorkbenchColors.Count > topFile.Count, "the colours of the included files are part of the map");
        Assert.IsTrue(keyed > keyedByTopFile, $"the included colours reach the definition: {keyed} keyed tokens against {keyedByTopFile} from the top file alone");
    }

    [TestMethod]
    public void AVsixTheme_WithAnInclude_ResolvesTheIncludedColors()
    {
        using var folder = new TempFolder();
        string vsix = Path.Combine(folder.Path, "pack.vsix");

        using (var archive = System.IO.Compression.ZipFile.Open(vsix, System.IO.Compression.ZipArchiveMode.Create))
        {
            Write(archive, "extension/package.json", """{ "name": "pack", "contributes": { "themes": [ { "label": "Packed", "uiTheme": "vs-dark", "path": "./themes/packed.json" } ] } }""");
            Write(archive, "extension/themes/packed.json", """{ "include": "./base.json" }""");
            Write(archive, "extension/themes/base.json", """{ "colors": { "sideBar.background": "#102030" } }""");
        }

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);
        ThemeCatalogEntry entry = user.Entries.Single(static entry => entry.Label == "Packed");

        Assert.AreEqual(Color.FromRgb(0x10, 0x20, 0x30), ThemeLoad.Resolve(entry.Label, entry.Loaded.Required()).Colors[Surface]);

        static void Write(System.IO.Compression.ZipArchive archive, string name, string content)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());

            writer.Write(content);
        }
    }

    [TestMethod]
    public void OnlyTheSeam_ReadsTheColorsOfAColorTheme()
    {
        string folder = FindProjectFolder();
        Regex editorColors = new(@"(?<!efinition|CodeKitThemeSeam|ontribution)\.(Editor)?Colors\b", RegexOptions.Compiled);
        List<string> offenders = [];

        foreach (string file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.GetFileName(file) == "CodeKitThemeSeam.cs")
                continue;

            string[] lines = File.ReadAllLines(file);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimStart();

                // A comment or a documentation line may name the member; code may not.
                if (!line.StartsWith("//", StringComparison.Ordinal) && editorColors.IsMatch(line))
                    offenders.Add($"{Path.GetRelativePath(folder, file)}({i + 1}): {line}");
            }
        }

        Assert.AreEqual(0, offenders.Count, "Only CodeKitThemeSeam.cs reads ColorTheme.Colors, so a change of the CodeKit shape is one place:" + Environment.NewLine + string.Join(Environment.NewLine, offenders));
    }

    [TestMethod]
    public void TheSeam_GivesTheEditorColorsAndTheWorkbenchColorsOfTheTheme()
    {
        using var folder = new TempFolder();

        folder.Write("mid.json", """{ "name": "Mid", "type": "dark", "colors": { "editor.background": "#112233", "sideBar.background": "#445566" } }""");

        ThemeCatalogEntry entry = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath).Entries.Single();
        LoadedTheme loaded = entry.Loaded.Required();

        Assert.AreEqual(ArgbColorOf(0x11, 0x22, 0x33), CodeKitThemeSeam.EditorColors(loaded.Theme)["EditorSurfaceBackground"]);
        Assert.AreEqual(Color.FromRgb(0x44, 0x55, 0x66), CodeKitThemeSeam.WorkbenchColors(loaded.Theme)["sideBar.background"]);
        Assert.AreEqual(Color.FromRgb(0x44, 0x55, 0x66), loaded.WorkbenchColors["sideBar.background"]);
    }

    private static Nickelony.Toolkit.ColorSpaces.ArgbColor ArgbColorOf(byte r, byte g, byte b)
        => Nickelony.Toolkit.ColorSpaces.ArgbColor.FromRgb(r, g, b);

    private static ThemeDefinition ResolveUserFile(string text)
    {
        using var folder = new TempFolder();

        folder.Write("theme.json", text);

        ThemeFileLoader.UserThemes user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);
        ThemeCatalogEntry entry = user.Entries.Single();

        return ThemeLoad.Resolve(entry.Label, entry.Loaded.Required());
    }

    private static string FindProjectFolder()
    {
        string? directory = AppContext.BaseDirectory;

        while (directory is not null && !File.Exists(Path.Combine(directory, "Tomb Editor.sln")))
            directory = Path.GetDirectoryName(directory);

        Assert.IsNotNull(directory, "The repository root was not found above " + AppContext.BaseDirectory);

        return Path.Combine(directory, "TombLib", "TombLib.Theming.Wpf");
    }
}
