using DarkUI.WPF.Theming;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.TextMate;
using Nickelony.Toolkit.ColorSpaces;
using System.Windows;
using System.Windows.Media;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Theming.Wpf;

namespace TombLib.Scripting.Wpf.Tests;

/// <summary>
/// The editor colors as part of the window theme: what the contributor writes and where, and that the code colors of the built-in themes are the ones of the code themes
/// that the editors used before the window theme carried them.
/// </summary>
[TestClass]
public class EditorColorsContributorTests
{
	// The editor keys that the DarkUI theme files define themselves: the chrome of the popups, the links, the breadcrumb, the scroll bar thumbs, the diagnostics and the current line.
	// The reference theme (VS15 or Light Modern) described them differently, and the window theme is the better source for them, so they may differ; every other key may not.
	private static readonly string[] s_chromeKeys =
	[
		"BreadcrumbBarBackground",
		"BreadcrumbBarSegmentBackgroundHover",
		"BreadcrumbBarSegmentBackgroundPressed",
		"CompletionPresenterTooltipCodeBackground",
		"CompletionPresenterTooltipLinkForeground",
		"CompletionPresenterTooltipMarkdownBorderBrush",
		"CompletionPresenterTooltipMutedForeground",
		"DiagnosticsRendererInformationBrush",
		"DiagnosticsRendererWarningBrush",
		"DocumentLinkColorizerForeground",
		"EditorSurfaceCurrentLineBackground",
		"EditorSurfaceCurrentLineOutlineBrush",
		"EditorSurfaceLinkForeground",
		"EditorSurfaceScrollBarThumbBackground",
		"EditorSurfaceScrollBarThumbBackgroundHover",
		"EditorSurfaceScrollBarThumbBackgroundPressed",
		"FeaturePopupChromeBackground",
		"FeaturePopupChromeLinkForeground",
		"MarkdownRendererBorderBrush",
		"MarkdownRendererCodeBackground",
		"MarkdownRendererLinkForeground",
		"MarkdownRendererMutedForeground"
	];

	// Black is a black window, so its editor is black too: the surface and the strips around it follow (by design of the Black theme).
	private static readonly string[] s_blackKeys = ["BreadcrumbBarBackground", "EditorSurfaceBackground", "StickyScrollStripBackground"];

	private static readonly string[] s_scopes =
	[
		"comment", "comment.line", "comment.block", "string", "string.quoted.double", "constant.numeric", "constant.language", "constant.character.escape", "keyword",
		"keyword.control", "keyword.operator", "storage.type", "storage.modifier", "entity.name.function", "entity.name.type", "entity.name.section", "entity.name.tag",
		"variable", "variable.parameter", "variable.other.readwrite", "support.function", "support.type", "support.constant", "punctuation.definition", "meta.preprocessor",
		"invalid", "markup.heading", "markup.bold", "markup.italic", "markup.inline.raw"
	];

	private static readonly string[] s_semanticTypes = ["class", "function", "variable", "parameter", "property", "comment", "string", "number", "keyword", "type", "namespace", "macro"];

	private static AppThemeService CreateThemes()
		=> new(new AppThemeOptions(ThemeSelectionStore.InMemory(), Path.Combine(Path.GetTempPath(), "tomb-editor-colours-" + Guid.NewGuid().ToString("N"))));

	private static IEnumerable<object[]> BuiltInAndBefore()
	{
		yield return [BuiltInThemes.Dark.Id, "tombide.vs15"];
		yield return [BuiltInThemes.DarkOriginal.Id, "tombide.vs15"];
		yield return [BuiltInThemes.Black.Id, "tombide.vs15"];
		yield return [BuiltInThemes.Light.Id, "vscode.light-modern"];
		yield return [BuiltInThemes.Classic.Id, "vscode.light-modern"];
	}

	public static IEnumerable<object[]> BuiltInThemesAndTheirReferenceThemes => BuiltInAndBefore();

	[DataTestMethod]
	[DynamicData(nameof(BuiltInThemesAndTheirReferenceThemes))]
	public void TheEditorColors_OfABuiltInTheme_EqualThoseOfTheReferenceTheme_ExceptTheKeysTheThemeFileDefines(string builtInId, string beforeId)
	{
		using AppThemeService themes = CreateThemes();

		IReadOnlyDictionary<string, ArgbColor> now = themes.GetEditorColors(themes.Catalog.Find(builtInId)!)!;
		IReadOnlyDictionary<string, ArgbColor> was = themes.GetEditorColors(themes.Catalog.Find(beforeId)!)!;
		string[] allowed = string.Equals(builtInId, BuiltInThemes.Black.Id, StringComparison.Ordinal) ? [.. s_chromeKeys, .. s_blackKeys] : s_chromeKeys;

		string[] differing =
		[
			.. now.Keys.Union(was.Keys).Where(key => now.ContainsKey(key) != was.ContainsKey(key) || (now.ContainsKey(key) && now[key] != was[key])).Order(StringComparer.Ordinal)
		];

		string[] unexpected = [.. differing.Except(allowed)];

		Assert.AreEqual(0, unexpected.Length, $"{builtInId} differs from {beforeId} in keys that the chrome does not define: " + string.Join(", ", unexpected));

		// The colors the code is read in: the surface and the text.
		if (!string.Equals(builtInId, BuiltInThemes.Black.Id, StringComparison.Ordinal))
		{
			Assert.AreEqual(was["EditorSurfaceBackground"], now["EditorSurfaceBackground"]);
			Assert.AreEqual(was["EditorSurfaceForeground"], now["EditorSurfaceForeground"]);
		}
	}

	[DataTestMethod]
	[DynamicData(nameof(BuiltInThemesAndTheirReferenceThemes))]
	public void TheTokenColors_OfABuiltInTheme_EqualThoseOfTheReferenceTheme(string builtInId, string beforeId)
	{
		using AppThemeService themes = CreateThemes();

		ColorTheme now = themes.GetCodeTheme(themes.Catalog.Find(builtInId)!)!;
		ColorTheme was = themes.GetCodeTheme(themes.Catalog.Find(beforeId)!)!;
		var nowRules = new TextMateScopeResolver(now.TokenTheme);
		var wasRules = new TextMateScopeResolver(was.TokenTheme);

		foreach (string scope in s_scopes)
		{
			TokenStyle a = nowRules.Resolve(["source.test", scope]);
			TokenStyle b = wasRules.Resolve(["source.test", scope]);

			Assert.AreEqual(b.Foreground, a.Foreground, $"{builtInId} colours '{scope}' as {beforeId} does.");
			Assert.AreEqual(b.IsBold, a.IsBold, $"{builtInId} gives '{scope}' the weight that {beforeId} does.");
			Assert.AreEqual(b.IsItalic, a.IsItalic, $"{builtInId} gives '{scope}' the slant that {beforeId} does.");
		}

		foreach (string type in s_semanticTypes)
			Assert.AreEqual(was.SemanticTokenStyles.Resolve(type, [], "test"), now.SemanticTokenStyles.Resolve(type, [], "test"), $"{builtInId} styles the semantic token '{type}' as {beforeId} does.");
	}

	[TestMethod]
	public void TheContributor_WritesTheEditorColorsOfTheTheme_IntoTheDictionaryOfTheSwap_AndNowhereElse()
	{
		using AppThemeService themes = CreateThemes();

		ThemeCatalogEntry light = themes.Catalog.Find(BuiltInThemes.Light.Id)!;
		var contributor = new EditorColorsContributor();
		var resources = new ResourceDictionary();

		contributor.Contribute(CreateContribution(themes, light, resources));

		Color background = ((SolidColorBrush)resources[Nickelony.CodeKit.Editor.Wpf.EditorResourceKeys.EditorSurfaceBackground]).Color;
		ArgbColor expected = themes.GetEditorColors(light)!["EditorSurfaceBackground"];

		Assert.AreEqual(Color.FromArgb(expected.A, expected.R, expected.G, expected.B), background);
		Assert.AreSame(themes.GetCodeTheme(light), contributor.CodeTheme, "The views take the code theme of the theme that was applied.");
		Assert.IsNull(Application.Current, "The contributor needs no application: it writes into the dictionary that it is given.");
	}

	[TestMethod]
	public void ACodeTheme_WithADarkUiBase_GivesTheEditorsItsOwnCodeColors()
	{
		// One theme for everything: Monokai brings its code colors and its editor background, and its window is Dark's.
		using AppThemeService themes = CreateThemes();

		ThemeCatalogEntry monokai = themes.Catalog.Find("tombide.monokai")!;
		var contributor = new EditorColorsContributor();
		var resources = new ResourceDictionary();

		contributor.Contribute(CreateContribution(themes, monokai, resources));

		ArgbColor expected = themes.GetEditorColors(monokai)!["EditorSurfaceBackground"];

		Assert.AreEqual(
			Color.FromArgb(expected.A, expected.R, expected.G, expected.B),
			((SolidColorBrush)resources[Nickelony.CodeKit.Editor.Wpf.EditorResourceKeys.EditorSurfaceBackground]).Color);
		Assert.AreSame(themes.GetCodeTheme(monokai), contributor.CodeTheme);
	}

	[TestMethod]
	public void TheContributor_SitsAfterTheBridges_SoItsColorsWin()
	{
		var contributor = new EditorColorsContributor();

		Assert.AreEqual(300, contributor.Order);
		Assert.IsTrue(contributor.Order > 200, "The bridge of the Workbench is 200 and the bridge of the dialogs is 100.");
	}

	// What AppThemeService hands a contributor for the entry that is being applied.
	private static ThemeContribution CreateContribution(AppThemeService themes, ThemeCatalogEntry entry, ResourceDictionary resources)
		=> new(BuiltInThemes.Dark.GetDefinition(), resources, entry, () => themes.GetCodeTheme(entry), () => themes.GetEditorColors(entry));
}
