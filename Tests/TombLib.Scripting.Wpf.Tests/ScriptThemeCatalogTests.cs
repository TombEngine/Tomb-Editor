using Nickelony.CodeKit.TextMate;
using Nickelony.CodeKit.Themes;
using System.IO;
using System.Text.Json;
using TombLib.Scripting.Resources;
using TombLib.Scripting.Wpf.Theming;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The catalog of the bundled editor colour themes: every theme of the shipped folder reads, the manifest is consistent with the
/// files, the defaults follow the application theme, includes resolve, and a theme that cannot be read is skipped with its reason.
/// </summary>
[TestClass]
public class ScriptThemeCatalogTests
{
	private static readonly ScriptResourceLocator s_resources = new(AppContext.BaseDirectory);

	private static string BundledFolder => s_resources.GetPath(ScriptResourceArea.Configs, "Themes");

	[TestMethod]
	public void LoadBundled_ReadsEveryThemeOfTheManifestWithoutAnIssue()
	{
		ScriptThemeCatalog catalog = ScriptThemeCatalog.LoadBundled(s_resources);
		int listed = ReadManifestEntries().Count;

		Assert.AreEqual(0, catalog.Issues.Count, string.Join(Environment.NewLine, catalog.Issues));
		Assert.AreEqual(listed, catalog.Themes.Count);
		Assert.IsTrue(catalog.Themes.Count >= 17, "the bundled themes are all there");
		Assert.IsTrue(catalog.Themes.All(static theme => theme.IsBundled));
	}

	[TestMethod]
	public void Manifest_HasUniqueIdsAndLabels()
	{
		IReadOnlyList<JsonElement> entries = ReadManifestEntries();
		string[] ids = [.. entries.Select(static entry => entry.GetProperty("id").GetString()!)];
		string[] labels = [.. entries.Select(static entry => entry.GetProperty("label").GetString()!)];

		CollectionAssert.AreEqual(ids.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), ids, "ids are unique");
		CollectionAssert.AreEqual(labels.Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), labels, "labels are unique, so the list is unambiguous");
	}

	[TestMethod]
	public void Manifest_EveryPathExists_AndEveryThemeFileIsListedOrIsAnIncludeBase()
	{
		HashSet<string> listed = [.. ReadManifestEntries().Select(static entry => Normalize(entry.GetProperty("path").GetString()!))];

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
				.Where(file => file != ScriptThemeLoader.ManifestFileName && !listed.Contains(file) && !bases.Contains(file))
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
		ScriptThemeCatalog catalog = ScriptThemeCatalog.LoadBundled(s_resources);

		Assert.AreEqual(ColorThemeKind.Dark, catalog.Find("tombide.vs15")!.Kind);
		Assert.AreEqual(ColorThemeKind.Light, catalog.Find("vscode.light-modern")!.Kind);
		Assert.AreEqual(ColorThemeKind.HighContrast, catalog.Find("vscode.dark-high-contrast")!.Kind);
		Assert.AreEqual(ColorThemeKind.HighContrastLight, catalog.Find("vscode.light-high-contrast")!.Kind);

		// Tokyo Night Light declares "type": "dark" upstream; the manifest says vs, so the theme is light.
		Assert.AreEqual(ColorThemeKind.Light, catalog.Find("tokyo-night-light")!.Kind);
		Assert.AreEqual(ColorThemeKind.Light, catalog.Find("tokyo-night-light")!.Theme.Kind);
	}

	[TestMethod]
	public void GetDefault_DarkApplicationThemesGetTheDarkDefault_AndLightOnesTheLightDefault()
	{
		ScriptThemeCatalog catalog = ScriptThemeCatalog.LoadBundled(s_resources);

		Assert.AreEqual("tombide.vs15", catalog.GetDefault(darkApplicationTheme: true)!.Id);
		Assert.AreEqual("vscode.light-modern", catalog.GetDefault(darkApplicationTheme: false)!.Id);
		Assert.AreEqual("VS15", catalog.GetDefault(true)!.Label);
	}

	[TestMethod]
	public void GetDefault_WhenTheManifestDefaultIsMissing_FallsBackToATheme_AndAnEmptyCatalogHasNone()
	{
		using TempFolder folder = new();

		folder.Write(
			"themes.json",
			"""{ "defaults": { "dark": "gone", "light": "gone" }, "themes": [ { "id": "a", "label": "A", "uiTheme": "vs", "path": "a.json" }, { "id": "b", "label": "B", "uiTheme": "vs-dark", "path": "b.json" } ] }""");
		folder.Write("a.json", """{ "name": "A", "colors": { "editor.background": "#ffffff" } }""");
		folder.Write("b.json", """{ "name": "B", "colors": { "editor.background": "#000000" } }""");

		ScriptThemeLoader.BundledThemes bundled = ScriptThemeLoader.ReadBundled(folder.Path);
		ScriptThemeCatalog catalog = new(bundled.Themes, bundled.Issues, bundled.DarkDefaultId, bundled.LightDefaultId);

		Assert.AreEqual("b", catalog.GetDefault(true)!.Id, "the first dark theme");
		Assert.AreEqual("a", catalog.GetDefault(false)!.Id, "the first light theme");
		Assert.IsNull(ScriptThemeCatalog.Empty.GetDefault(true));
	}

	[TestMethod]
	public void Find_IgnoresCase_AndAnUnknownIdIsNull()
	{
		ScriptThemeCatalog catalog = ScriptThemeCatalog.LoadBundled(s_resources);

		Assert.AreSame(catalog.Find("tombide.vs15"), catalog.Find("TombIDE.VS15"));
		Assert.IsNull(catalog.Find("user.removed"));
		Assert.IsNull(catalog.Find(null));
	}

	[TestMethod]
	public void Include_ChainsResolve_TheIncludingFileWins()
	{
		using TempFolder folder = new();

		folder.Write("themes.json", """{ "themes": [ { "id": "top", "label": "Top", "uiTheme": "vs-dark", "path": "top.json" } ] }""");
		folder.Write("top.json", """{ "include": "./mid.json", "colors": { "editor.background": "#111111" }, "tokenColors": [ { "scope": "top.scope", "settings": { "foreground": "#aa0000" } } ] }""");
		folder.Write("mid.json", """{ "include": "./sub/base.json", "colors": { "editor.background": "#222222", "editor.foreground": "#bbbbbb" }, "tokenColors": [ { "scope": "mid.scope", "settings": { "foreground": "#00aa00" } } ] }""");
		folder.Write("sub/base.json", """{ "colors": { "editor.foreground": "#cccccc", "editor.selectionBackground": "#333333" }, "tokenColors": [ { "scope": "base.scope", "settings": { "foreground": "#0000aa" } } ] }""");

		ScriptThemeLoader.BundledThemes bundled = ScriptThemeLoader.ReadBundled(folder.Path);

		Assert.AreEqual(0, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));

		ColorTheme theme = bundled.Themes.Single().Theme;
		TextMateScopeResolver resolver = new(theme.TokenTheme);

		Assert.AreEqual("#AA0000", Hex(resolver.Resolve(["top.scope"])), "the rule of the including file");
		Assert.AreEqual("#00AA00", Hex(resolver.Resolve(["mid.scope"])), "the rule of the middle file");
		Assert.AreEqual("#0000AA", Hex(resolver.Resolve(["base.scope"])), "the rule of the base");
		Assert.AreEqual(0x11, theme.Colors["EditorSurfaceBackground"].R, "the including file wins a colour");
	}

	[TestMethod]
	public void BundledDarkModern_InheritsTheRulesOfItsBases()
	{
		ScriptTheme darkModern = ScriptThemeCatalog.LoadBundled(s_resources).Find("vscode.dark-modern")!;
		TextMateScopeResolver resolver = new(darkModern.Theme.TokenTheme);

		// keyword.control is set by dark_plus and dark_vs, not by dark_modern itself.
		Assert.IsNotNull(resolver.Resolve(["source.lua", "keyword.control.lua"]).Foreground);
		Assert.IsNotNull(resolver.Resolve(["source.lua", "comment.line.double-dash.lua"]).Foreground);
	}

	[TestMethod]
	public void ATheme_ThatCannotBeRead_IsLoggedAndSkipped_NeverFatal() => WpfTest.Run(() =>
	{
		using TempFolder folder = new();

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

		ListLogger logger = new();
		ScriptThemeLoader.BundledThemes bundled = ScriptThemeLoader.ReadBundled(folder.Path, logger);

		Assert.AreEqual("good", bundled.Themes.Single().Id, "only the good theme is in the catalog");
		Assert.AreEqual(6, bundled.Issues.Count, string.Join(Environment.NewLine, bundled.Issues));
		Assert.AreEqual(6, logger.Warnings, "each skipped theme is logged");

		ScriptThemeIssue broken = bundled.Issues.Single(static issue => issue.File.EndsWith("broken.json", StringComparison.Ordinal));

		Assert.AreEqual(3, broken.Line, "the reader's place of the fault");
		Assert.IsTrue(broken.Column > 0);
		Assert.IsTrue(bundled.Issues.Any(static issue => issue.Message.Contains("purple", StringComparison.Ordinal)));
		Assert.IsTrue(bundled.Issues.Any(static issue => issue.Message.Contains("used twice", StringComparison.Ordinal)));
		Assert.IsTrue(bundled.Issues.Any(static issue => issue.Message.Contains("leaves the themes folder", StringComparison.Ordinal)));
	});

	[TestMethod]
	public void AMissingOrBrokenManifest_GivesAnEmptyCatalogAndTheReason()
	{
		using TempFolder folder = new();

		ScriptThemeLoader.BundledThemes missing = ScriptThemeLoader.ReadBundled(folder.Path);

		Assert.AreEqual(0, missing.Themes.Count);
		Assert.AreEqual(1, missing.Issues.Count);

		folder.Write("themes.json", "{ \"themes\": [\n  { \"id\": \n");

		ScriptThemeLoader.BundledThemes broken = ScriptThemeLoader.ReadBundled(folder.Path);

		Assert.AreEqual(0, broken.Themes.Count);
		Assert.IsTrue(broken.Issues.Single().Line > 0, "the line of the fault in the manifest");
	}

	private static IReadOnlyList<JsonElement> ReadManifestEntries()
	{
		using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(BundledFolder, ScriptThemeLoader.ManifestFileName)), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

		return [.. manifest.RootElement.GetProperty("themes").EnumerateArray().Select(static entry => entry.Clone())];
	}

	private static string Normalize(string path)
		=> Path.GetFullPath(Path.Combine("C:\\root", path)).Substring("C:\\root\\".Length).Replace('\\', '/');

	private static string Hex(TextMateTokenStyle style)
		=> style.Foreground is { } color ? $"#{color.R:X2}{color.G:X2}{color.B:X2}" : "none";

	internal sealed class TempFolder : IDisposable
	{
		public TempFolder()
			=> Directory.CreateDirectory(Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TombLibScriptingWpfTests", Guid.NewGuid().ToString("N")));

		public string Path { get; }

		public void Write(string relativePath, string content)
		{
			string path = System.IO.Path.Combine(Path, relativePath);

			Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
			File.WriteAllText(path, content);
		}

		public void Dispose()
		{
			try
			{
				Directory.Delete(Path, recursive: true);
			}
			catch (IOException)
			{
				// A folder that is still locked is left for the system to clean.
			}
		}
	}

	private sealed class ListLogger : Microsoft.Extensions.Logging.ILogger
	{
		public int Warnings { get; private set; }

		public IDisposable? BeginScope<TState>(TState state)
			where TState : notnull
			=> null;

		public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

		public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
		{
			if (logLevel == Microsoft.Extensions.Logging.LogLevel.Warning)
				Warnings++;
		}
	}
}
