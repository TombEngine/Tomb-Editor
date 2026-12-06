using DarkUI.WPF.Theming.VsCode;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.TextMate;
using Nickelony.Toolkit.ColorSpaces;
using System.IO.Compression;
using System.Text.Json;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The file loader of the catalog: every theme of the shipped bundled folder reads, the manifest is consistent with the files, includes
/// resolve, a theme that cannot be read is skipped with its reason, and the user's folder takes JSON files and extensions.
/// </summary>
[TestClass]
public class ThemeFileLoaderTests
{
    private const string DarkTheme = """
        {
          "name": "Midnight",
          "type": "dark",
          "colors": { "editor.background": "#0A0A1E", "editor.foreground": "#CCCCFF" },
          "tokenColors": [ { "scope": "comment", "settings": { "foreground": "#556677" } } ]
        }
        """;

    private static string BundledFolder
        => AppThemeOptions.DefaultBundledFolder;

    // The bundled themes

    [TestMethod]
    public void ReadBundled_ReadsEveryThemeOfTheManifestWithoutAnIssue()
    {
        var bundled = new ThemeFileLoader().ReadBundled(BundledFolder);
        int listed = ReadManifestEntries().Count;

        Assert.AreEqual(0, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));
        Assert.AreEqual(listed, bundled.Entries.Count);
        Assert.IsTrue(bundled.Entries.Count >= 17, "the bundled themes are all there");
        Assert.IsTrue(bundled.Entries.All(static entry => entry.Source == ThemeSource.Bundled && entry.Loaded is not null));
    }

    [TestMethod]
    public void Manifest_HasUniqueIdsAndLabels()
    {
        IReadOnlyList<JsonElement> entries = ReadManifestEntries();
        string[] ids = [.. entries.Select(static entry => entry.GetProperty("id").GetString().Required())];
        string[] labels = [.. entries.Select(static entry => entry.GetProperty("label").GetString().Required())];

        CollectionAssert.AreEqual(ids.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), ids, "ids are unique");
        CollectionAssert.AreEqual(labels.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), labels, "labels are unique, so the list is unambiguous");
    }

    [TestMethod]
    public void Manifest_EveryPathExists_AndEveryThemeFileIsListedOrIsAnIncludeBase()
    {
        HashSet<string> listed = [.. ReadManifestEntries().Select(static entry => Normalize(entry.GetProperty("path").GetString().Required()))];

        foreach (string path in listed)
            Assert.IsTrue(File.Exists(Path.Combine(BundledFolder, path)), $"The manifest lists '{path}', which is not in the folder.");

        // The files that listed themes include, through any number of levels.
        HashSet<string> bases = [];
        Queue<string> pending = new(listed);

        while (pending.Count > 0)
        {
            string current = pending.Dequeue();
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(BundledFolder, current)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            if (document.RootElement.TryGetProperty("include", out JsonElement include) && include.GetString() is { } included)
            {
                string target = Normalize(Path.Combine(Path.GetDirectoryName(current) ?? string.Empty, included));

                if (bases.Add(target))
                    pending.Enqueue(target);
            }
        }

        string[] unlisted =
        [
            .. Directory.EnumerateFiles(BundledFolder, "*.json", SearchOption.AllDirectories)
                .Select(file => Normalize(Path.GetRelativePath(BundledFolder, file)))
                .Where(file => file != ThemeFileLoader.ManifestFileName && !listed.Contains(file) && !bases.Contains(file))
        ];

        Assert.AreEqual(0, unlisted.Length, "Every theme file is listed in themes.json or is the include base of one that is: " + string.Join(", ", unlisted));
    }

    [TestMethod]
    public void Bundled_FolderShipsTheLicenceOfEveryUpstreamTheme_AndNoReadme()
    {
        foreach (string folder in new[] { "VSCode", "OneDarkPro", "TokyoNight", "Ayu" })
            Assert.IsTrue(File.Exists(Path.Combine(BundledFolder, folder, "LICENSE.txt")), $"The licence of {folder} ships with its themes.");

        Assert.IsFalse(File.Exists(Path.Combine(BundledFolder, "README.md")), "the README stays in the repository");
    }

    [TestMethod]
    public void Kinds_FollowTheUiThemeOfTheManifest_NotTheTypeOfTheFile()
    {
        var bundled = new ThemeFileLoader().ReadBundled(BundledFolder);

        Assert.AreEqual(VsCodeThemeKind.Dark, Find(bundled, "tombide.vs15").Kind);
        Assert.AreEqual(VsCodeThemeKind.Light, Find(bundled, "vscode.light-modern").Kind);
        Assert.AreEqual(VsCodeThemeKind.HighContrastDark, Find(bundled, "vscode.dark-high-contrast").Kind);
        Assert.AreEqual(VsCodeThemeKind.HighContrastLight, Find(bundled, "vscode.light-high-contrast").Kind);

        // Tokyo Night Light declares "type": "dark" upstream; the manifest says vs, so the theme is light.
        Assert.AreEqual(VsCodeThemeKind.Light, Find(bundled, "tokyo-night-light").Kind);
        Assert.AreEqual(ColorThemeKind.Light, Find(bundled, "tokyo-night-light").Loaded.Required().Theme.Kind);
    }

    [TestMethod]
    public void ABundledEntry_KeepsTheTextOfItsFileAndTheStamp()
    {
        ThemeCatalogEntry entry = Find(new ThemeFileLoader().ReadBundled(BundledFolder), "tombide.vs15");
        LoadedTheme loaded = entry.Loaded.Required();
        var info = new FileInfo(entry.FilePath.Required());

        Assert.AreEqual(File.ReadAllText(info.FullName), loaded.Text);
        Assert.AreEqual(info.Length, loaded.Length);
        Assert.AreEqual(info.LastWriteTimeUtc, loaded.LastWriteTimeUtc);
        Assert.AreEqual(Path.GetFullPath(Path.Combine(BundledFolder, "TombIDE", "vs15-color-theme.json")), entry.FilePath);
    }

    [TestMethod]
    public void Include_ChainsResolve_TheIncludingFileWins()
    {
        using var folder = new TempFolder();

        folder.Write("themes.json", """{ "themes": [ { "id": "top", "label": "Top", "uiTheme": "vs-dark", "path": "top.json" } ] }""");
        folder.Write("top.json", """{ "include": "./mid.json", "colors": { "editor.background": "#111111" }, "tokenColors": [ { "scope": "top.scope", "settings": { "foreground": "#aa0000" } } ] }""");
        folder.Write("mid.json", """{ "include": "./sub/base.json", "colors": { "editor.background": "#222222", "editor.foreground": "#bbbbbb" }, "tokenColors": [ { "scope": "mid.scope", "settings": { "foreground": "#00aa00" } } ] }""");
        folder.Write("sub/base.json", """{ "colors": { "editor.foreground": "#cccccc", "editor.selectionBackground": "#333333" }, "tokenColors": [ { "scope": "base.scope", "settings": { "foreground": "#0000aa" } } ] }""");

        var bundled = new ThemeFileLoader().ReadBundled(folder.Path);

        Assert.AreEqual(0, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));

        ColorTheme theme = bundled.Entries.Single().Loaded.Required().Theme;
        var resolver = new TextMateScopeResolver(theme.TokenTheme);

        Assert.AreEqual("#AA0000", Hex(resolver.Resolve(["top.scope"])), "the rule of the including file");
        Assert.AreEqual("#00AA00", Hex(resolver.Resolve(["mid.scope"])), "the rule of the middle file");
        Assert.AreEqual("#0000AA", Hex(resolver.Resolve(["base.scope"])), "the rule of the base");

        // The editor colours follow the same chain, and are read through the seam: no other file reads ColorTheme.Colors.
        IReadOnlyDictionary<string, ArgbColor> editorColors = CodeKitThemeSeam.EditorColors(theme);

        Assert.AreEqual(Rgb(0x11, 0x11, 0x11), editorColors["EditorSurfaceBackground"], "the colour of the including file");
        Assert.AreEqual(Rgb(0xBB, 0xBB, 0xBB), editorColors["EditorSurfaceForeground"], "the colour of the middle file over the base");
        Assert.AreEqual(Rgb(0x33, 0x33, 0x33), editorColors["EditorSurfaceSelectionBrush"], "the colour that only the base has");
    }

    [TestMethod]
    public void BundledDarkModern_InheritsTheRulesOfItsBases()
    {
        ThemeCatalogEntry darkModern = Find(new ThemeFileLoader().ReadBundled(BundledFolder), "vscode.dark-modern");
        var resolver = new TextMateScopeResolver(darkModern.Loaded.Required().Theme.TokenTheme);

        // keyword.control is set by dark_plus and dark_vs, not by dark_modern itself.
        Assert.IsNotNull(resolver.Resolve(["source.lua", "keyword.control.lua"]).Foreground);
        Assert.IsNotNull(resolver.Resolve(["source.lua", "comment.line.double-dash.lua"]).Foreground);
    }

    [TestMethod]
    public void ATheme_ThatCannotBeRead_IsLoggedAndSkipped_NeverFatal()
    {
        using var folder = new TempFolder();

        folder.Write(
            "themes.json",
            """
            { "themes": [
              { "id": "good", "label": "Good", "uiTheme": "vs-dark", "path": "good.json" },
              { "id": "broken", "label": "Broken", "uiTheme": "vs-dark", "path": "broken.json" },
              { "id": "missing", "label": "Missing", "uiTheme": "vs-dark", "path": "missing.json" },
              { "id": "badkind", "label": "Bad kind", "uiTheme": "purple", "path": "good.json" },
              { "id": "good", "label": "Again", "uiTheme": "vs-dark", "path": "good.json" },
              { "id": "outside", "label": "Outside", "uiTheme": "vs", "path": "../outside.json" },
              { "label": "No id", "uiTheme": "vs", "path": "good.json" }
            ] }
            """);
        folder.Write("good.json", """{ "name": "Good", "colors": { "editor.background": "#101010" } }""");
        folder.Write("broken.json", "{\n  \"name\": \"Broken\",\n  \"colors\": { oops }\n}");

        var logger = new RecordingLogger();
        var bundled = new ThemeFileLoader(logger).ReadBundled(folder.Path);

        Assert.AreEqual("good", bundled.Entries.Single().Id, "only the good theme is in the catalog");
        Assert.AreEqual(6, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));
        Assert.AreEqual(6, logger.Warnings, "each skipped theme is logged");

        ThemeFileIssue broken = bundled.Issues.Single(static issue => issue.File.EndsWith("broken.json", StringComparison.Ordinal));

        Assert.AreEqual(3, broken.Line, "the reader's place of the fault");
        Assert.IsTrue(broken.Column > 0);
        Assert.IsTrue(bundled.Issues.Any(static issue => issue.Message.Contains("purple", StringComparison.Ordinal)));
        Assert.IsTrue(bundled.Issues.Any(static issue => issue.Message.Contains("used twice", StringComparison.Ordinal)));
        Assert.IsTrue(bundled.Issues.Any(static issue => issue.Message.Contains("leaves the themes folder", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AMissingOrBrokenManifest_GivesAnEmptyListAndTheReason()
    {
        using var folder = new TempFolder();
        var loader = new ThemeFileLoader();

        var missing = loader.ReadBundled(folder.Path);

        Assert.AreEqual(0, missing.Entries.Count);
        Assert.AreEqual(1, missing.Issues.Count);

        folder.Write("themes.json", "{ \"themes\": [\n  { \"id\": \n");

        var broken = loader.ReadBundled(folder.Path);

        Assert.AreEqual(0, broken.Entries.Count);
        Assert.IsTrue(broken.Issues.Single().Line > 0, "the line of the fault in the manifest");
    }

    [TestMethod]
    public void EachTopFile_IsReadOnce_AndIncludesAreNotReadThroughTheReader()
    {
        using var folder = new TempFolder();
        var reads = new List<string>();

        folder.Write("themes.json", """{ "themes": [ { "id": "top", "label": "Top", "uiTheme": "vs-dark", "path": "top.json" }, { "id": "two", "label": "Two", "uiTheme": "vs", "path": "two.json" } ] }""");
        folder.Write("top.json", """{ "include": "./base.json", "colors": { "editor.background": "#111111" } }""");
        folder.Write("base.json", """{ "tokenColors": [ { "scope": "base.scope", "settings": { "foreground": "#0000aa" } } ] }""");
        folder.Write("two.json", """{ "colors": { "editor.background": "#ffffff" } }""");

        var bundled = new ThemeFileLoader(readAllText: path => Counted(reads, path)).ReadBundled(folder.Path);

        Assert.AreEqual(2, bundled.Entries.Count);
        CollectionAssert.AreEquivalent(
            new[] { Path.Combine(folder.Path, "top.json"), Path.Combine(folder.Path, "two.json") },
            reads,
            "one read for each top file, none for the file that is included");

        reads.Clear();

        folder.Write("user/a.json", DarkTheme);
        folder.Write("user/b.json", DarkTheme.Replace("Midnight", "Other"));

        var user = new ThemeFileLoader(readAllText: path => Counted(reads, path)).ReadUser(Path.Combine(folder.Path, "user"), folder.ExtractionPath);

        Assert.AreEqual(2, user.Entries.Count);
        Assert.AreEqual(2, reads.Count);
        Assert.AreEqual(2, reads.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    // The user's folder

    [TestMethod]
    public void ADroppedJsonTheme_Appears_WithItsNameItsKindAndTheCustomOrigin()
    {
        using var folder = new TempFolder();

        folder.Write("midnight.json", DarkTheme);
        folder.Write("daylight-theme.json", """{ "type": "light", "colors": { "editor.background": "#FAFAFA" } }""");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.AreEqual(2, user.Entries.Count);

        ThemeCatalogEntry midnight = user.Entries.Single(static entry => entry.Id == "user.midnight");

        Assert.AreEqual("Midnight", midnight.Label);
        Assert.AreEqual(ThemeCatalogEntry.UserOrigin, midnight.Origin);
        Assert.AreEqual(VsCodeThemeKind.Dark, midnight.Kind);
        Assert.AreEqual(ThemeSource.User, midnight.Source);
        Assert.AreEqual(Path.Combine(folder.Path, "midnight.json"), midnight.FilePath);

        ThemeCatalogEntry daylight = user.Entries.Single(static entry => entry.Id == "user.daylight-theme");

        Assert.AreEqual("daylight-theme", daylight.Label, "a theme without a name is labelled by its file");
        Assert.AreEqual(VsCodeThemeKind.Light, daylight.Kind);
    }

    [TestMethod]
    public void ADroppedTheme_ThatIncludesAnotherFile_ResolvesTheInclude()
    {
        using var folder = new TempFolder();

        folder.Write("child.json", """{ "name": "Child", "include": "./parent.txt.json", "colors": { "editor.background": "#101010" } }""");
        folder.Write("parent.txt.json", """{ "tokenColors": [ { "scope": "keyword", "settings": { "foreground": "#FF0000" } } ] }""");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        // The parent is a theme file of the folder as well and is listed; the child shows the rule it inherits.
        ThemeCatalogEntry child = user.Entries.Single(static entry => entry.Label == "Child");

        Assert.IsTrue(child.Loaded.Required().Theme.TokenTheme.Rules.Any(static rule => rule.Scope == "keyword"), "the rule of the included file");
    }

    [TestMethod]
    public void ASampleVsixExtension_Appears_WithItsThemesLabelsKindsAndIncludes()
    {
        using var folder = new TempFolder();

        CreateVsix(
            Path.Combine(folder.Path, "sample-theme.vsix"),
            ("extension/package.json", """
                {
                  "name": "sample-theme", "displayName": "%displayName%",
                  "contributes": { "themes": [
                    { "label": "Sample Dark", "uiTheme": "vs-dark", "path": "./themes/sample-dark.json" },
                    { "label": "%lightLabel%", "uiTheme": "vs", "path": "./themes/sample-light.json" }
                  ] }
                }
                """),
            ("extension/package.nls.json", """{ "displayName": "Sample Pack", "lightLabel": "Sample Light" }"""),
            ("extension/themes/sample-dark.json", """{ "name": "ignored", "include": "./base.json", "colors": { "editor.background": "#202020" } }"""),
            ("extension/themes/base.json", """{ "tokenColors": [ { "scope": "string", "settings": { "foreground": "#00FF00" } } ] }"""),
            ("extension/themes/sample-light.json", """{ "colors": { "editor.background": "#FFFFFF" } }"""),
            ("[Content_Types].xml", "<Types/>"));

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.AreEqual(2, user.Entries.Count);

        ThemeCatalogEntry dark = user.Entries.Single(static entry => entry.Label == "Sample Dark");

        Assert.AreEqual("user.sample-theme.sample-dark", dark.Id);
        Assert.AreEqual("Sample Pack", dark.Origin, "the display name of the package, localized");
        Assert.AreEqual(VsCodeThemeKind.Dark, dark.Kind);
        Assert.AreEqual(ThemeSource.User, dark.Source);
        Assert.IsTrue(dark.Loaded.Required().Theme.TokenTheme.Rules.Any(static rule => rule.Scope == "string"), "the include inside the extension resolves");

        ThemeCatalogEntry light = user.Entries.Single(static entry => entry.Label == "Sample Light");

        Assert.AreEqual(VsCodeThemeKind.Light, light.Kind, "the uiTheme of the package gives the kind");
    }

    [TestMethod]
    public void AVsix_IsUnpackedOnce_AndAgainWhenItChanges()
    {
        using var folder = new TempFolder();
        var loader = new ThemeFileLoader();

        string vsix = Path.Combine(folder.Path, "pack.vsix");
        string extraction = folder.ExtractionPath;

        CreateVsix(vsix, ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));

        Assert.AreEqual("One", loader.ReadUser(folder.Path, extraction).Entries.Single().Label);

        string[] unpacked = Directory.GetDirectories(extraction);

        Assert.AreEqual(1, unpacked.Length);
        Assert.IsFalse(Directory.EnumerateDirectories(extraction).Any(static folder => Path.GetFileName(folder).StartsWith(".unfinished", StringComparison.Ordinal)), "no unfinished unpacking is left");
        Assert.AreEqual("One", loader.ReadUser(folder.Path, extraction).Entries.Single().Label);
        Assert.AreEqual(1, Directory.GetDirectories(extraction).Length, "the second read reuses the folder");

        CreateVsix(vsix, ("extension/package.json", PackageJson("Two, longer")), ("extension/t.json", DarkTheme));

        Assert.AreEqual("Two, longer", loader.ReadUser(folder.Path, extraction).Entries.Single().Label);

        string[] changed = Directory.GetDirectories(extraction);

        Assert.AreEqual(1, changed.Length, "the old stamp is deleted");
        Assert.AreNotEqual(unpacked[0], changed[0], "a changed file is unpacked again");
    }

    [TestMethod]
    public void ABrokenJsonTheme_ReportsItsFileLineAndColumn_AndTheOthersStillLoad()
    {
        using var folder = new TempFolder();

        folder.Write("good.json", DarkTheme);
        folder.Write("broken.json", "{\n  \"name\": \"Broken\",\n  \"colors\": { \"editor.background\": #FF0000 }\n}\n");

        var logger = new RecordingLogger();
        var user = new ThemeFileLoader(logger).ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual("user.good", user.Entries.Single().Id);

        ThemeFileIssue issue = user.Issues.Single();

        Assert.AreEqual(Path.Combine(folder.Path, "broken.json"), issue.File);
        Assert.AreEqual(3, issue.Line, "the line of the fault");
        Assert.IsTrue(issue.Column > 20, "the column of the fault");
        Assert.AreEqual(1, logger.Warnings);
        StringAssert.Contains(issue.ToString(), "broken.json(3,");
    }

    [TestMethod]
    public void AFault_InAnIncludedFile_NamesThatFile()
    {
        using var folder = new TempFolder();

        folder.Write("top.json", """{ "name": "Top", "include": "./base.json" }""");
        folder.Write("base.json", "{\n  \"tokenColors\": [ { \"scope\": \n");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.IsTrue(user.Issues.Any(static issue => issue.File.EndsWith("base.json", StringComparison.Ordinal) && issue.Line > 0), string.Join(Environment.NewLine, user.Issues));
        Assert.IsFalse(user.Entries.Any(static entry => entry.Label == "Top"));
    }

    [TestMethod]
    public void ABrokenVsix_IsAnIssue_NotAFailure()
    {
        using var folder = new TempFolder();

        File.WriteAllText(Path.Combine(folder.Path, "notazip.vsix"), "this is not a zip file");
        CreateVsix(Path.Combine(folder.Path, "nopackage.vsix"), ("extension/readme.md", "nothing"));
        CreateVsix(Path.Combine(folder.Path, "nothemes.vsix"), ("extension/package.json", """{ "name": "x", "contributes": { "languages": [] } }"""));
        CreateVsix(Path.Combine(folder.Path, "badtheme.vsix"), ("extension/package.json", PackageJson("Bad")), ("extension/t.json", "{ nope"));
        CreateVsix(Path.Combine(folder.Path, "badpackage.vsix"), ("extension/package.json", "{\n  \"name\": \n"));

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Entries.Count);
        Assert.AreEqual(5, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.IsTrue(user.Issues.Any(static issue => issue.File.EndsWith("badpackage.vsix", StringComparison.Ordinal) && issue.Line > 0), "the line in package.json");
    }

    [TestMethod]
    public void AVsixEntry_ThatLeavesTheExtensionFolder_IsRefused_AndWritesNothingOutside()
    {
        using var folder = new TempFolder();

        string extraction = folder.ExtractionPath;
        string escaped = Path.GetFullPath(Path.Combine(extraction, "evil.txt"));

        CreateVsix(
            Path.Combine(folder.Path, "evil.vsix"),
            ("extension/package.json", PackageJson("Evil")),
            ("extension/../../evil.txt", "owned"));

        var user = new ThemeFileLoader().ReadUser(folder.Path, extraction);

        Assert.AreEqual(0, user.Entries.Count);
        Assert.AreEqual(1, user.Issues.Count);
        StringAssert.Contains(user.Issues[0].Message, "leaves");
        Assert.IsFalse(File.Exists(escaped));
        Assert.IsFalse(File.Exists(Path.Combine(folder.Path, "evil.txt")));
    }

    [TestMethod]
    public void FilesThatAreNoThemes_AndSubfolders_AreIgnored()
    {
        using var folder = new TempFolder();
        var loader = new ThemeFileLoader();

        folder.Write("readme.txt", "not a theme");
        folder.Write("sub/inner.json", DarkTheme);

        var user = loader.ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Entries.Count);
        Assert.AreEqual(0, user.Issues.Count);
        Assert.AreEqual(0, loader.ReadUser(Path.Combine(folder.Path, "missing"), folder.ExtractionPath).Issues.Count, "a folder that does not exist is no issue");
    }

    [TestMethod]
    public void AVsix_WhoseUnpackedFilesWereCleanedAway_IsUnpackedAgain()
    {
        using var folder = new TempFolder();
        var loader = new ThemeFileLoader();

        CreateVsix(Path.Combine(folder.Path, "pack.vsix"), ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));

        Assert.AreEqual("One", loader.ReadUser(folder.Path, folder.ExtractionPath).Entries.Single().Label);

        // A cleaner of the temporary files that deletes files one by one by age leaves the folder and its marker behind.
        string unpacked = Directory.GetDirectories(folder.ExtractionPath).Single();

        File.Delete(Path.Combine(unpacked, "extension", "package.json"));

        var user = loader.ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.AreEqual("One", user.Entries.Single().Label);
        Assert.IsTrue(File.Exists(Path.Combine(unpacked, "extension", "package.json")), "the files are back");
    }

    [TestMethod]
    public void TheUnpackedFolders_OfAChangedOrRemovedVsix_AreDeleted()
    {
        using var folder = new TempFolder();
        var loader = new ThemeFileLoader();

        string vsix = Path.Combine(folder.Path, "pack.vsix");

        CreateVsix(vsix, ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));
        loader.ReadUser(folder.Path, folder.ExtractionPath);

        string first = Directory.GetDirectories(folder.ExtractionPath).Single();

        CreateVsix(vsix, ("extension/package.json", PackageJson("Two, longer")), ("extension/t.json", DarkTheme));
        loader.ReadUser(folder.Path, folder.ExtractionPath);

        string second = Directory.GetDirectories(folder.ExtractionPath).Single();

        Assert.AreNotEqual(first, second, "the old stamp is gone, the new one is there");

        File.Delete(vsix);
        loader.ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, Directory.GetDirectories(folder.ExtractionPath).Length, "nothing is left of a vsix that went away");
    }

    [TestMethod]
    public void TheCleanUp_LeavesFoldersAloneThatThisLoaderDidNotMake()
    {
        using var folder = new TempFolder();

        Directory.CreateDirectory(Path.Combine(folder.ExtractionPath, "somebody-else"));
        File.WriteAllText(Path.Combine(folder.ExtractionPath, "somebody-else", "data.txt"), "keep");

        new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.IsTrue(File.Exists(Path.Combine(folder.ExtractionPath, "somebody-else", "data.txt")));
    }

    [TestMethod]
    public void AVsix_WithMoreFilesThanTheCap_IsRefused_AndWritesNothing()
    {
        using var folder = new TempFolder();

        (string Name, string Content)[] entries =
        [
            ("extension/package.json", PackageJson("Many")),
            .. Enumerable.Range(0, ThemeFileLoader.MaxExtractedEntries).Select(static number => ($"extension/files/{number}.txt", "x"))
        ];

        CreateVsix(Path.Combine(folder.Path, "many.vsix"), entries);

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Entries.Count);
        StringAssert.Contains(user.Issues.Single().Message, $"more than {ThemeFileLoader.MaxExtractedEntries} files");
        Assert.IsFalse(Directory.Exists(folder.ExtractionPath) && Directory.EnumerateFileSystemEntries(folder.ExtractionPath).Any(), "nothing was unpacked");
    }

    [TestMethod]
    public void AVsix_WithExactlyTheCapOfFiles_IsAccepted()
    {
        using var folder = new TempFolder();

        (string Name, string Content)[] entries =
        [
            ("extension/package.json", PackageJson("Exact")),
            ("extension/t.json", DarkTheme),
            .. Enumerable.Range(0, ThemeFileLoader.MaxExtractedEntries - 2).Select(static number => ($"extension/files/{number}.txt", "x"))
        ];

        CreateVsix(Path.Combine(folder.Path, "exact.vsix"), entries);

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.AreEqual("Exact", user.Entries.Single().Label);
    }

    [TestMethod]
    public void AVsix_ThatUnpacksToMoreThanTheCap_IsRefused_AndWritesNothing()
    {
        using var folder = new TempFolder();
        string bomb = Path.Combine(folder.Path, "bomb.vsix");

        // Zeros compress to a few kilobytes, so the archive is small and the declared size is over the cap.
        using (ZipArchive archive = ZipFile.Open(bomb, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("extension/package.json").Open()))
                writer.Write(PackageJson("Bomb"));

            using Stream big = archive.CreateEntry("extension/big.bin", CompressionLevel.SmallestSize).Open();
            byte[] zeros = new byte[1024 * 1024];

            for (int megabytes = 0; megabytes <= ThemeFileLoader.MaxExtractedBytes / zeros.Length; megabytes++)
                big.Write(zeros);
        }

        Assert.IsTrue(new FileInfo(bomb).Length < 1024 * 1024, "the archive itself is small");

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(0, user.Entries.Count);
        StringAssert.Contains(user.Issues.Single().Message, "64 MB");
        Assert.IsFalse(Directory.Exists(folder.ExtractionPath) && Directory.EnumerateFileSystemEntries(folder.ExtractionPath).Any(), "nothing was unpacked");
    }

    [TestMethod]
    public void TwoThemesWithTheSameId_TheSecondIsAnIssue_NotSilentlyLost()
    {
        using var folder = new TempFolder();

        // Both give the id user.foo.bar: the file foo.bar.json, and the theme "Bar" of the extension foo.vsix.
        folder.Write("foo.bar.json", DarkTheme);

        CreateVsix(
            Path.Combine(folder.Path, "foo.vsix"),
            ("extension/package.json", """{ "name": "foo", "contributes": { "themes": [ { "label": "Bar", "uiTheme": "vs-dark", "path": "./t.json" }, { "label": "bar!", "uiTheme": "vs-dark", "path": "./t.json" } ] } }"""),
            ("extension/t.json", DarkTheme));

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual(1, user.Entries.Count(static entry => entry.Id == "user.foo.bar"));
        Assert.AreEqual(2, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.IsTrue(user.Issues.All(static issue => issue.Message.Contains("user.foo.bar", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AnUnreadableTopFile_IsAnIssueAtLineOne_NotAFailure()
    {
        using var folder = new TempFolder();

        folder.Write("locked.json", DarkTheme);
        folder.Write("fine.json", DarkTheme.Replace("Midnight", "Fine"));

        var user = new ThemeFileLoader(readAllText: static path => path.EndsWith("locked.json", StringComparison.Ordinal) ? throw new IOException("in use") : File.ReadAllText(path))
            .ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual("user.fine", user.Entries.Single().Id);

        ThemeFileIssue issue = user.Issues.Single();

        Assert.AreEqual(Path.Combine(folder.Path, "locked.json"), issue.File);
        Assert.AreEqual(1, issue.Line);
        StringAssert.Contains(issue.Message, "in use");
    }

    // The old copy of the bundled folder in the user's folder (review 7, decision R7-1)

    [TestMethod]
    public void AUserFolder_ThatHoldsTheBundledSet_ListsOnlyTheRealUserFile()
    {
        using var folder = new TempFolder();

        CopyFolder(BundledFolder, folder.Path);
        folder.Write("mine.json", DarkTheme);

        var logger = new RecordingLogger();
        var user = new ThemeFileLoader(logger).ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual("user.mine", user.Entries.Single().Id, "the bundled files and their manifest are not the user's");
        Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
        Assert.AreEqual(0, logger.Warnings);
    }

    [TestMethod]
    public void AUserFolder_ThatHoldsAManifest_SkipsItAndEveryFileItListsAtTheTopLevel()
    {
        using var folder = new TempFolder();
        var reads = new List<string>();

        folder.Write("themes.json", """{ "themes": [ { "id": "listed", "label": "Listed", "uiTheme": "vs-dark", "path": "listed.json" }, { "id": "sub", "label": "Sub", "uiTheme": "vs-dark", "path": "sub/inner.json" } ] }""");
        folder.Write("listed.json", "{ this is not even valid");
        folder.Write("sub/inner.json", DarkTheme);
        folder.Write("mine.json", DarkTheme);

        var user = new ThemeFileLoader(readAllText: path => Counted(reads, path)).ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual("user.mine", user.Entries.Single().Id);
        Assert.AreEqual(0, user.Issues.Count, "a listed file is skipped without an issue, even a broken one: " + string.Join(Environment.NewLine, user.Issues));
        CollectionAssert.AreEqual(new[] { Path.Combine(folder.Path, "mine.json") }, reads, "a skipped file is not even read");
    }

    [TestMethod]
    public void AUserFolder_WithAManifestThatCannotBeRead_StillSkipsItWithoutAnIssue()
    {
        using var folder = new TempFolder();

        folder.Write("themes.json", "{ \"themes\": [\n  { \"id\": \n");
        folder.Write("mine.json", DarkTheme);

        var user = new ThemeFileLoader().ReadUser(folder.Path, folder.ExtractionPath);

        Assert.AreEqual("user.mine", user.Entries.Single().Id);
        Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
    }

    // The kinds

    [TestMethod]
    [DataRow("vs", ColorThemeKind.Light)]
    [DataRow("vs-dark", ColorThemeKind.Dark)]
    [DataRow("hc-black", ColorThemeKind.HighContrast)]
    [DataRow("hc-light", ColorThemeKind.HighContrastLight)]
    public void TheUiTheme_MapsToTheKindOfCodeKit(string uiTheme, ColorThemeKind expected)
    {
        Assert.IsTrue(ThemeKinds.TryParse(uiTheme, out ColorThemeKind? kind));
        Assert.AreEqual(expected, kind);
    }

    [TestMethod]
    public void AnUnknownUiTheme_DoesNotParse()
    {
        Assert.IsFalse(ThemeKinds.TryParse("purple", out _));
        Assert.IsFalse(ThemeKinds.TryParse(null, out _));
    }

    [TestMethod]
    [DataRow(ColorThemeKind.Dark, VsCodeThemeKind.Dark)]
    [DataRow(ColorThemeKind.Light, VsCodeThemeKind.Light)]
    [DataRow(ColorThemeKind.HighContrast, VsCodeThemeKind.HighContrastDark)]
    [DataRow(ColorThemeKind.HighContrastLight, VsCodeThemeKind.HighContrastLight)]
    public void TheKindOfCodeKit_MapsToTheKindOfVsCode(ColorThemeKind kind, VsCodeThemeKind expected)
        => Assert.AreEqual(expected, ThemeKinds.ToVsCode(kind));

    private static ThemeCatalogEntry Find(ThemeFileLoader.BundledThemes bundled, string id)
        => bundled.Entries.Single(entry => entry.Id == id);

    private static IReadOnlyList<JsonElement> ReadManifestEntries()
    {
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(BundledFolder, ThemeFileLoader.ManifestFileName)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        return [.. manifest.RootElement.GetProperty("themes").EnumerateArray().Select(static entry => entry.Clone())];
    }

    private static string Normalize(string path)
        => Path.GetFullPath(Path.Combine("C:\\root", path)).Substring("C:\\root\\".Length).Replace('\\', '/');

    private static ArgbColor Rgb(byte r, byte g, byte b)
        => ArgbColor.FromRgb(r, g, b);

    private static string Hex(TokenStyle style)
        => style.Foreground is { } color ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : "none";

    private static string Counted(List<string> reads, string path)
    {
        lock (reads)
            reads.Add(path);

        return File.ReadAllText(path);
    }

    private static void CopyFolder(string source, string target)
    {
        Directory.CreateDirectory(target);

        foreach (string file in Directory.EnumerateFiles(source))
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);

        foreach (string folder in Directory.EnumerateDirectories(source))
            CopyFolder(folder, Path.Combine(target, Path.GetFileName(folder)));
    }

    private static string PackageJson(string label)
        => $$"""{ "name": "pack", "contributes": { "themes": [ { "label": "{{label}}", "uiTheme": "vs-dark", "path": "./t.json" } ] } }""";

    private static void CreateVsix(string path, params (string Name, string Content)[] entries)
    {
        if (File.Exists(path))
            File.Delete(path);

        using ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create);

        foreach ((string name, string content) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());

            writer.Write(content);
        }
    }
}
