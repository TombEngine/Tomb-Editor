using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Commands;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Editing;
using TombIDE.ScriptingStudio.Languages.IrisScript;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombIDE.ScriptingStudio.Tests.Languages;
using TombLib.LevelData;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The previews of the Options window (F91, F92) and the marker of a changed setting (F94): a preview shows the text and how it looks, never the map around it; it follows every
/// setting the window holds before Apply, a script shows reindented with the options of the window, Cancel gives the applied state back, and nothing reaches an open editor
/// until Apply.
/// </summary>
[TestClass]
public class OptionsPreviewTests
{
	private static async Task<OptionsViewModel> CreateModelAsync(StudioHarness studio)
	{
		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		return studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);
	}

	private static ScriptEditorView IrisScriptPreview(OptionsViewModel model)
	{
		var preview = (SettingsPreview)model.AllPages.Single(static page => page.Id == "IrisScript").PreviewContent!;

		return (ScriptEditorView)((TabItem)preview.Items[0]!).Content;
	}

	private static ScriptEditorView EditorPagePreview(OptionsViewModel model)
	{
		var preview = (SettingsPreview)model.AllPages.Single(static page => page.Id == "Editor").PreviewContent!;

		return (ScriptEditorView)preview.Items.Cast<TabItem>().Select(static tab => tab.Content).OfType<ScriptEditorView>().First(static view => view.Editor.Document.Text.StartsWith("[Level]", StringComparison.Ordinal));
	}

	private static async Task<ScriptEditorView> OpenAsync(StudioHarness studio, string name)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.Root, name));

		return documents.ActiveView!;
	}

	private static void Seed(StudioHarness studio)
	{
		File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
		File.WriteAllText(Path.Combine(studio.Root, "Brackets.txt"), "(a [b] c)\r\n");
	}

	private static async Task<CommandRunOutcome> RunAsync(StudioHarness studio, string id)
		=> (await studio.Provider.GetRequiredService<CommandHost>().RunAsync(new CommandRunRequest(id))).Outcome;

	private static void AssertNoMapAround(ScriptEditorView view, string because)
	{
		Assert.AreEqual(Visibility.Collapsed, view.Overview.Visibility, "The scroll map is not drawn: " + because);
		Assert.IsFalse(view.Overview.IsMinimapShown, "The minimap is not drawn: " + because);
		Assert.AreEqual(ScrollBarVisibility.Hidden, view.Editor.VerticalScrollBarVisibility, "The scroll bar is not drawn either: " + because);
		Assert.AreEqual(Visibility.Collapsed, view.Breadcrumbs.Visibility, "No breadcrumbs: " + because);
	}

	[TestMethod]
	public void ThePreviews_ShowNoMinimapOrScrollMap_WhateverTheSettingSays_AndWhenItChangesWhileTheWindowIsOpen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();

		// The minimap and the scroll map are on, as the owner has them.
		Assert.IsTrue(settings.Get(EditorSettings.Minimap));
		Assert.IsTrue(settings.Get(EditorSettings.OverviewRuler));

		ScriptEditorView open = await OpenAsync(studio, "Brackets.txt");

		Assert.IsTrue(open.Overview.IsMinimapShown, "An editor of a document keeps its minimap.");

		OptionsViewModel model = await CreateModelAsync(studio);
		ThemeOptionsPage themePage = model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single();
		var themeView = (ThemeOptionsView)themePage.CreateContent(model);

		try
		{
			ScriptEditorView editorPage = EditorPagePreview(model);
			ScriptEditorView irisPage = IrisScriptPreview(model);
			var themeEditor = (ScriptEditorView)((TabItem)themeView.PreviewTabs.Items[0]!).Content;

			foreach ((string name, ScriptEditorView view) in new[] { ("Editor page", editorPage), ("IrisScript page", irisPage), ("Theme page", themeEditor) })
				AssertNoMapAround(view, name + " at the start");

			// Off and on again in the draft, then each of the settings that only act with the map, and the lenses and hints.
			foreach (string id in new[] { "editor.minimap", "editor.overviewRuler", "editor.minimap", "editor.overviewRuler", "editor.codeLenses", "editor.inlayHints", "editor.stickyScroll" })
			{
				OptionItemViewModel item = model.FindItem(id)!;

				item.ToggleValue = !item.ToggleValue;
				item.ToggleValue = !item.ToggleValue;
				item.ToggleValue = !item.ToggleValue;

				foreach ((string name, ScriptEditorView view) in new[] { ("Editor page", editorPage), ("IrisScript page", irisPage), ("Theme page", themeEditor) })
					AssertNoMapAround(view, name + " after the draft of " + id);
			}

			// The setting changes while the window is open: from the View menu, and from a hand edit of the file.
			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
			await WpfTestHost.WaitUntilAsync(() => !open.Overview.IsMinimapShown, "the minimap of the open editor to go");

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleMinimap));
			await WpfTestHost.WaitUntilAsync(() => open.Overview.IsMinimapShown, "the minimap of the open editor to come back");

			foreach ((string name, ScriptEditorView view) in new[] { ("Editor page", editorPage), ("IrisScript page", irisPage), ("Theme page", themeEditor) })
				AssertNoMapAround(view, name + " after the View menu");

			// The preview itself takes the settings that it shows from the same place.
			ScriptEditorSettings forPreview = EditorPreviewFactory.ForPreview(new ScriptEditorSettings { Minimap = true, OverviewRuler = true, CodeLenses = true, InlayHints = true });

			Assert.IsFalse(forPreview.Minimap || forPreview.OverviewRuler || forPreview.CodeLenses || forPreview.InlayHints);
		}
		finally
		{
			themeView.Dispose();
			model.Dispose();
		}
	});

	[TestMethod]
	public void TheIrisScriptPreview_ShowsTheSampleOfTheOldStudio_ReindentedWithTheOptionsOfTheWindow_BeforeApply() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var settings = studio.Services.GetRequiredService<ISettings>();

		OptionsViewModel model = await CreateModelAsync(studio);
		ScriptEditorView preview = IrisScriptPreview(model);

		try
		{
			string Text() => preview.Editor.Document.Text;

			StringAssert.Contains(Text(), "[Level]\r\nName= The Temple of Karnak\r\nRain= ENABLED, 12   ; Has error\r\n", "The defaults of the options: a space after the equals sign and after each comma, no more than one space in a row, and the gap before the comment as written.");
			Assert.IsFalse(Text().Contains("FLAG_FOG", StringComparison.Ordinal), "The sample is the one of the WinForms studio, a valid script.");

			model.FindItem("irisScript.format.spaceBeforeEquals")!.ToggleValue = true;
			StringAssert.Contains(Text(), "Rain = ENABLED");
			StringAssert.Contains(Text(), "Layer1 = 128");

			model.FindItem("irisScript.format.spaceAfterEquals")!.ToggleValue = false;
			StringAssert.Contains(Text(), "Rain =ENABLED");

			model.FindItem("irisScript.format.spaceBeforeComma")!.ToggleValue = true;
			StringAssert.Contains(Text(), "ENABLED , 12");

			model.FindItem("irisScript.format.spaceAfterComma")!.ToggleValue = false;
			StringAssert.Contains(Text(), "ENABLED ,12");

			model.FindItem("irisScript.format.collapseSpaces")!.ToggleValue = false;
			StringAssert.Contains(Text(), "Name =The  Temple  of  Karnak", "Without the reduction the double spaces stay.");

			Assert.AreEqual(0, preview.ChangedLines.Count, "A new text is the saved text of the preview: no line is marked as changed.");
			Assert.IsTrue(preview.Editor.IsReadOnly);

			// Nothing was applied.
			Assert.IsTrue(settings.Get(IrisScriptSettings.SpaceAfterEquals));
			Assert.IsFalse(settings.Get(IrisScriptSettings.SpaceBeforeEquals));
			Assert.IsFalse(File.Exists(Path.Combine(studio.UserFolder, "settings.json")) && File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json")).Contains("irisScript.format", StringComparison.Ordinal));

			// Cancel gives the applied state back.
			model.Cancel();
			StringAssert.Contains(Text(), "Rain= ENABLED, 12   ; Has error");
		}
		finally
		{
			model.Dispose();
		}
	});

	[TestMethod]
	public void ThePreview_FollowsEachKindOfSetting_BeforeApply_AndTheOpenEditorDoesNot_AndCancelGivesItBack() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();
		ScriptEditorView open = await OpenAsync(studio, "Brackets.txt");

		double openSize = open.Editor.FontSize;
		string openFamily = open.Editor.FontFamily.Source;
		bool openSpaces = open.Editor.Options.ShowSpaces;

		OptionsViewModel model = await CreateModelAsync(studio);
		ThemeOptionsPage themePage = model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single();
		var themeView = (ThemeOptionsView)themePage.CreateContent(model);

		try
		{
			ScriptEditorView preview = EditorPagePreview(model);
			var themePreview = (ScriptEditorView)((TabItem)themeView.PreviewTabs.Items[0]!).Content;

			double size = preview.Editor.FontSize;
			string family = preview.Editor.FontFamily.Source;

			Assert.AreEqual(openSize, size, "The same font before anything changes.");
			Assert.IsFalse(preview.Editor.Options.ShowSpaces);

			// A font: the size and the family.
			model.FindItem("editor.fontSize")!.NumberValue = 28;
			model.FindItem("editor.fontFamily")!.TextValue = "Segoe UI";

			Assert.AreEqual(28.0, preview.Editor.FontSize);
			Assert.AreEqual("Segoe UI", preview.Editor.FontFamily.Source);
			Assert.AreEqual(28.0, themePreview.Editor.FontSize, "The preview of the Theme page shows the font that is being chosen too.");

			// A whitespace flag, and the guides.
			model.FindItem("editor.visualSpaces")!.ToggleValue = true;

			Assert.IsTrue(preview.Editor.Options.ShowSpaces);

			model.FindItem("editor.lineNumbers")!.ToggleValue = false;

			Assert.IsFalse(preview.Editor.ShowLineNumbers);

			// A color: the theme of the page, before it is applied.
			ThemePageViewModel pageModel = themePage.Model;
			string stored = themes.StoredId;
			ThemePickerItem light = pageModel.Picker.Items.Single(static item => string.Equals(item.Id, BuiltInThemes.Light.Id, StringComparison.OrdinalIgnoreCase));

			pageModel.Picker.SelectedItem = light;

			Assert.AreSame(pageModel.PreviewTheme, themePreview.Theme, "The preview takes the code colors of the chosen theme.");
			Assert.AreEqual(stored, themes.StoredId, "Nothing is stored before Apply.");

			// The editor that is open did not move, and no setting or file did.
			Assert.AreEqual(openSize, open.Editor.FontSize);
			Assert.AreEqual(openFamily, open.Editor.FontFamily.Source);
			Assert.AreEqual(openSpaces, open.Editor.Options.ShowSpaces);
			Assert.IsTrue(open.Editor.ShowLineNumbers);
			Assert.AreEqual(EditorSettings.FontSize.DefaultValue, settings.Get(EditorSettings.FontSize));
			Assert.IsFalse(settings.Get(EditorSettings.VisualSpaces));
			Assert.IsFalse(File.Exists(Path.Combine(studio.UserFolder, "settings.json")) && File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json")).Contains("editor.fontSize", StringComparison.Ordinal));

			// Cancel: the preview shows the applied state again.
			model.Cancel();

			Assert.AreEqual(size, preview.Editor.FontSize);
			Assert.AreEqual(family, preview.Editor.FontFamily.Source);
			Assert.IsFalse(preview.Editor.Options.ShowSpaces);
			Assert.IsTrue(preview.Editor.ShowLineNumbers);
			Assert.AreEqual(size, themePreview.Editor.FontSize);
			Assert.AreSame(pageModel.PreviewTheme, themePreview.Theme);
			Assert.AreNotSame(themes.GetCodeTheme(themes.Catalog.Find(BuiltInThemes.Light.Id)!), themePreview.Theme, "The theme of the picker is the stored one again.");
		}
		finally
		{
			themeView.Dispose();
			model.Dispose();
			themes.ApplyStored();
		}
	});

	[TestMethod]
	public void ShowSpaces_ToggledFromTheViewMenuAndBack_ClearsTheMarkerWhileOptionsIsOpen() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed);

		var settings = studio.Services.GetRequiredService<ISettings>();
		OptionsViewModel model = await CreateModelAsync(studio);

		try
		{
			OptionItemViewModel spaces = model.FindItem("editor.visualSpaces")!;

			Assert.IsFalse(spaces.IsModified);

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleRenderWhitespace));
			await WpfTestHost.WaitUntilAsync(() => spaces.IsModified, "the marker to show the value that the View menu wrote");

			Assert.IsTrue(spaces.ToggleValue);
			Assert.IsTrue(spaces.ResetCommand.CanExecute(null));

			Assert.AreEqual(CommandRunOutcome.Completed, await RunAsync(studio, EditorCommandIds.ViewToggleRenderWhitespace));
			await WpfTestHost.WaitUntilAsync(() => !spaces.ToggleValue, "the row to show the value that the View menu wrote back");

			Assert.IsTrue(settings.IsSet(EditorSettings.VisualSpaces, SettingScopes.User), "The View menu left the default value in the file.");
			Assert.IsFalse(spaces.IsModified, "Show spaces is at its default: no marker.");
			Assert.IsFalse(spaces.ResetCommand.CanExecute(null), "And no Reset button.");
			Assert.IsFalse(model.FindItem("editor.visualTabs")!.IsModified, "The tabs were toggled with the spaces and went back with them.");
		}
		finally
		{
			model.Dispose();
		}
	});

	[TestMethod]
	public void TheOptionsWindow_ShowsThePreviewsWithoutTheMinimap_AndTheReindentedScript_InDark() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();

		ThemeManager.Apply(Theme.Dark);

		OptionsViewModel model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);
		var window = new OptionsWindow(model, new Size(888, 660), static _ => { }) { ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000 };

		try
		{
			window.Show();
			model.SelectedPage = model.Pages.Single(static page => page.Id == "Theme");
			window.UpdateLayout();
			WpfTestHost.Flush();

			var content = (FrameworkElement)window.Content;

			_ = ThemeTestKit.Render(content, content.ActualWidth, content.ActualHeight, "r6d-after-theme", Theme.Dark);

			model.SelectedPage = model.Pages.Single(static page => page.Id == "IrisScript");
			window.UpdateLayout();
			WpfTestHost.Flush();

			model.FindItem("irisScript.format.spaceBeforeEquals")!.ToggleValue = true;
			model.FindItem("irisScript.format.spaceBeforeComma")!.ToggleValue = true;
			window.UpdateLayout();
			WpfTestHost.Flush();

			_ = ThemeTestKit.Render(content, content.ActualWidth, content.ActualHeight, "r6d-after-iris-reindent", Theme.Dark);

			StringAssert.Contains(IrisScriptPreview(model).Editor.Document.Text, "Rain = ENABLED , 12   ; Has error");
		}
		finally
		{
			window.Close();
			model.Dispose();
		}
	});

	[TestMethod]
	public void TheIrisScriptPreviewOfATrngProject_ColorsANewCommandApartFromAClassicOne_AndKeepsDoingSoWhenTheSampleChanges() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync(seed: Seed, gameVersion: TRVersion.Game.TRNG);

		// VS15 gave the classic commands MediumAquamarine and the new ones SpringGreen.
		await studio.ShowThemeAsync("tombide.vs15");

		OptionsViewModel model = await CreateModelAsync(studio);
		ScriptEditorView preview = IrisScriptPreview(model);
		var window = new Window { Content = model.AllPages.Single(static page => page.Id == "IrisScript").PreviewContent, Width = 600, Height = 300, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

		try
		{
			window.Show();

			StringAssert.Contains(preview.Editor.Document.Text, "Snow= SNOW_ALL_OUTSIDE", "The sample has a command that TRNG added.");

			await WpfTestHost.WaitUntilAsync(() => IrisScriptCommandColorTests.ColorAt(preview, "Snow") == "#00FF7F", "the new command Snow= of the sample to take the color of the new commands");

			Assert.AreEqual("#66CDAA", IrisScriptCommandColorTests.ColorAt(preview, "Name"), "A classic command of the sample.");
			Assert.AreEqual("#66CDAA", IrisScriptCommandColorTests.ColorAt(preview, "Layer1"), "A second classic command of the sample.");

			// A change of the options writes the sample again, and the new text gets its colors too.
			(model.FindItem("irisScript.format.spaceBeforeEquals") ?? throw new AssertFailedException("The option exists.")).ToggleValue = true;

			StringAssert.Contains(preview.Editor.Document.Text, "Snow = SNOW_ALL_OUTSIDE");

			await WpfTestHost.WaitUntilAsync(() => IrisScriptCommandColorTests.ColorAt(preview, "Snow") == "#00FF7F" && IrisScriptCommandColorTests.ColorAt(preview, "Name") == "#66CDAA", "the colors of the sample after the change of an option");
		}
		finally
		{
			window.Close();
			model.Dispose();
		}
	});
}
