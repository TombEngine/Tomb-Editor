using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The page "Theme" (F43): one list of every theme (the shared picker in its list layout) with the code previews beside it, which follow the selection; Apply stores the
/// theme of the shell only, Cancel and Reset take the picker back. The page owns no Studio setting, and an <c>editor.theme</c> of an older preview is never read.
/// </summary>
[TestClass]
public class ThemeOptionsPageTests
{
	private static async Task<(OptionsViewModel Model, ThemeOptionsPage Page)> CreateAsync(StudioHarness studio)
	{
		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		OptionsViewModel model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);

		return (model, model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single());
	}

	private static ThemeCatalogEntry Entry(AppThemeService themes, string id)
	{
		ThemeCatalogEntry? entry = themes.Catalog.Find(id);

		Assert.IsNotNull(entry, id);

		return entry;
	}

	private static Color SurfaceOf(AppThemeService themes, string id)
	{
		IReadOnlyDictionary<string, ArgbColor>? colors = themes.GetEditorColors(Entry(themes, id));

		Assert.IsNotNull(colors, id);

		ArgbColor color = colors["EditorSurfaceBackground"];

		return Color.FromArgb(color.A, color.R, color.G, color.B);
	}

	private static Color PreviewSurface(ThemeOptionsView view)
	{
		if (view.PreviewTabs.Items[0] is not TabItem { Content: ScriptEditorView preview })
			throw new AssertFailedException("The first preview tab holds an editor.");

		return ((SolidColorBrush)preview.Editor.FindResource(EditorResourceKeys.EditorSurfaceBackground)).Color;
	}

	private static ThemePickerItem Item(ThemePickerViewModel picker, string id)
		=> picker.Items.Single(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

	[TestMethod]
	public void ThePage_IsOneListOfEveryTheme_WithThePreviewsBesideIt_AndOwnsNoSetting() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);

		try
		{
			view.Measure(new Size(700, 500));
			view.Arrange(new Rect(0, 0, 700, 500));
			view.UpdateLayout();

			ThemePickerView picker = view.Picker;

			Assert.AreSame(page.Model.Picker, picker.DataContext, "The shared picker shows the theme.");
			Assert.AreEqual(ThemePickerLayout.List, picker.Layout, "A list, not a combo box.");
			Assert.AreSame(view.PreviewTabs, picker.SideContent, "The previews sit beside the list.");
			Assert.AreEqual(themes.Catalog.Entries.Count, page.Model.Picker.Items.Count, "The list has every theme of the catalog.");
			Assert.AreEqual(Visibility.Collapsed, FindDescendants<ComboBox>(picker).Single().Visibility);
			Assert.AreEqual(Visibility.Visible, FindDescendants<ListBox>(picker).Single(static box => box.Name == "ThemesList").Visibility);
			Assert.AreEqual(0, page.OwnedSettingIds.Count, "The page owns no Studio setting.");
			Assert.AreEqual("Theme", page.Title);
		}
		finally
		{
			view.Dispose();
			model.Dispose();
		}
	});

	[TestMethod]
	public void ThePreviews_FollowTheSelectedTheme_BeforeItIsApplied() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			foreach (string id in new[] { BuiltInThemes.Light.Id, BuiltInThemes.Black.Id, "tombide.monokai" })
			{
				pageModel.Picker.SelectedItem = Item(pageModel.Picker, id);

				Assert.AreEqual(SurfaceOf(themes, id), PreviewSurface(view), id);
				Assert.AreSame(themes.GetCodeTheme(Entry(themes, id)), pageModel.PreviewTheme, id);
			}
		}
		finally
		{
			model.Cancel();
			view.Dispose();
			model.Dispose();
			themes.ApplyStored();
		}
	});

	[TestMethod]
	public void Apply_StoresTheThemeOfTheShellOnly() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			Assert.IsFalse(page.HasChanges);

			pageModel.Picker.SelectedItem = Item(pageModel.Picker, "tombide.monokai");

			Assert.IsTrue(page.HasChanges);
			Assert.AreNotEqual("tombide.monokai", themes.StoredId, "Nothing is stored before Apply.");

			Assert.IsTrue(await model.ApplyAsync());

			Assert.AreEqual("tombide.monokai", themes.StoredId, "The theme of the shell is stored.");
			Assert.IsFalse(page.HasChanges);
			Assert.IsFalse(File.Exists(Path.Combine(studio.UserFolder, "settings.json")) && File.ReadAllText(Path.Combine(studio.UserFolder, "settings.json")).Contains("editor.theme", StringComparison.Ordinal), "No Studio setting is written.");
		}
		finally
		{
			model.Dispose();
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void Cancel_ShowsTheStoredThemeAgain() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Dark.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			pageModel.Picker.SelectedItem = Item(pageModel.Picker, BuiltInThemes.Light.Id);

			await WpfTestHost.WaitUntilAsync(() => ThemeManager.Current.Name == BuiltInThemes.Light.Name, "the picker previews the theme");

			model.DiscardDrafts();

			Assert.AreEqual(BuiltInThemes.Dark.Name, ThemeManager.Current.Name, "Cancel shows the stored theme again.");
			Assert.AreEqual(BuiltInThemes.Dark.Id, pageModel.Picker.SelectedItem?.Id);
			Assert.IsFalse(page.HasChanges);
			Assert.AreEqual(BuiltInThemes.Dark.Id, themes.StoredId, "Nothing was stored.");
		}
		finally
		{
			model.Dispose();
			themes.ApplyStored();
		}
	});

	[TestMethod]
	public void Reset_TakesTheThemeToDark() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Light.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox(MessageBoxOutcome.Yes)));

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			model.SelectedPage = model.Pages.Single(static candidate => candidate.Id == "Theme");

			Assert.IsTrue(await model.ResetPageAsync());

			Assert.AreEqual(BuiltInThemes.Dark.Id, themes.StoredId, "The theme is Dark again.");
			Assert.AreEqual(BuiltInThemes.Dark.Name, ThemeManager.Current.Name);
			Assert.IsFalse(page.HasChanges);
		}
		finally
		{
			model.Dispose();
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void TheCodeColours_OfTheTheme_ReachTheOpenEditorsWhenTheThemeIsApplied() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Dark.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		var editors = studio.Services.GetRequiredService<EditorThemeService>();

		try
		{
			await themes.SelectAsync(BuiltInThemes.Light.Id);

			Assert.AreSame(themes.GetCodeTheme(Entry(themes, BuiltInThemes.Light.Id)), editors.CodeTheme);
			Assert.AreEqual(SurfaceOf(themes, BuiltInThemes.Light.Id), ((SolidColorBrush)Application.Current.Resources[EditorResourceKeys.EditorSurfaceBackground]).Color);
		}
		finally
		{
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	private static IEnumerable<T> FindDescendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T descendant in FindDescendants<T>(child))
				yield return descendant;
		}
	}
}
