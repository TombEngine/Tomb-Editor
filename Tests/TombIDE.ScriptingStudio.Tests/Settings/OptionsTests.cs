using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Icons;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Shortcuts;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Services.Abstract;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The Options window of the studio on the shell (plan phase 8): the generated pages of the declared settings, the editor settings that reach the open editors at once, the
/// page "Theme", the page of the keyboard shortcuts, the rules of the temporary compiler switch, and the start with old configuration files in the profile.
/// </summary>
[TestClass]
public class OptionsTests
{
	// A dark and a light bundled theme: the code colors that the editors took before the window theme carried them (VS15 on a dark window, Light Modern on a light one).
	private const string DarkTheme = "tombide.vs15";
	private const string LightTheme = "vscode.light-modern";

	private static async Task<OptionsViewModel> CreateModelAsync(StudioHarness studio)
	{
		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		return studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);
	}

	[TestMethod]
	public void ResetToDefaults_AsksInTheWordsOfTheStringTable_ThenWritesTheDefaultsOfThePageToTheUserFileAtOnce() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.No, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(EditorSettings.FontSize, 22.0);
		_ = await settings.SetValueAsync(EditorSettings.WordWrap, true);

		OptionsViewModel model = await CreateModelAsync(studio);

		model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

		Assert.IsFalse(await model.ResetPageAsync(), "No leaves the settings alone.");
		Assert.AreEqual(22.0, settings.Get(EditorSettings.FontSize));

		Assert.IsTrue(await model.ResetPageAsync());

		Assert.AreEqual(EditorSettings.FontSize.DefaultValue, settings.Get(EditorSettings.FontSize));
		Assert.AreEqual(EditorSettings.WordWrap.DefaultValue, settings.Get(EditorSettings.WordWrap));

		Assert.AreEqual(2, messages.Questions.Count);
		Assert.AreEqual("Reset?", messages.Questions[0].Caption);
		StringAssert.Contains(messages.Questions[0].Message, "\"Editor\"");
		StringAssert.Contains(messages.Questions[0].Message, "to their defaults");
		Assert.AreEqual("Reset to defaults", model.Labels.ResetPage);
	});

	[TestMethod]
	public void ResetToDefaults_OnTheKeyboardPage_PutsTheDefaultKeysBack_AndOnTheThemePage_TheDefaultTheme() => WpfTestHost.RunAsync(async () =>
	{
		var messages = new ScriptedMessageBox(MessageBoxOutcome.Yes, MessageBoxOutcome.Yes);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(messages));

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		var themes = studio.Services.GetRequiredService<AppThemeService>();

		KeyChord[] defaults = [.. keys.Service.GetBindings(StudioCommandIds.FileNew)];

		_ = await keys.Service.ApplyAsync(StudioCommandIds.FileNew, [new KeyChord(new KeyStroke(KeyCode.F9, KeyModifiers.Control))], KeyBindingConflictPolicy.Replace);
		await themes.SelectAsync(LightTheme);

		OptionsViewModel model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);

		model.SelectedPage = model.Pages.Single(static page => page.Id == "Keyboard");

		Assert.IsTrue(await model.ResetPageAsync());
		CollectionAssert.AreEqual(defaults, keys.Service.GetBindings(StudioCommandIds.FileNew).ToArray(), "The default keys of the command are back.");

		model.SelectedPage = model.Pages.Single(static page => page.Id == "Theme");

		Assert.IsTrue(await model.ResetPageAsync());
		Assert.AreEqual(DarkUI.WPF.Theming.BuiltInThemes.Dark.Id, themes.StoredId, "The theme is Dark again.");
	});

	[TestMethod]
	public void ResetToDefaults_OnTheEditorPage_KeepsTheThemeThatTheThemePageOwns() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox(MessageBoxOutcome.Yes)));

		var settings = studio.Services.GetRequiredService<ISettings>();
		var themes = studio.Services.GetRequiredService<AppThemeService>();

		try
		{
			await themes.SelectAsync(LightTheme);
			_ = await settings.SetValueAsync(EditorSettings.FontSize, 22.0);

			OptionsViewModel model = await CreateModelAsync(studio);

			model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

			Assert.IsTrue(await model.ResetPageAsync());

			Assert.AreEqual(EditorSettings.FontSize.DefaultValue, settings.Get(EditorSettings.FontSize), "What the Editor page shows is reset.");
			Assert.AreEqual(LightTheme, themes.StoredId, "The theme was chosen on the Theme page: the reset of another page leaves it.");
		}
		finally
		{
			await themes.SelectAsync(DarkUI.WPF.Theming.BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void ResetToDefaults_OnTheIrisScriptPage_OfAProjectWithoutTrng_KeepsTheCompilerSettingsThatThePageHides() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox(MessageBoxOutcome.Yes)));

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetValueAsync(IrisScriptSettings.UseNgCenter, true);
		_ = await settings.SetValueAsync(IrisScriptSettings.UseNewIncludeMethod, true);
		_ = await settings.SetValueAsync(IrisScriptSettings.BuildOnSave, true);

		OptionsViewModel model = await CreateModelAsync(studio);

		model.SelectedPage = model.Pages.Single(static page => page.Id == "IrisScript");

		Assert.IsFalse(model.FindItem("irisScript.build.useNgCenter")!.IsVisible, "The page hides the compiler switch of another engine.");
		Assert.IsTrue(await model.ResetPageAsync());

		Assert.IsTrue(settings.Get(IrisScriptSettings.UseNgCenter), "The user-wide choice for the TRNG projects survives the reset from another project.");
		Assert.IsTrue(settings.Get(IrisScriptSettings.UseNewIncludeMethod));
		Assert.AreEqual(IrisScriptSettings.BuildOnSave.DefaultValue, settings.Get(IrisScriptSettings.BuildOnSave), "What the page shows is reset.");
	});

	[TestMethod]
	public void ThePages_ListTheEditorTheDocumentsTheWindowAndTheLanguagesOfTheWorkspace_AndTheThemePageIsOwnedByItsOwnPage() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(gameVersion: TRVersion.Game.TRNG);

		OptionsViewModel model = await CreateModelAsync(studio);

		CollectionAssert.IsSubsetOf(new[] { "Editor", "Theme", "Documents", "Workbench", "IrisScript", "Keyboard" }, model.Pages.Select(static page => page.Id).ToArray());
		Assert.IsFalse(model.Pages.Any(static page => page.Id == "Lua"), "A language that the workspace does not use has no page.");
		Assert.IsNull(model.FindItem("editor.theme"), "There is no editor-only theme; the theme is chosen on its own page.");
		Assert.IsTrue(model.FindItem("editor.fontSize")!.Kind == OptionKind.Number && model.FindItem("editor.fontFamily")!.Kind == OptionKind.Font);
		Assert.AreEqual("Font family", model.FindItem("editor.fontFamily")!.Title);
	});

	[TestMethod]
	public void EachEditorSetting_ReachesTheOpenEditorsAtOnce_AndANewEditorStartsWithIt() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();
		var documents = studio.Services.GetRequiredService<DocumentSession>();
		ScriptEditorView view = documents.ActiveView!;

		(SettingDescriptor Descriptor, object Value, Func<ScriptEditorSettings, object> Read)[] cases =
		[
			(EditorSettings.FontFamily, "Courier New", static s => s.FontFamily),
			(EditorSettings.FontSize, 22.0, static s => s.FontSize),
			(EditorSettings.UndoStackSize, 512, static s => s.UndoStackSize),
			(EditorSettings.WordWrap, true, static s => s.WordWrap),
			(EditorSettings.LineNumbers, false, static s => s.ShowLineNumbers),
			(EditorSettings.HighlightCurrentLine, false, static s => s.HighlightCurrentLine),
			(EditorSettings.VisualSpaces, true, static s => s.ShowVisualSpaces),
			(EditorSettings.VisualTabs, true, static s => s.ShowVisualTabs),
			(EditorSettings.WheelZoom, false, static s => s.WheelZoom),
			(EditorSettings.Autocomplete, false, static s => s.AutocompleteEnabled),
			(EditorSettings.LiveErrors, false, static s => s.LiveErrorUnderlining),
			(EditorSettings.AutoCloseParentheses, false, static s => s.AutoCloseParentheses),
			(EditorSettings.AutoCloseBraces, false, static s => s.AutoCloseBraces),
			(EditorSettings.AutoCloseBrackets, false, static s => s.AutoCloseBrackets),
			(EditorSettings.AutoCloseQuotes, false, static s => s.AutoCloseQuotes),
			(EditorSettings.PasteReindent, false, static s => s.PasteReindent),
			(EditorSettings.StickyScroll, false, static s => s.StickyScroll),
			(EditorSettings.InlayHints, true, static s => s.InlayHints),
			(EditorSettings.CodeLenses, false, static s => s.CodeLenses)
		];

		foreach ((SettingDescriptor descriptor, object value, Func<ScriptEditorSettings, object> read) in cases)
		{
			SettingsWriteResult result = await settings.SetValueAsync(descriptor, value);

			Assert.IsTrue(result.Succeeded, descriptor.Id + ": " + result.Reason);
			await WpfTestHost.WaitUntilAsync(() => Equals(read(view.Settings), value), descriptor.Id + " reaches the open editor");
		}

		_ = await settings.SetValueAsync(EditorSettings.HoverDelay, 700);
		await WpfTestHost.WaitUntilAsync(() => view.Settings.HoverDelay == TimeSpan.FromMilliseconds(700), "the hover delay reaches the editor");

		string other = Path.Combine(studio.ScriptFolder, "Another.txt");

		File.WriteAllText(other, "[Level]\r\n");

		ScriptEditorView fresh = DocumentSession.GetView(await documents.OpenAsync(other))!;

		Assert.AreEqual(22.0, fresh.Settings.FontSize, "An editor that opens later takes the settings too.");
		Assert.IsTrue(fresh.Settings.WordWrap);
	});

	[TestMethod]
	public void TheTemporaryCompilerSwitch_IsShownForTrngOnly_DisablesBuildOnSave_AndEnablesTheIncludeMethod() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness trng = await StudioHarness.StartAsync(gameVersion: TRVersion.Game.TRNG);

		OptionsViewModel model = await CreateModelAsync(trng);
		OptionItemViewModel old = model.FindItem(IrisScriptSettings.UseNgCenter.Id)!;
		OptionItemViewModel include = model.FindItem(IrisScriptSettings.UseNewIncludeMethod.Id)!;
		OptionItemViewModel onSave = model.FindItem(IrisScriptSettings.BuildOnSave.Id)!;

		Assert.IsTrue(old.IsVisible, "A TRNG project has the switch.");
		Assert.IsFalse(old.ToggleValue, "It starts at its default (T30).");
		Assert.IsTrue(onSave.IsEnabled);
		Assert.IsFalse(include.IsEnabled, "The include method is for the old compiler only.");
		Assert.AreEqual("Used by the NG_Center compiler only.", include.Note, "The hint says why it is disabled while the build path is not NG Center (parity recheck P7).");
		Assert.AreEqual(true, include.ToggleValue, "It is on by default, as it was in the WinForms studio.");
		Assert.AreEqual(true, IrisScriptSettings.UseNewIncludeMethod.DefaultValue);

		old.ToggleValue = true;

		Assert.IsFalse(onSave.IsEnabled, "Build on save is off while the old compiler is selected.");
		StringAssert.Contains(onSave.Note, "old compiler");
		Assert.IsTrue(include.IsEnabled);
		Assert.AreEqual(string.Empty, include.Note);

		Assert.IsTrue(await model.ApplyAsync());

		var settings = trng.Services.GetRequiredService<ISettings>();

		Assert.IsTrue(settings.Get(IrisScriptSettings.UseNgCenter));
	});

	[TestMethod]
	public void TheReindentSpacing_IsReadFromTheSettings_EachTimeTheLanguageFormats() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();

		Assert.AreEqual(new TombLib.Scripting.IrisScript.Cleaning.IrisScriptFormatOptions(), IrisScriptSettings.ReadFormatOptions(settings), "The defaults are the ones of the old studio.");

		_ = await settings.SetValueAsync(IrisScriptSettings.SpaceBeforeEquals, true);
		_ = await settings.SetValueAsync(IrisScriptSettings.SpaceAfterComma, false);

		TombLib.Scripting.IrisScript.Cleaning.IrisScriptFormatOptions changed = IrisScriptSettings.ReadFormatOptions(settings);

		Assert.IsTrue(changed.SpaceBeforeEquals);
		Assert.IsFalse(changed.SpaceAfterComma);
		Assert.IsTrue(changed.SpaceAfterEquals);
	});

	[TestMethod]
	public void ATr4Project_HasNoCompilerSwitch_AndNoIncludeMethod() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(gameVersion: TRVersion.Game.TR4);

		OptionsViewModel model = await CreateModelAsync(studio);

		Assert.IsFalse(model.FindItem(IrisScriptSettings.UseNgCenter.Id)!.IsVisible);
		Assert.IsFalse(model.FindItem(IrisScriptSettings.UseNewIncludeMethod.Id)!.IsVisible);
		Assert.IsTrue(model.FindItem(IrisScriptSettings.BuildOnSave.Id)!.IsVisible);
	});

	[TestMethod]
	public void TheThemePage_ListsEveryThemeByOrigin_ChoosingOneIsADraft_AndApplyStoresItAndChangesTheEditors() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		OptionsViewModel model = await CreateModelAsync(studio);
		var editors = studio.Services.GetRequiredService<EditorThemeService>();
		var themes = studio.Services.GetRequiredService<AppThemeService>();
		ThemePageViewModel pageModel = model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single().Model;

		try
		{
			Assert.AreEqual(themes.Catalog.Entries.Count, pageModel.Picker.Items.Count, "Every theme is listed, the DarkUI ones included.");
			Assert.IsTrue(pageModel.Picker.Items.Select(static item => item.Group).Distinct().Count() > 2, "They are grouped by origin.");

			ThemeCatalogEntry chosen = themes.Catalog.Find(DarkTheme)!;

			pageModel.Picker.SelectedItem = pageModel.Picker.Items.Single(static item => item.Id == DarkTheme);

			Assert.IsTrue(model.AllPages.Single(static page => page.Id == "Theme").Custom!.HasChanges);
			Assert.AreSame(themes.GetCodeTheme(chosen), pageModel.PreviewTheme);
			Assert.AreNotEqual(DarkTheme, themes.StoredId, "Nothing is stored before Apply.");

			Assert.IsTrue(await model.ApplyAsync());

			Assert.AreEqual(DarkTheme, themes.StoredId);
			await WpfTestHost.WaitUntilAsync(() => ReferenceEquals(editors.CodeTheme, themes.GetCodeTheme(chosen)), "the editors take the code colors of the theme");
			Assert.IsFalse(File.Exists(Path.Combine(studio.UserFolder, "settings.json")) && File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json")).Contains("editor.theme", StringComparison.Ordinal), "No editor-only theme is written.");
		}
		finally
		{
			model.Dispose();
			await themes.SelectAsync(DarkUI.WPF.Theming.BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void ThePreview_StillFollowsTheDraftsAfterTheUserLeavesThePageAndComesBack() => WpfTestHost.RunAsync(async () =>
	{
		// Review of phase 8, finding 1: the preview was disposed when its page was taken out of the window, and the same, disposed instance came back.
		await using StudioHarness studio = await StudioHarness.StartAsync();

		OptionsViewModel model = await CreateModelAsync(studio);
		OptionsPageViewModel editor = model.AllPages.First(static page => page.Id == "Editor");
		var preview = (System.Windows.Controls.TabControl)editor.PreviewContent!;
		var view = (ScriptEditorView)((System.Windows.Controls.TabItem)preview.Items[0]!).Content;

		// The window shows another page: the content is unloaded, and shown again when the page is selected again.
		preview.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.FrameworkElement.UnloadedEvent));

		Assert.AreSame(preview, editor.PreviewContent, "The page keeps its preview.");

		bool wrap = view.Editor.WordWrap;

		model.FindItem("editor.wordWrap")!.ToggleValue = !wrap;

		Assert.AreEqual(!wrap, view.Editor.WordWrap, "The preview follows the draft after the page came back.");

		model.Dispose();

	});

	[TestMethod]
	public void TheSelectedDocumentTab_TakesTheSurfaceOfTheEditorTheme_AndGivesItBackWhenTheStudioStops() => WpfTestHost.RunAsync(async () =>
	{
		// Visual pass 8, the owner's choice D: the active tab joins the editor surface, whatever theme is on.
		object? before;

		await using (StudioHarness studio = await StudioHarness.StartAsync())
		{
			before = System.Windows.Application.Current.Resources[Nickelony.Toolkit.Docking.AvalonDock.Wpf.EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected];

			Assert.IsNotNull(before, "The studio writes the colour of the selected tab.");
			Assert.AreSame(
				System.Windows.Application.Current.Resources[Nickelony.CodeKit.Editor.Wpf.EditorResourceKeys.EditorSurfaceBackground],
				before,
				"The selected tab has the background of the editor.");
			Assert.AreSame(
				System.Windows.Application.Current.Resources[Nickelony.CodeKit.Editor.Wpf.EditorResourceKeys.EditorSurfaceForeground],
				System.Windows.Application.Current.Resources[Nickelony.Toolkit.Docking.AvalonDock.Wpf.EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundSelected]);
		}

		Assert.AreNotSame(
			before,
			System.Windows.Application.Current.Resources[Nickelony.Toolkit.Docking.AvalonDock.Wpf.EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected],
			"The colour goes when the studio stops (the bridge keeps its own, merged below).");
	});

	[TestMethod]
	[DataRow(LightTheme)]
	[DataRow(DarkTheme)]
	public void ALightOrADarkTheme_ColorsThePopupsAndTheMarkdownReadably(string id) => WpfTestHost.RunAsync(async () =>
	{
		// A theme that names the popup keys colors the popups itself (preview.70 writes the surface and the text of a popup, the completion tooltip included, from the same theme).
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var themes = studio.Services.GetRequiredService<AppThemeService>();

		try
		{
			await studio.ShowThemeAsync(id);

			ReportPopupContrast(System.Windows.Application.Current.Resources);
		}
		finally
		{
			themes.ApplyStored();
		}
	});

	[TestMethod]
	public void TheThemes_SwitchInBothDirections_AndThePopupsKeepTheirColors() => WpfTestHost.RunAsync(async () =>
	{
		// Disposing the previous color handle before the next apply must not hide a swap: the popups and the Markdown stay readable after each theme change (L1 of preview.68 and preview.69).
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var themes = studio.Services.GetRequiredService<AppThemeService>();
		var resources = System.Windows.Application.Current.Resources;

		try
		{
			foreach (string theme in new[] { LightTheme, DarkTheme, LightTheme, DarkUI.WPF.Theming.BuiltInThemes.Light.Id, DarkTheme, DarkUI.WPF.Theming.BuiltInThemes.Dark.Id })
			{
				await studio.ShowThemeAsync(theme);
				await WpfTestHost.WaitUntilAsync(() => PopupsHaveTheirColors(resources), "the popups have their colours on " + theme);

				ReportPopupContrast(resources);
			}
		}
		finally
		{
			themes.ApplyStored();
		}
	});

	[TestMethod]
	public void ATheme_ThatNamesNoPopupKeys_LeavesThePopupsInTheColorsOfTheWindow() => WpfTestHost.RunAsync(async () =>
	{
		// Preview.69 writes a popup surface only when the theme names its own keys; a theme with an editor background alone must leave every popup, the breadcrumb and the Markdown to the window.
		using var files = new UserThemeFiles();

		files.Add("minimal.json", """{ "name": "Minimal Light", "type": "light", "colors": { "editor.background": "#FAFAFA", "editor.foreground": "#101010" }, "tokenColors": [] }""");
		files.Add("minimal-dark.json", """{ "name": "Minimal Dark", "type": "dark", "colors": { "editor.background": "#101010", "editor.foreground": "#FAFAFA" }, "tokenColors": [] }""");

		await using StudioHarness studio = await StudioHarness.StartAsync();

		var themes = studio.Services.GetRequiredService<AppThemeService>();
		var resources = System.Windows.Application.Current.Resources;

		try
		{
			foreach (string theme in new[] { "user.minimal", "user.minimal-dark", "user.minimal" })
			{
				await studio.ShowThemeAsync(theme);
				await WpfTestHost.WaitUntilAsync(() => PopupsFollowThePalette(resources), "the popups follow the window on " + theme);

				AssertPopupsFollowThePalette(resources);
			}
		}
		finally
		{
			themes.ApplyStored();
		}
	});

	private static bool PopupsHaveTheirColors(System.Windows.ResourceDictionary resources)
		=> resources[Nickelony.CodeKit.LanguageFeatures.Wpf.LanguageFeaturesResourceKeys.FeaturePopupChromeBackground] is System.Windows.Media.SolidColorBrush
			&& resources[Nickelony.CodeKit.Markdown.Wpf.MarkdownResourceKeys.MarkdownRendererForeground] is System.Windows.Media.SolidColorBrush;

	private static bool PopupsFollowThePalette(System.Windows.ResourceDictionary resources)
		=> resources["Color_Background"] is System.Windows.Media.Color background
			&& resources[Nickelony.CodeKit.LanguageFeatures.Wpf.LanguageFeaturesResourceKeys.FeaturePopupChromeBackground] is System.Windows.Media.SolidColorBrush popup
			&& popup.Color == background;

	private static void ReportPopupContrast(System.Windows.ResourceDictionary resources)
	{
		var surface = (System.Windows.Media.SolidColorBrush)resources[Nickelony.CodeKit.LanguageFeatures.Wpf.LanguageFeaturesResourceKeys.FeaturePopupChromeBackground];
		var text = (System.Windows.Media.SolidColorBrush)resources[Nickelony.CodeKit.Markdown.Wpf.MarkdownResourceKeys.MarkdownRendererForeground];

		double contrast = TombLib.WPF.Theming.ColorContrast.GetRatio(surface.Color, text.Color);

		// The text of a hover must not be its surface (the two must come from one source); how well it reads is guidance and goes to the report.
		Assert.AreNotEqual(surface.Color, text.Color, $"The text of a hover and its surface are both {surface.Color}; the two must come from one source.");

		ContrastReport.Record("Options", "hover text on its surface", $"palette background {resources["Color_Background"]}", $"{text.Color} on {surface.Color}", contrast, ContrastReport.BodyText);
	}

	private static void AssertPopupsFollowThePalette(System.Windows.ResourceDictionary resources)
	{
		Assert.AreEqual(
			(System.Windows.Media.Color)resources["Color_Background"],
			((System.Windows.Media.SolidColorBrush)resources[Nickelony.CodeKit.LanguageFeatures.Wpf.LanguageFeaturesResourceKeys.FeaturePopupChromeBackground]).Color,
			"The popup keeps the surface of the palette.");
		Assert.AreEqual(
			(System.Windows.Media.Color)resources["Color_Text"],
			((System.Windows.Media.SolidColorBrush)resources[Nickelony.CodeKit.Markdown.Wpf.MarkdownResourceKeys.MarkdownRendererForeground]).Color,
			"The documentation of a hover keeps the text colour of the palette.");
	}

	[TestMethod]
	public void ATheme_ThatTheUserDropsInTheFolder_AppearsInTheList_AndABrokenOneShowsItsProblem() => WpfTestHost.RunAsync(async () =>
	{
		using var files = new UserThemeFiles();

		files.Add("broken.json", "{ this is not json");

		await using StudioHarness studio = await StudioHarness.StartAsync();

		OptionsViewModel model = await CreateModelAsync(studio);
		ThemePageViewModel pageModel = model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single().Model;

		Assert.IsTrue(pageModel.Picker.HasIssues, "A theme file that cannot be read says so on the page.");
		StringAssert.Contains(pageModel.Picker.Issues.First(), "broken.json");

		// A valid theme that is dropped while the window is open appears in the list at once (review of phase 8, finding 7).
		int before = pageModel.Picker.Items.Count;

		files.Add("dropped.json", """{ "name": "Dropped In", "type": "dark", "colors": { "editor.background": "#101010", "editor.foreground": "#EEEEEE" }, "tokenColors": [] }""");

		await WpfTestHost.WaitUntilAsync(() => pageModel.Picker.Items.Count > before, "the dropped theme is listed");

		Assert.IsTrue(pageModel.Picker.Items.Any(static item => item.Label.Contains("Dropped In", StringComparison.OrdinalIgnoreCase)));
	});

	[TestMethod]
	public void TheKeyboardPage_RefusesAKeyThatAnotherCommandHas_TakesItOver_AndApplyWritesTheFile() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		OptionsViewModel model = await CreateModelAsync(studio);
		ShortcutTableViewModel page = model.AllPages.Select(static page => page.Custom).OfType<KeyboardOptionsPage>().Single().Model;

		ShortcutRow save = page.AllRows.Single(static row => row.CommandId == "file.save");
		ShortcutRow saveAll = page.AllRows.Single(static row => row.CommandId == "file.saveAll");
		KeyChord saveChord = keys.Service.GetBindings("file.save")[0];

		Assert.IsFalse(string.IsNullOrEmpty(save.Shortcut));

		page.SelectedRow = saveAll;
		page.Record(saveChord);

		Assert.IsFalse(page.Assign(takeOver: false), "The keys of Save are not given away without asking.");
		StringAssert.Contains(page.Note, "Save");
		Assert.IsFalse(page.HasChanges);

		Assert.IsTrue(page.Assign(takeOver: true));
		Assert.AreEqual(string.Empty, save.Shortcut, "Save lost its keys.");
		Assert.IsTrue(save.IsChanged && saveAll.IsChanged);
		Assert.IsTrue(page.HasChanges && model.HasChanges);
		Assert.AreEqual(0, keys.Service.GetBindings("file.saveAll").Count(chord => chord == saveChord), "Nothing is written before Apply.");

		Assert.IsTrue(await model.ApplyAsync());
		CollectionAssert.AreEqual(new[] { saveChord }, keys.Service.GetBindings("file.saveAll").ToArray());
		Assert.AreEqual(0, keys.Service.GetBindings("file.save").Count);
		Assert.IsTrue(File.Exists(Path.Combine(studio.UserFolder, "keys.json")));

		// Reset puts the default back, and the file keeps only what differs.
		page.ResetAll();

		Assert.IsTrue(await model.ApplyAsync());
		Assert.AreEqual(1, keys.Service.GetBindings("file.save").Count);
		Assert.IsFalse(page.AllRows.Any(static row => row.IsChanged));
	});

	[TestMethod]
	public void TheDefaultKeys_FollowTheStandardOfVsCodeAndVisualStudio_AndTheOnesThatMovedAreListed() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		(string CommandId, string Expected)[] standard =
		[
			("edit.find", "Ctrl+F"), ("edit.replace", "Ctrl+H"), ("edit.findNext", "F3"), ("edit.findPrevious", "Shift+F3"), ("edit.findAll", "Alt+Enter"),
			("search.findInFiles", "Ctrl+Shift+F"), ("edit.goToDefinition", "F12"), ("edit.findReferences", "Shift+F12"), ("edit.goToImplementation", "Ctrl+F12"),
			("edit.rename", "F2"), ("build.run", "Ctrl+Shift+B / F7"), ("edit.toggleBookmark", "Ctrl+K, Ctrl+K"), ("file.closeAll", "Ctrl+K, Ctrl+W"),
			("document.commentLines", "Ctrl+K, Ctrl+C"), ("document.uncommentLines", "Ctrl+K, Ctrl+U"), ("document.reindent", "Shift+Alt+F"),
			("document.trimTrailingWhitespace", "Ctrl+K, Ctrl+X"), ("options.open", "Ctrl+,"), ("view.pane.explorer", "Ctrl+Shift+E"),
			("view.pane.problems", "Ctrl+Shift+M"), ("view.pane.output", "Ctrl+Shift+U"), ("edit.lookUpInCatalog", "Ctrl+K, Ctrl+I")
		];

		var kept = new List<string>();

		foreach ((string commandId, string expected) in standard)
		{
			string actual = string.Join(" / ", keys.Service.GetBindings(commandId).Select(chord => string.Join(", ", chord.Strokes.ToArray().Select(stroke => keys.GetDisplayText(stroke)))));

			if (actual != expected)
				kept.Add($"{commandId}: {actual} (expected {expected})");
		}

		Assert.AreEqual(0, kept.Count, string.Join("; ", kept));
	});

	[TestMethod]
	public void EveryRowOfTheKeyboardPage_HasATitle_NotTheIdOfTheCommand() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		OptionsViewModel model = await CreateModelAsync(studio);
		ShortcutTableViewModel page = model.AllPages.Select(static page => page.Custom).OfType<KeyboardOptionsPage>().Single().Model;

		string[] untitled = [.. page.AllRows.Where(static row => row.Title == row.CommandId).Select(static row => row.CommandId)];

		Assert.AreEqual(0, untitled.Length, "These commands have no text in the string table: " + string.Join(", ", untitled));
	});

	[TestMethod]
	public void TheClassicPreset_GivesTheOldKeysBack_ForTheCommandsThatMoved_AndResetAllGoesBackToTheStandard() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		OptionsViewModel model = await CreateModelAsync(studio);
		ShortcutTableViewModel page = model.AllPages.Select(static page => page.Custom).OfType<KeyboardOptionsPage>().Single().Model;

		string Show(string commandId)
			=> page.AllRows.Single(row => row.CommandId == commandId).Shortcut;

		page.UseClassicPreset();

		Assert.AreEqual("F9", Show("build.run"));
		Assert.AreEqual("Ctrl+B", Show("edit.toggleBookmark"));
		Assert.AreEqual("Ctrl+,", Show("edit.previousBookmark"), "Parity recheck P18: the bookmark keys come back with the preset.");
		Assert.AreEqual("Ctrl+.", Show("edit.nextBookmark"));
		Assert.AreEqual("Ctrl+Shift+B", Show("edit.clearBookmarks"));
		Assert.AreEqual(string.Empty, Show("options.open"), "Ctrl+Comma went to the bookmark, as in the classic TombIDE.");
		Assert.AreEqual("F12", Show("edit.lookUpInCatalog"));
		Assert.AreEqual(string.Empty, Show("edit.goToDefinition"), "F12 went to the lookup, as in the classic TombIDE.");
		Assert.AreEqual("Ctrl+Shift+W", Show("file.closeAll"));

		Assert.IsTrue(await model.ApplyAsync());
		Assert.AreEqual("F9", keys.GetDisplayText("build.run"));

		page.ResetAll();

		Assert.IsTrue(await model.ApplyAsync());
		Assert.AreEqual("Ctrl+Shift+B / F7", Show("build.run"));
		Assert.IsFalse(page.AllRows.Any(static row => row.IsChanged));
	});

	[TestMethod]
	public void TheKeyboardPage_CancelDropsTheStagedKeys_AndTheSearchFindsACommandByTitleAndByKey() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		OptionsViewModel model = await CreateModelAsync(studio);
		ShortcutTableViewModel page = model.AllPages.Select(static page => page.Custom).OfType<KeyboardOptionsPage>().Single().Model;

		page.SelectedRow = page.AllRows.Single(static row => row.CommandId == "file.save");
		page.Remove();

		Assert.IsTrue(page.HasChanges);

		model.Cancel();

		Assert.IsFalse(page.HasChanges);
		Assert.IsFalse(string.IsNullOrEmpty(page.AllRows.Single(static row => row.CommandId == "file.save").Shortcut));

		model.SearchText = "save all";

		Assert.IsTrue(model.Pages.Any(static page => page.Id == "Keyboard"), "The search finds the page by a command that it holds.");
		Assert.IsTrue(page.Rows.Any(static row => row.CommandId == "file.saveAll"));
		Assert.IsFalse(page.Rows.Any(static row => row.CommandId == "file.open"));
	});

	[TestMethod]
	public void TheKeyboardPage_ListsTheKeysOfTheHostBeforeTheKeysOfTheStudio_AndDisablesTheChoiceOfTheScope() => WpfTestHost.RunAsync(async () =>
	{
		var host = new HostShortcuts(Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"), "ShellKeyBindings.json"));

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IShortcutSourceProvider>(host));

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		host.Studio = StudioShortcutCommands.CreateSource(keys, studio.Services.GetRequiredService<ILocalizationService>());

		OptionsViewModel model = await studio.Services.GetRequiredService<OptionsService>().CreateModelAsync(keys, CancellationToken.None);
		ShortcutTableViewModel page = model.AllPages.Select(static page => page.Custom).OfType<KeyboardOptionsPage>().Single().Model;

		Assert.AreEqual("shell.openProjectFolder", page.AllRows[0].CommandId, "The one table lists the keys of the host (F47), its groups first.");
		Assert.AreEqual("Outside the Studio", page.AllRows[0].Where);
		Assert.AreEqual("Everywhere", page.AllRows.Single(static row => row.CommandId == "shell.launchGame").Where);
		Assert.IsTrue(page.AllRows.Any(static row => row.CommandId == "file.save"), "And the keys of the studio.");

		model.SelectedPage = model.Pages.Single(static page => page.Id == KeyboardOptionsPage.PageId);

		Assert.IsFalse(model.CanChooseScope, "Keys are per user: the choice of User or This project does not apply to them.");

		model.SelectedPage = model.Pages.Single(static page => page.Id == "Editor");

		Assert.IsTrue(model.CanChooseScope);
	});

	[TestMethod]
	public void TheKeyboardPage_ShowsTheOneTableWithBandsAndStripes_InDarkAndLight() => WpfTestHost.RunAsync(async () =>
	{
		var host = new HostShortcuts(Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"), "ShellKeyBindings.json"));

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IShortcutSourceProvider>(host));

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		host.Studio = StudioShortcutCommands.CreateSource(keys, studio.Services.GetRequiredService<ILocalizationService>());

		try
		{
			foreach (Theme theme in new[] { Theme.Dark, Theme.Light })
			{
				ThemeManager.Apply(theme);

				OptionsViewModel model = await studio.Services.GetRequiredService<OptionsService>().CreateModelAsync(keys, CancellationToken.None);
				var window = new OptionsWindow(model, new Size(1000, 720), static _ => { }) { ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };

				try
				{
					window.Show();
					model.SelectedPage = model.Pages.Single(static page => page.Id == KeyboardOptionsPage.PageId);
					window.UpdateLayout();
					WpfTestHost.Flush();

					var content = (FrameworkElement)window.Content;

					_ = ThemeTestKit.Render(content, content.ActualWidth, content.ActualHeight, "shortcut-table-studio-options", theme);

					Assert.IsTrue(FindAll<GroupItem>(content).Count() >= 3, "The table opens each category with a band.");
					Assert.AreEqual(2, FindAll<DataGrid>(content).Single().AlternationCount, "The rows are striped.");

					// F53: the page says in one line why the keys have no project scope; every button of the table has an icon.
					Assert.IsTrue(FindAll<TextBlock>(content).Any(static text => text.Visibility == Visibility.Visible && text.Text == "Shortcuts are personal: they are not saved with the project."), "The scope note of the page.");
					Assert.AreEqual(7, FindAll<SvgIconImage>(content).Count(static icon => icon.Source is not null), "Each of the seven buttons has an icon.");
				}
				finally
				{
					window.Close();
					model.Dispose();
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}
	});

	private static IEnumerable<T> FindAll<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, index);

			if (child is T match)
				yield return match;

			foreach (T inner in FindAll<T>(child))
				yield return inner;
		}
	}
	[TestMethod]
	public void AStudioThatStandsAlone_HasACommandThatOpensTheShortcutTable() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(show: false);

		CommandHost host = studio.Provider.GetRequiredService<CommandHost>();

		Assert.IsTrue(host.Catalog.Descriptors.Any(static descriptor => descriptor.Id == StudioCommandIds.OptionsKeyboardShortcuts), "The palette of a studio that stands alone reaches the shortcut table.");
		Assert.AreEqual("General/keyboard", host.Catalog.Descriptors.Single(static descriptor => descriptor.Id == StudioCommandIds.OptionsKeyboardShortcuts).IconKey, "The Help menu and the palette show the keyboard (F54).");
	});

	// The table of a host with one command that works everywhere, and the keys of the studio that the test gives it.
	private sealed class HostShortcuts(string file) : IShortcutSourceProvider
	{
		public IShortcutSource? Studio { get; set; }

		private sealed class NoEditor : IEditorFocusProbe
		{
			public bool IsEditorFocused => false;
		}

		public async Task<IReadOnlyList<IShortcutSource>> GetSourcesAsync(CancellationToken cancellationToken)
		{
			WorkbenchKeyBinding[] declarations =
			[
				WorkbenchKeyBinding.Create("shell.openProjectFolder", KeyScope.Global, new KeyStroke(KeyCode.F3, KeyModifiers.None)),
				WorkbenchKeyBinding.Create("shell.switchProject", KeyScope.Global, new KeyStroke(KeyCode.P, KeyModifiers.Control | KeyModifiers.Alt)),
				WorkbenchKeyBinding.Create("shell.showAllCommands", KeyScope.Global, new KeyStroke(KeyCode.P, KeyModifiers.Control | KeyModifiers.Shift)),
				WorkbenchKeyBinding.Create("shell.navigateBack", KeyScope.Global, new KeyStroke(KeyCode.Left, KeyModifiers.Alt)),
				WorkbenchKeyBinding.Create("shell.launchGame", KeyScope.Global, new KeyStroke(KeyCode.F4, KeyModifiers.None))
			];

			WorkbenchKeyBindings keys = await WorkbenchKeyBindings.CreateAsync(new CommandHost(), declarations, file, new NoEditor(), cancellationToken: cancellationToken);

			// The categories of the shell in their order (ShellCommandCategories): Project, Navigation, Game.
			WorkbenchShortcutSource shell = new(
				keys,
				[
					new ShortcutCommand("shell.openProjectFolder", "Open Project Folder", "Project", 0, ShortcutPlace.Shell),
					new ShortcutCommand("shell.switchProject", "Switch Project", "Project", 0, ShortcutPlace.Everywhere),
					new ShortcutCommand("shell.showAllCommands", "Show All Commands", "Navigation", 1, ShortcutPlace.Shell),
					new ShortcutCommand("shell.navigateBack", "Go Back", "Navigation", 1, ShortcutPlace.Everywhere),
					new ShortcutCommand("shell.launchGame", "Launch Game", "Game", 2, ShortcutPlace.Everywhere)
				]);

			return Studio is { } studio ? [shell, studio] : [shell];
		}
	}
	[TestMethod]
	public void AProfileFullOfOldConfigurationFiles_StartsWithTheDefaults_AndLeavesThemAsTheyWere() => WpfTestHost.RunAsync(async () =>
	{
		string root = Path.Combine(Path.GetTempPath(), "studio-tests", Guid.NewGuid().ToString("N"));
		string[] oldFiles = [Path.Combine(root, "user", "TextEditors", "ClassicScriptConfiguration.xml"), Path.Combine(root, "user", "TombIDEConfiguration.xml"), Path.Combine(root, "Script", "Script.bkmrk"), Path.Combine(root, "user", "TextEditors", "ColorSchemes", "ClassicScript", "Mine.cssch")];
		var before = new Dictionary<string, string>();

		foreach (string file in oldFiles)
		{
			_ = Directory.CreateDirectory(Path.GetDirectoryName(file) ?? string.Empty);
			File.WriteAllText(file, "<Configuration><FontSize>30</FontSize><UndoStackSize>16</UndoStackSize></Configuration>");
		}

		await using (StudioHarness studio = await StudioHarness.StartAsync(existingRoot: root))
		{
			var settings = studio.Services.GetRequiredService<ISettings>();

			Assert.AreEqual(EditorSettings.FontSize.Default, settings.Get(EditorSettings.FontSize), "The old configuration is never read.");
			Assert.AreEqual(EditorSettings.UndoStackSize.Default, settings.Get(EditorSettings.UndoStackSize));
			Assert.AreEqual(EditorSettings.FontSize.Default, DocumentSession.GetView((await studio.Services.GetRequiredService<DocumentSession>().OpenAsync(Path.Combine(studio.ScriptFolder, "Script.txt")))!)!.Settings.FontSize);

			foreach (string file in oldFiles)
				before[file] = File.ReadAllText(file);

			_ = await studio.Services.GetRequiredService<ISettings>().SetValueAsync(EditorSettings.WordWrap, true);

			_ = await studio.StopAsync();

			foreach (string file in oldFiles)
				Assert.AreEqual(before[file], File.ReadAllText(file), file + " stayed as it was.");
		}
	});

	[TestMethod]
	public void TheSettingsFile_RoundTrips_AFileOfAnOlderForm_IsRead_AndAHandEditShowsInTheModel() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
		{
			_ = Directory.CreateDirectory(studio.UserFolder);

			// A file with no version (the form before the first upgrade) and a key that this build does not know.
			File.WriteAllText(Path.Combine(studio.UserFolder, "settings.json"), "{ \"editor.fontSize\": 20, \"someFutureSetting\": 1 }");
		});

		var settings = studio.Services.GetRequiredService<ISettings>();
		OptionsViewModel model = await CreateModelAsync(studio);

		Assert.AreEqual(20.0, settings.Get(EditorSettings.FontSize));
		Assert.AreEqual(20.0, model.FindItem("editor.fontSize")!.NumberValue);

		model.FindItem("editor.wordWrap")!.ToggleValue = true;

		Assert.IsTrue(await model.ApplyAsync());

		string json = File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json"));

		StringAssert.Contains(json, "\"editor.fontSize\": 20");
		StringAssert.Contains(json, "\"editor.wordWrap\": true");
		StringAssert.Contains(json, "someFutureSetting", "A key that this build does not know is kept, not dropped.");
		StringAssert.Contains(json, "\"version\"", "The file carries its version once the studio wrote it.");

		// A hand edit while the window is open shows in the settings that have no draft.
		File.WriteAllText(Path.Combine(studio.UserFolder, "settings.json"), "{ \"version\": 1, \"editor.fontSize\": 26 }");
		await settings.ReloadAsync();
		await WpfTestHost.WaitUntilAsync(() => model.FindItem("editor.fontSize")!.NumberValue == 26.0, "the hand edit shows in the window");
	});

	[TestMethod]
	public void TheMinimapScale_ReadsStoredIntsAndFractions_AndRefusesAScaleOutsideItsRange() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: static studio =>
		{
			_ = Directory.CreateDirectory(studio.UserFolder);

			// The old form stored an int from 1 to 3.
			File.WriteAllText(Path.Combine(studio.UserFolder, "settings.json"), "{ \"version\": 1, \"editor.minimap.scale\": 2 }");
		});

		var settings = studio.Services.GetRequiredService<ISettings>();

		Assert.AreEqual(2.0, settings.Get(EditorSettings.MinimapScale), "A stored int 2 reads as 2.0, with no loss.");

		File.WriteAllText(Path.Combine(studio.UserFolder, "settings.json"), "{ \"version\": 1, \"editor.minimap.scale\": 0.75 }");
		await settings.ReloadAsync();

		Assert.AreEqual(0.75, settings.Get(EditorSettings.MinimapScale), "A stored fraction is read as it is.");

		_ = await settings.SetValueAsync(EditorSettings.MinimapScale, 1.25);

		StringAssert.Contains(File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json")), "\"editor.minimap.scale\": 1.25");
		Assert.AreEqual(1.25, settings.Get(EditorSettings.MinimapScale), "A fraction round-trips through the file.");

		File.WriteAllText(Path.Combine(studio.UserFolder, "settings.json"), "{ \"version\": 1, \"editor.minimap.scale\": 5 }");
		await settings.ReloadAsync();

		Assert.AreEqual(1.0, settings.Get(EditorSettings.MinimapScale), "A stored scale outside 0.5 to 3 gives the default.");

		Assert.IsNull(EditorSettings.MinimapScale.ValidateValue(0.5));
		Assert.IsNull(EditorSettings.MinimapScale.ValidateValue(3.0));
		Assert.IsNotNull(EditorSettings.MinimapScale.ValidateValue(0.25));
		Assert.IsNotNull(EditorSettings.MinimapScale.ValidateValue(3.25));
		Assert.IsNotNull(EditorSettings.MinimapScale.ValidateValue(double.NaN));
	});

	[TestMethod]
	public void TheMinimapScaleOfTheEditorOptions_ClampsToItsRange_AndNaNGivesOne()
	{
		Assert.AreEqual(2.0, EditorSettings.ClampMinimapScale(2.0));
		Assert.AreEqual(0.75, EditorSettings.ClampMinimapScale(0.75));
		Assert.AreEqual(0.5, EditorSettings.ClampMinimapScale(0.1));
		Assert.AreEqual(3.0, EditorSettings.ClampMinimapScale(7.0));
		Assert.AreEqual(3.0, EditorSettings.ClampMinimapScale(double.PositiveInfinity));
		Assert.AreEqual(1.0, EditorSettings.ClampMinimapScale(double.NaN));
		Assert.AreEqual(1.0, EditorSettings.ClampMinimapScale(null));
	}

	[TestMethod]
	public void TheMinimapScale_IsAFractionalNumberBox_ThatKeepsAQuarter() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		OptionsViewModel model = await CreateModelAsync(studio);
		OptionItemViewModel? scale = model.FindItem("editor.minimap.scale");

		Assert.IsNotNull(scale);

		Assert.AreEqual(OptionKind.Number, scale.Kind);
		Assert.AreEqual(0.5, scale.Minimum);
		Assert.AreEqual(3.0, scale.Maximum);
		Assert.AreEqual(0.25, scale.Step);
		Assert.AreEqual(2, scale.DecimalPlaces, "A step of a quarter needs two decimals.");

		scale.NumberValue = 0.75;

		Assert.AreEqual(0.75, scale.NumberValue, "A double setting is not rounded to a whole number.");
		Assert.IsTrue(await model.ApplyAsync());
		Assert.AreEqual(0.75, studio.Services.GetRequiredService<ISettings>().Get(EditorSettings.MinimapScale));
		OptionItemViewModel? fontSize = model.FindItem("editor.fontSize");

		Assert.IsNotNull(fontSize);
		Assert.AreEqual(0, fontSize.DecimalPlaces, "A whole step keeps whole numbers.");
	});
}
