using Nickelony.CodeKit.ColorThemes;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Theming;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The themes of the user's folder: a Visual Studio Code colour theme file or an extension dropped there appears in the catalog, a
/// broken one reports where it is broken, and the folder is read on start and when it changes.
/// </summary>
[TestClass]
public class ScriptUserThemeTests
{
	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	private const string DarkTheme = """
		{
		  "name": "Midnight",
		  "type": "dark",
		  "colors": { "editor.background": "#0A0A1E", "editor.foreground": "#CCCCFF" },
		  "tokenColors": [ { "scope": "comment", "settings": { "foreground": "#556677" } } ]
		}
		""";

	[TestMethod]
	public void ADroppedJsonTheme_Appears_WithItsNameItsKindAndTheCustomOrigin()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		folder.Write("midnight.json", DarkTheme);
		folder.Write("daylight-theme.json", """{ "type": "light", "colors": { "editor.background": "#FAFAFA" } }""");

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
		Assert.AreEqual(2, user.Themes.Count);

		ScriptTheme midnight = user.Themes.Single(static theme => theme.Id == "user.midnight");

		Assert.AreEqual("Midnight", midnight.Label);
		Assert.AreEqual(ScriptTheme.UserOrigin, midnight.Origin);
		Assert.AreEqual(ColorThemeKind.Dark, midnight.Kind);
		Assert.IsFalse(midnight.IsBundled);
		Assert.AreEqual(Path.Combine(folder.Path, "midnight.json"), midnight.Path);

		ScriptTheme daylight = user.Themes.Single(static theme => theme.Id == "user.daylight-theme");

		Assert.AreEqual("daylight-theme", daylight.Label, "a theme without a name is labelled by its file");
		Assert.AreEqual(ColorThemeKind.Light, daylight.Kind);
	}

	[TestMethod]
	public void ADroppedTheme_ThatIncludesAnotherFile_ResolvesTheInclude()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		folder.Write("child.json", """{ "name": "Child", "include": "./parent.txt.json", "colors": { "editor.background": "#101010" } }""");
		folder.Write("parent.txt.json", """{ "tokenColors": [ { "scope": "keyword", "settings": { "foreground": "#FF0000" } } ] }""");

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		// The parent is a theme file of the folder as well and is listed; the child shows the rule it inherits.
		ScriptTheme child = user.Themes.Single(static theme => theme.Label == "Child");

		Assert.IsTrue(child.Theme.TokenTheme.Rules.Any(static rule => rule.Scope == "keyword"), "the rule of the included file");
	}

	[TestMethod]
	public void ASampleVsixExtension_Appears_WithItsThemesLabelsKindsAndIncludes()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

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

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
		Assert.AreEqual(2, user.Themes.Count);

		ScriptTheme dark = user.Themes.Single(static theme => theme.Label == "Sample Dark");

		Assert.AreEqual("user.sample-theme.sample-dark", dark.Id);
		Assert.AreEqual("Sample Pack", dark.Origin, "the display name of the package, localized");
		Assert.AreEqual(ColorThemeKind.Dark, dark.Kind);
		Assert.IsTrue(dark.Theme.TokenTheme.Rules.Any(static rule => rule.Scope == "string"), "the include inside the extension resolves");

		ScriptTheme light = user.Themes.Single(static theme => theme.Label == "Sample Light");

		Assert.AreEqual(ColorThemeKind.Light, light.Kind, "the uiTheme of the package gives the kind");
	}

	[TestMethod]
	public void AVsix_IsUnpackedOnce_AndAgainWhenItChanges()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		string vsix = Path.Combine(folder.Path, "pack.vsix");
		string extraction = folder.ExtractionPath;

		CreateVsix(vsix, ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));

		Assert.AreEqual("One", ScriptThemeLoader.ReadUser(folder.Path, extraction).Themes.Single().Label);

		string[] unpacked = Directory.GetDirectories(extraction);

		Assert.AreEqual(1, unpacked.Length);
		Assert.IsFalse(Directory.EnumerateDirectories(extraction).Any(static folder => Path.GetFileName(folder).StartsWith(".unfinished", StringComparison.Ordinal)), "no unfinished unpacking is left");
		Assert.AreEqual("One", ScriptThemeLoader.ReadUser(folder.Path, extraction).Themes.Single().Label);
		Assert.AreEqual(1, Directory.GetDirectories(extraction).Length, "the second read reuses the folder");

		CreateVsix(vsix, ("extension/package.json", PackageJson("Two, longer")), ("extension/t.json", DarkTheme));

		Assert.AreEqual("Two, longer", ScriptThemeLoader.ReadUser(folder.Path, extraction).Themes.Single().Label);
		string[] changed = Directory.GetDirectories(extraction);

		Assert.AreEqual(1, changed.Length, "the old stamp is deleted");
		Assert.AreNotEqual(unpacked[0], changed[0], "a changed file is unpacked again");
	}

	[TestMethod]
	public void ABrokenJsonTheme_ReportsItsFileLineAndColumn_AndTheOthersStillLoad()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		folder.Write("good.json", DarkTheme);
		folder.Write("broken.json", "{\n  \"name\": \"Broken\",\n  \"colors\": { \"editor.background\": #FF0000 }\n}\n");

		ListLogger logger = new();
		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath, logger);

		Assert.AreEqual("user.good", user.Themes.Single().Id);

		ScriptThemeIssue issue = user.Issues.Single();

		Assert.AreEqual(Path.Combine(folder.Path, "broken.json"), issue.File);
		Assert.AreEqual(3, issue.Line, "the line of the fault");
		Assert.IsTrue(issue.Column > 20, "the column of the fault");
		Assert.AreEqual(1, logger.Warnings);
		StringAssert.Contains(issue.ToString(), "broken.json(3,");
	}

	[TestMethod]
	public void AFault_InAnIncludedFile_NamesThatFile()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		folder.Write("top.json", """{ "name": "Top", "include": "./base.json" }""");
		folder.Write("base.json", "{\n  \"tokenColors\": [ { \"scope\": \n");

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.IsTrue(user.Issues.Any(static issue => issue.File.EndsWith("base.json", StringComparison.Ordinal) && issue.Line > 0), string.Join(Environment.NewLine, user.Issues));
		Assert.IsFalse(user.Themes.Any(static theme => theme.Label == "Top"));
	}

	[TestMethod]
	public void ABrokenVsix_IsAnIssue_NotAFailure()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		File.WriteAllText(Path.Combine(folder.Path, "notazip.vsix"), "this is not a zip file");
		CreateVsix(Path.Combine(folder.Path, "nopackage.vsix"), ("extension/readme.md", "nothing"));
		CreateVsix(Path.Combine(folder.Path, "nothemes.vsix"), ("extension/package.json", """{ "name": "x", "contributes": { "languages": [] } }"""));
		CreateVsix(Path.Combine(folder.Path, "badtheme.vsix"), ("extension/package.json", PackageJson("Bad")), ("extension/t.json", "{ nope"));
		CreateVsix(Path.Combine(folder.Path, "badpackage.vsix"), ("extension/package.json", "{\n  \"name\": \n"));

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Themes.Count);
		Assert.AreEqual(5, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
		Assert.IsTrue(user.Issues.Any(static issue => issue.File.EndsWith("badpackage.vsix", StringComparison.Ordinal) && issue.Line > 0), "the line in package.json");
	}

	[TestMethod]
	public void AVsixEntry_ThatLeavesTheExtensionFolder_IsRefused_AndWritesNothingOutside()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		string extraction = folder.ExtractionPath;
		string escaped = Path.GetFullPath(Path.Combine(extraction, "evil.txt"));

		CreateVsix(
			Path.Combine(folder.Path, "evil.vsix"),
			("extension/package.json", PackageJson("Evil")),
			("extension/../../evil.txt", "owned"));

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, extraction);

		Assert.AreEqual(0, user.Themes.Count);
		Assert.AreEqual(1, user.Issues.Count);
		StringAssert.Contains(user.Issues[0].Message, "leaves");
		Assert.IsFalse(File.Exists(escaped));
		Assert.IsFalse(File.Exists(Path.Combine(folder.Path, "evil.txt")));
	}

	[TestMethod]
	public void FilesThatAreNoThemes_AndSubfolders_AreIgnored()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		folder.Write("readme.txt", "not a theme");
		folder.Write("sub/inner.json", DarkTheme);

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Themes.Count);
		Assert.AreEqual(0, user.Issues.Count);
		Assert.AreEqual(0, ScriptThemeLoader.ReadUser(Path.Combine(folder.Path, "missing"), folder.ExtractionPath).Issues.Count, "a folder that does not exist is no issue");
	}

	[TestMethod]
	public void Service_ReadsTheBundledAndTheUserThemesOnStart()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		folder.Write("midnight.json", DarkTheme);
		folder.Write("broken.json", "{ nope");

		using ScriptThemeService service = new(s_resources, folder.Path, folder.ExtractionPath);
		ScriptThemeCatalog catalog = service.Catalog;

		Assert.IsTrue(catalog.Themes.Count(static theme => theme.IsBundled) >= 17);
		Assert.IsNotNull(catalog.Find("user.midnight"));
		Assert.AreEqual(1, catalog.Issues.Count, "the broken user theme, and no bundled one");
		Assert.AreEqual("tombide.vs15", catalog.GetDefault(true).Required().Id, "a user theme does not change the default");
		Assert.IsFalse(catalog.Themes.SkipWhile(static theme => theme.IsBundled).Any(static theme => theme.IsBundled), "the bundled themes come first");
	}

	[TestMethod]
	public void Service_AThemeDroppedIntoTheFolder_AppearsAndARemovedOneGoes() => WpfTest.Run(async () =>
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		string themesFolder = Path.Combine(folder.Path, "Themes");

		// The folder does not exist at the start: watching creates it.
		using ScriptThemeService service = new(s_resources, themesFolder, folder.ExtractionPath, debounce: TimeSpan.FromMilliseconds(100));

		Assert.IsNull(service.Catalog.Find("user.midnight"));

		int changes = 0;
		int threadId = -1;

		service.CatalogChanged += (_, _) =>
		{
			changes++;
			threadId = Environment.CurrentManagedThreadId;
		};

		service.StartWatching();

		Assert.IsTrue(Directory.Exists(themesFolder));

		File.WriteAllText(Path.Combine(themesFolder, "midnight.json"), DarkTheme);

		await WpfTest.WaitUntilAsync(() => service.Catalog.Find("user.midnight") is not null, TimeSpan.FromSeconds(10), "the dropped theme to appear");
		await WpfTest.WaitUntilAsync(() => changes > 0, TimeSpan.FromSeconds(5), "the change event");

		Assert.AreEqual(Environment.CurrentManagedThreadId, threadId, "the event is raised on the thread that started the watching");

		// A broken file dropped in shows its issue; fixing it makes the theme appear.
		File.WriteAllText(Path.Combine(themesFolder, "later.json"), "{ nope");

		await WpfTest.WaitUntilAsync(() => service.Catalog.Issues.Count == 1, TimeSpan.FromSeconds(10), "the issue of the broken file");

		File.WriteAllText(Path.Combine(themesFolder, "later.json"), DarkTheme.Replace("Midnight", "Later"));

		await WpfTest.WaitUntilAsync(() => service.Catalog.Find("user.later") is not null && service.Catalog.Issues.Count == 0, TimeSpan.FromSeconds(10), "the repaired theme");

		File.Delete(Path.Combine(themesFolder, "midnight.json"));

		await WpfTest.WaitUntilAsync(() => service.Catalog.Find("user.midnight") is null, TimeSpan.FromSeconds(10), "the removed theme to go");

		Assert.IsNotNull(service.Catalog.GetDefault(true), "a removed theme leaves the defaults alone");
	});

	[TestMethod]
	public void Service_Dispose_StopsWatching() => WpfTest.Run(async () =>
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		ScriptThemeService service = new(s_resources, folder.Path, folder.ExtractionPath, debounce: TimeSpan.FromMilliseconds(50));

		service.StartWatching();
		service.Dispose();

		File.WriteAllText(Path.Combine(folder.Path, "midnight.json"), DarkTheme);

		await Task.Delay(400);

		Assert.IsNull(service.Catalog.Find("user.midnight"));
		Assert.ThrowsException<ObjectDisposedException>(service.StartWatching);
	});

	[TestMethod]
	public void AVsix_WhoseUnpackedFilesWereCleanedAway_IsUnpackedAgain()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		CreateVsix(Path.Combine(folder.Path, "pack.vsix"), ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));

		Assert.AreEqual("One", ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath).Themes.Single().Label);

		// A cleaner of the temporary files that deletes files one by one by age leaves the folder and its marker behind.
		string unpacked = Directory.GetDirectories(folder.ExtractionPath).Single();

		File.Delete(Path.Combine(unpacked, "extension", "package.json"));

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
		Assert.AreEqual("One", user.Themes.Single().Label);
		Assert.IsTrue(File.Exists(Path.Combine(unpacked, "extension", "package.json")), "the files are back");
	}

	[TestMethod]
	public void TheUnpackedFolders_OfAChangedOrRemovedVsix_AreDeleted()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		string vsix = Path.Combine(folder.Path, "pack.vsix");

		CreateVsix(vsix, ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));
		ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		string first = Directory.GetDirectories(folder.ExtractionPath).Single();

		CreateVsix(vsix, ("extension/package.json", PackageJson("Two, longer")), ("extension/t.json", DarkTheme));
		ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		string second = Directory.GetDirectories(folder.ExtractionPath).Single();

		Assert.AreNotEqual(first, second, "the old stamp is gone, the new one is there");

		File.Delete(vsix);
		ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, Directory.GetDirectories(folder.ExtractionPath).Length, "nothing is left of a vsix that went away");
	}

	[TestMethod]
	public void TheCleanUp_LeavesFoldersAloneThatThisLoaderDidNotMake()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		Directory.CreateDirectory(Path.Combine(folder.ExtractionPath, "somebody-else"));
		File.WriteAllText(Path.Combine(folder.ExtractionPath, "somebody-else", "data.txt"), "keep");

		ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.IsTrue(File.Exists(Path.Combine(folder.ExtractionPath, "somebody-else", "data.txt")));
	}

	[TestMethod]
	public void AVsix_WithMoreFilesThanTheCap_IsRefused_AndWritesNothing()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		(string Name, string Content)[] entries =
		[
			("extension/package.json", PackageJson("Many")),
			.. Enumerable.Range(0, ScriptThemeLoader.MaxExtractedEntries).Select(static number => ($"extension/files/{number}.txt", "x"))
		];

		CreateVsix(Path.Combine(folder.Path, "many.vsix"), entries);

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Themes.Count);
		StringAssert.Contains(user.Issues.Single().Message, $"more than {ScriptThemeLoader.MaxExtractedEntries} files");
		Assert.IsFalse(Directory.Exists(folder.ExtractionPath) && Directory.EnumerateFileSystemEntries(folder.ExtractionPath).Any(), "nothing was unpacked");
	}

	[TestMethod]
	public void AVsix_WithExactlyTheCapOfFiles_IsAccepted()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		(string Name, string Content)[] entries =
		[
			("extension/package.json", PackageJson("Exact")),
			("extension/t.json", DarkTheme),
			.. Enumerable.Range(0, ScriptThemeLoader.MaxExtractedEntries - 2).Select(static number => ($"extension/files/{number}.txt", "x"))
		];

		CreateVsix(Path.Combine(folder.Path, "exact.vsix"), entries);

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
		Assert.AreEqual("Exact", user.Themes.Single().Label);
	}

	[TestMethod]
	public void AVsix_ThatUnpacksToMoreThanTheCap_IsRefused_AndWritesNothing()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();
		string bomb = Path.Combine(folder.Path, "bomb.vsix");

		// Zeros compress to a few kilobytes, so the archive is small and the declared size is over the cap.
		using (ZipArchive archive = ZipFile.Open(bomb, ZipArchiveMode.Create))
		{
			using (StreamWriter writer = new(archive.CreateEntry("extension/package.json").Open()))
				writer.Write(PackageJson("Bomb"));

			using Stream big = archive.CreateEntry("extension/big.bin", CompressionLevel.SmallestSize).Open();
			byte[] zeros = new byte[1024 * 1024];

			for (int megabytes = 0; megabytes <= ScriptThemeLoader.MaxExtractedBytes / zeros.Length; megabytes++)
				big.Write(zeros);
		}

		Assert.IsTrue(new FileInfo(bomb).Length < 1024 * 1024, "the archive itself is small");

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(0, user.Themes.Count);
		StringAssert.Contains(user.Issues.Single().Message, "64 MB");
		Assert.IsFalse(Directory.Exists(folder.ExtractionPath) && Directory.EnumerateFileSystemEntries(folder.ExtractionPath).Any(), "nothing was unpacked");
	}

	[TestMethod]
	public void TwoThemesWithTheSameId_TheSecondIsAnIssue_NotSilentlyLost()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		// Both give the id user.foo.bar: the file foo.bar.json, and the theme "Bar" of the extension foo.vsix.
		folder.Write("foo.bar.json", DarkTheme);

		CreateVsix(
			Path.Combine(folder.Path, "foo.vsix"),
			("extension/package.json", """{ "name": "foo", "contributes": { "themes": [ { "label": "Bar", "uiTheme": "vs-dark", "path": "./t.json" }, { "label": "bar!", "uiTheme": "vs-dark", "path": "./t.json" } ] } }"""),
			("extension/t.json", DarkTheme));

		ScriptThemeLoader.UserThemes user = ScriptThemeLoader.ReadUser(folder.Path, folder.ExtractionPath);

		Assert.AreEqual(1, user.Themes.Count(static theme => theme.Id == "user.foo.bar"));
		Assert.AreEqual(2, user.Issues.Count, string.Join(Environment.NewLine, user.Issues));
		Assert.IsTrue(user.Issues.All(static issue => issue.Message.Contains("user.foo.bar", StringComparison.Ordinal)));
	}

	[TestMethod]
	public void Service_DefaultExtractionFolder_IsBesideTheThemesFolder_NotInTheTemporaryFiles()
	{
		string settingsFolder = Path.Combine(Path.GetPathRoot(Path.GetTempPath()) ?? @"C:\", "NoSuchSettings", "TombIDE");
		string userFolder = Path.Combine(settingsFolder, "Themes");

		using ScriptThemeService service = new(s_resources, userFolder);

		Assert.AreEqual(Path.Combine(settingsFolder, "Cache", "ThemeExtensions"), service.ExtractionFolder);
		Assert.IsFalse(service.ExtractionFolder.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase));
		Assert.IsFalse(Directory.Exists(settingsFolder), "nothing is created before a vsix needs it");
	}

	[TestMethod]
	public void Service_ReloadsThatRunTogether_NeverFailAndLeaveOneCatalogAndOneUnpackedFolder()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		CreateVsix(Path.Combine(folder.Path, "pack.vsix"), ("extension/package.json", PackageJson("One")), ("extension/t.json", DarkTheme));

		using ScriptThemeService service = new(s_resources, folder.Path, folder.ExtractionPath);

		// The first read of the constructor unpacked the extension; the folder goes, so that the reloads below have to unpack it.
		Directory.Delete(folder.ExtractionPath, recursive: true);

		ConcurrentBag<int> issueCounts = [];

		Parallel.For(0, 16, _ =>
		{
			service.Reload();
			issueCounts.Add(service.Catalog.Issues.Count);
		});

		Assert.IsTrue(issueCounts.All(static count => count == 0), "a reload never reports a valid extension as unreadable: " + string.Join(", ", issueCounts));
		Assert.IsNotNull(service.Catalog.Themes.SingleOrDefault(static theme => theme.Label == "One"));
		Assert.AreEqual(1, Directory.GetDirectories(folder.ExtractionPath).Length);
	}

	[TestMethod]
	public void Service_AHandlerThatThrows_IsLoggedAndTheWatchingGoesOn()
	{
		using ScriptThemeCatalogTests.TempFolder folder = new();

		ListLogger logger = new();

		// The test thread has no synchronization context, so the handlers run on the thread of the timer, where an exception ends the process.
		Assert.IsNull(SynchronizationContext.Current);

		using ScriptThemeService service = new(s_resources, folder.Path, folder.ExtractionPath, logger, TimeSpan.FromMilliseconds(50));
		using ManualResetEventSlim afterThrow = new();

		service.CatalogChanged += (_, _) => throw new InvalidOperationException("a handler that fails");
		service.CatalogChanged += (_, _) => afterThrow.Set();

		service.StartWatching();

		File.WriteAllText(Path.Combine(folder.Path, "midnight.json"), DarkTheme);

		Assert.IsTrue(afterThrow.Wait(TimeSpan.FromSeconds(10)), "the handler after the failing one runs");
		Assert.IsNotNull(service.Catalog.Find("user.midnight"));
		Assert.IsTrue(logger.Errors >= 1, "the failure of the handler is logged");

		afterThrow.Reset();

		File.WriteAllText(Path.Combine(folder.Path, "second.json"), DarkTheme.Replace("Midnight", "Second"));

		Assert.IsTrue(afterThrow.Wait(TimeSpan.FromSeconds(10)), "the next change is still read");
		Assert.IsNotNull(service.Catalog.Find("user.second"));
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
			using StreamWriter writer = new(archive.CreateEntry(name).Open());

			writer.Write(content);
		}
	}

	private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger
	{
		public int Warnings { get; private set; }

		public int Errors { get; private set; }

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

		public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Warning)
				Warnings++;

			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Error)
				Errors++;
		}
	}
}
