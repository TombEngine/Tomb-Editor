using DarkUI.WPF.Theming.VsCode;
using System.Collections.Concurrent;
using System.IO.Compression;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// The catalog watcher: the catalog is read when it is first asked for, a file dropped into the user's folder appears and a removed
/// one goes, the event is raised on the thread that started the watching, and nothing that runs in the background throws.
/// </summary>
[TestClass]
public class ThemeCatalogWatcherTests
{
    private const string DarkTheme = """
        {
          "name": "Midnight",
          "type": "dark",
          "colors": { "editor.background": "#0A0A1E", "editor.foreground": "#CCCCFF" },
          "tokenColors": [ { "scope": "comment", "settings": { "foreground": "#556677" } } ]
        }
        """;

    [TestMethod]
    public void TheCatalog_ListsTheGivenEntriesThenTheBundledThemesThenTheUsers()
    {
        using var folder = new TempFolder();

        folder.Write("midnight.json", DarkTheme);
        folder.Write("broken.json", "{ nope");

        ThemeCatalogEntry[] builtIn = [BuiltIn("darkui.dark"), BuiltIn("darkui.light")];

        using var watcher = new ThemeCatalogWatcher(Options(folder), builtInEntries: builtIn);
        ThemeCatalog catalog = watcher.Catalog;

        CollectionAssert.AreEqual(new[] { "darkui.dark", "darkui.light" }, catalog.Entries.Take(2).Select(static entry => entry.Id).ToArray());
        Assert.IsTrue(catalog.Entries.Count(static entry => entry.Source == ThemeSource.Bundled) >= 17);
        Assert.IsNotNull(catalog.Find("user.midnight"));
        Assert.AreEqual(1, catalog.Issues.Count, "the broken user theme, and no bundled one");

        ThemeCatalogEntry[] sources = [.. catalog.Entries];

        Assert.IsFalse(sources.SkipWhile(static entry => entry.Source == ThemeSource.BuiltIn).SkipWhile(static entry => entry.Source == ThemeSource.Bundled).Any(static entry => entry.Source != ThemeSource.User), "built-in, then bundled, then user");
        Assert.AreEqual("VS15", catalog.Find("tombide.vs15")?.Label);
    }

    [TestMethod]
    public void TheCatalog_IsReadWhenAskedFor_AndNotBefore()
    {
        using var folder = new TempFolder();
        var reads = new List<string>();

        folder.Write("midnight.json", DarkTheme);

        using var watcher = new ThemeCatalogWatcher(Options(folder), loader: new ThemeFileLoader(readAllText: path => Counted(reads, path)));

        Assert.AreEqual(0, reads.Count, "nothing is read before the catalog is used");

        _ = watcher.Catalog;

        int afterFirst = reads.Count;

        Assert.IsTrue(afterFirst > 17);

        _ = watcher.Catalog;

        Assert.AreEqual(afterFirst, reads.Count, "the catalog is read once");

        watcher.Reload();

        Assert.AreEqual(afterFirst + 1, reads.Count, "a reload reads the user's files only, the bundled themes stay");
    }

    [TestMethod]
    public void AThemeIdUsedByTwoSources_IsAnIssue_AndTheFirstWins()
    {
        using var folder = new TempFolder();

        folder.Write("midnight.json", DarkTheme);

        using var watcher = new ThemeCatalogWatcher(Options(folder), builtInEntries: [BuiltIn("user.midnight"), BuiltIn("tombide.vs15")]);
        ThemeCatalog catalog = watcher.Catalog;

        Assert.AreEqual(ThemeSource.BuiltIn, catalog.Find("user.midnight")?.Source);
        Assert.AreEqual(ThemeSource.BuiltIn, catalog.Find("tombide.vs15")?.Source);
        Assert.AreEqual(2, catalog.Issues.Count, string.Join(Environment.NewLine, catalog.Issues));
        Assert.IsTrue(catalog.Issues.All(static issue => issue.Message.Contains("used twice", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AThemeDroppedIntoTheFolder_AppearsAndARemovedOneGoes() => DispatcherTest.Run(async () =>
    {
        using var folder = new TempFolder();

        string themesFolder = Path.Combine(folder.Path, "Themes");

        // The folder does not exist at the start: watching creates it.
        using var watcher = new ThemeCatalogWatcher(Options(folder, themesFolder, TimeSpan.FromMilliseconds(100)));

        Assert.IsNull(watcher.Catalog.Find("user.midnight"));

        int changes = 0;
        int threadId = -1;

        watcher.CatalogChanged += (_, _) =>
        {
            changes++;
            threadId = Environment.CurrentManagedThreadId;
        };

        watcher.StartWatching();

        Assert.IsTrue(Directory.Exists(themesFolder));

        File.WriteAllText(Path.Combine(themesFolder, "midnight.json"), DarkTheme);

        await DispatcherTest.WaitUntilAsync(() => watcher.Catalog.Find("user.midnight") is not null, TimeSpan.FromSeconds(10), "the dropped theme to appear");
        await DispatcherTest.WaitUntilAsync(() => changes > 0, TimeSpan.FromSeconds(5), "the change event");

        Assert.AreEqual(Environment.CurrentManagedThreadId, threadId, "the event is raised on the thread that started the watching");

        // A broken file dropped in shows its issue; fixing it makes the theme appear.
        File.WriteAllText(Path.Combine(themesFolder, "later.json"), "{ nope");

        await DispatcherTest.WaitUntilAsync(() => watcher.Catalog.Issues.Count == 1, TimeSpan.FromSeconds(10), "the issue of the broken file");

        File.WriteAllText(Path.Combine(themesFolder, "later.json"), DarkTheme.Replace("Midnight", "Later"));

        await DispatcherTest.WaitUntilAsync(() => watcher.Catalog.Find("user.later") is not null && watcher.Catalog.Issues.Count == 0, TimeSpan.FromSeconds(10), "the repaired theme");

        File.Delete(Path.Combine(themesFolder, "midnight.json"));

        await DispatcherTest.WaitUntilAsync(() => watcher.Catalog.Find("user.midnight") is null, TimeSpan.FromSeconds(10), "the removed theme to go");

        Assert.IsNotNull(watcher.Catalog.Find("tombide.vs15"), "a removed theme leaves the bundled ones alone");
    });

    [TestMethod]
    public void Dispose_StopsWatching() => DispatcherTest.Run(async () =>
    {
        using var folder = new TempFolder();

        var watcher = new ThemeCatalogWatcher(Options(folder, debounce: TimeSpan.FromMilliseconds(50)));

        // The catalog is read when it is first used, so it is used before the folder changes.
        _ = watcher.Catalog;

        watcher.StartWatching();
        watcher.Dispose();

        File.WriteAllText(Path.Combine(folder.Path, "midnight.json"), DarkTheme);

        await Task.Delay(400);

        Assert.IsNull(watcher.Catalog.Find("user.midnight"));
        Assert.ThrowsException<ObjectDisposedException>(watcher.StartWatching);
    });

    [TestMethod]
    public void TheDefaultExtractionFolder_IsBesideTheThemesFolder_NotInTheTemporaryFiles()
    {
        string settingsFolder = Path.Combine(Path.GetPathRoot(Path.GetTempPath()) ?? @"C:\", "NoSuchSettings", "TombIDE");
        string userFolder = Path.Combine(settingsFolder, "Themes");

        using var watcher = new ThemeCatalogWatcher(new AppThemeOptions(ThemeSelectionStore.InMemory(), userFolder));

        Assert.AreEqual(Path.Combine(settingsFolder, "Cache", "ThemeExtensions"), watcher.ExtractionFolder);
        Assert.IsFalse(watcher.ExtractionFolder.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase));

        _ = watcher.Catalog;

        Assert.IsFalse(Directory.Exists(settingsFolder), "nothing is created before a vsix needs it");
    }

    [TestMethod]
    public void ReloadsThatRunTogether_NeverFailAndLeaveOneCatalogAndOneUnpackedFolder()
    {
        using var folder = new TempFolder();

        CreateVsix(Path.Combine(folder.Path, "pack.vsix"), ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));

        using var watcher = new ThemeCatalogWatcher(Options(folder));

        // The first read unpacked the extension; the folder goes, so that the reloads below have to unpack it.
        _ = watcher.Catalog;

        Directory.Delete(folder.ExtractionPath, recursive: true);

        ConcurrentBag<int> issueCounts = [];

        Parallel.For(0, 16, _ =>
        {
            watcher.Reload();
            issueCounts.Add(watcher.Catalog.Issues.Count);
        });

        Assert.IsTrue(issueCounts.All(static count => count == 0), "a reload never reports a valid extension as unreadable: " + string.Join(", ", issueCounts));
        Assert.IsNotNull(watcher.Catalog.Entries.SingleOrDefault(static entry => entry.Label == "One"));
        Assert.AreEqual(1, Directory.GetDirectories(folder.ExtractionPath).Length);
    }

    [TestMethod]
    public void AHandlerThatThrows_IsLoggedAndTheWatchingGoesOn()
    {
        using var folder = new TempFolder();

        var logger = new RecordingLogger();

        // The test thread has no synchronization context, so the handlers run on the thread of the timer, where an exception ends the process.
        Assert.IsNull(SynchronizationContext.Current);

        using var watcher = new ThemeCatalogWatcher(Options(folder, debounce: TimeSpan.FromMilliseconds(50)), logger);
        using var afterThrow = new ManualResetEventSlim();

        watcher.CatalogChanged += (_, _) => throw new InvalidOperationException("a handler that fails");
        watcher.CatalogChanged += (_, _) => afterThrow.Set();

        watcher.StartWatching();

        File.WriteAllText(Path.Combine(folder.Path, "midnight.json"), DarkTheme);

        Assert.IsTrue(afterThrow.Wait(TimeSpan.FromSeconds(10)), "the handler after the failing one runs");
        Assert.IsNotNull(watcher.Catalog.Find("user.midnight"));
        Assert.IsTrue(logger.Errors >= 1, "the failure of the handler is logged");

        afterThrow.Reset();

        File.WriteAllText(Path.Combine(folder.Path, "second.json"), DarkTheme.Replace("Midnight", "Second"));

        Assert.IsTrue(afterThrow.Wait(TimeSpan.FromSeconds(10)), "the next change is still read");
        Assert.IsNotNull(watcher.Catalog.Find("user.second"));
    }

    [TestMethod]
    public void ACopyOfTheBundledSetInTheUserFolder_AddsNothing()
    {
        using var folder = new TempFolder();

        CopyFolder(AppThemeOptions.DefaultBundledFolder, folder.Path);
        folder.Write("mine.json", DarkTheme);

        using var watcher = new ThemeCatalogWatcher(Options(folder));
        ThemeCatalog catalog = watcher.Catalog;

        Assert.AreEqual(1, catalog.Entries.Count(static entry => entry.Source == ThemeSource.User));
        Assert.AreEqual(0, catalog.Issues.Count, string.Join(Environment.NewLine, catalog.Issues));
    }

    private static AppThemeOptions Options(TempFolder folder, string? userFolder = null, TimeSpan? debounce = null)
        => new(ThemeSelectionStore.InMemory(), userFolder ?? folder.Path)
        {
            ExtractionFolder = folder.ExtractionPath,
            Debounce = debounce ?? TimeSpan.FromMilliseconds(400)
        };

    private static ThemeCatalogEntry BuiltIn(string id)
        => new(id, id, "DarkUI", ThemeSource.BuiltIn, VsCodeThemeKind.Dark, FilePath: null);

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
        using ZipArchive archive = ZipFile.Open(path, ZipArchiveMode.Create);

        foreach ((string name, string content) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open());

            writer.Write(content);
        }
    }
}
