using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.ColorSpaces;
using Nickelony.Toolkit.MessageBox;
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
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Options;
using TombLib.WPF.Theming;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The page "Colour theme" with both lists (R9 slice I3b): the window theme (the shared picker) on top and the code colours below, the previews that follow the effective code
/// colours, and Apply, Cancel and Reset that take both settings together.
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

	private static Color SurfaceOf(AppThemeService themes, string id)
	{
		ArgbColor color = themes.GetEditorColors(themes.Catalog.Find(id)!)!["EditorSurfaceBackground"];

		return Color.FromArgb(color.A, color.R, color.G, color.B);
	}

	private static Color PreviewSurface(ThemeOptionsView view)
	{
		var preview = (ScriptEditorView)((TabItem)view.Previews.Items[0]!).Content;

		return ((SolidColorBrush)preview.Editor.FindResource(EditorResourceKeys.EditorSurfaceBackground)).Color;
	}

	private static ThemePickerItem Item(ThemePickerViewModel picker, string id)
		=> picker.Items.Single(item => string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase));

	[TestMethod]
	public void ThePage_ShowsTheWindowThemePickerAndTheListOfCodeColours_AndTheIssuesBoxOfThePickerHasTheWholeWidth() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);

		try
		{
			view.Measure(new Size(700, 900));
			view.Arrange(new Rect(0, 0, 700, 900));
			view.UpdateLayout();

			ThemePickerView picker = view.WindowThemePicker;
			ThemePickerViewModel windowTheme = page.Model.WindowTheme;

			Assert.AreSame(windowTheme, picker.DataContext, "The shared picker shows the window theme.");
			Assert.AreEqual(themes.Catalog.Entries.Count, windowTheme.Items.Count, "The picker lists every theme of the catalog.");
			Assert.IsTrue(page.Model.Entries.Count > 4, "The list of code colours has the bundled themes.");
			Assert.AreEqual(string.Empty, page.Model.Entries[0].Id, "The automatic line comes first.");
			Assert.AreEqual("Same as the window theme", page.Model.Entries[0].Label);

			// The picker spans the page: its problems box is as wide as the page, not as wide as a column.
			Assert.IsTrue(picker.ActualWidth > 600.0, $"The picker is {picker.ActualWidth} wide on a page of 700.");
		}
		finally
		{
			view.Dispose();
			model.Dispose();
		}
	});

	[TestMethod]
	public void ThePreviews_FollowTheEffectiveCodeColours_TheWindowThemeOfThePickerOrTheChosenTheme() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			Assert.AreEqual(string.Empty, pageModel.SelectedId);

			// The automatic line takes the code colours of the window theme that the picker selects, before the picker has shown it.
			pageModel.WindowTheme.SelectedItem = Item(pageModel.WindowTheme, BuiltInThemes.Light.Id);

			Assert.AreEqual(SurfaceOf(themes, BuiltInThemes.Light.Id), PreviewSurface(view));

			pageModel.WindowTheme.SelectedItem = Item(pageModel.WindowTheme, BuiltInThemes.Black.Id);

			Assert.AreEqual(SurfaceOf(themes, BuiltInThemes.Black.Id), PreviewSurface(view));

			// A chosen code colour theme wins over the window theme.
			pageModel.SelectedEntry = pageModel.Entries.Single(static entry => entry.Id == "tombide.monokai");

			Assert.AreEqual(SurfaceOf(themes, "tombide.monokai"), PreviewSurface(view));
			Assert.AreSame(themes.GetCodeTheme(themes.Catalog.Find("tombide.monokai")!), pageModel.PreviewTheme);

			pageModel.WindowTheme.SelectedItem = Item(pageModel.WindowTheme, BuiltInThemes.Light.Id);

			Assert.AreEqual(SurfaceOf(themes, "tombide.monokai"), PreviewSurface(view), "The chosen colours stay when the window theme moves.");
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
	public void Apply_WritesTheWindowThemeAndTheCodeColours_AndEitherAloneIsAChange() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			ThemePageViewModel pageModel = page.Model;
			var settings = studio.Services.GetRequiredService<ISettings>();

			Assert.IsFalse(page.HasChanges);

			pageModel.WindowTheme.SelectedItem = Item(pageModel.WindowTheme, BuiltInThemes.Light.Id);

			Assert.IsTrue(page.HasChanges, "A window theme alone is a change.");
			Assert.IsFalse(pageModel.HasCodeColourChanges);

			pageModel.SelectedEntry = pageModel.Entries.Single(static entry => entry.Id == "tombide.monokai");

			Assert.IsTrue(pageModel.HasCodeColourChanges);
			Assert.AreNotEqual(BuiltInThemes.Light.Id, themes.StoredId, "Nothing is stored before Apply.");

			Assert.IsTrue(await model.ApplyAsync());

			Assert.AreEqual(BuiltInThemes.Light.Id, themes.StoredId, "The window theme is stored.");
			Assert.AreEqual("tombide.monokai", settings.Get(StudioSettings.EditorTheme), "The code colours are stored.");
			Assert.IsFalse(page.HasChanges);

			// The code colours alone.
			pageModel.SelectedEntry = pageModel.Entries[0];

			Assert.IsTrue(page.HasChanges);
			Assert.IsTrue(await model.ApplyAsync());
			Assert.AreEqual(string.Empty, settings.Get(StudioSettings.EditorTheme));
			Assert.AreEqual(BuiltInThemes.Light.Id, themes.StoredId, "The window theme was not touched.");
		}
		finally
		{
			model.Dispose();
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void Cancel_ShowsTheStoredWindowThemeAgain_AndPutsTheCodeColoursBack() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Dark.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			pageModel.WindowTheme.SelectedItem = Item(pageModel.WindowTheme, BuiltInThemes.Light.Id);
			pageModel.SelectedEntry = pageModel.Entries.Single(static entry => entry.Id == "tombide.monokai");

			await WpfTestHost.WaitUntilAsync(() => ThemeManager.Current.Name == BuiltInThemes.Light.Name, "the picker previews the window theme");

			model.DiscardDrafts();

			Assert.AreEqual(BuiltInThemes.Dark.Name, ThemeManager.Current.Name, "Cancel shows the stored window theme again.");
			Assert.AreEqual(string.Empty, pageModel.SelectedId, "The code colours are the stored ones again.");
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
	public void Reset_TakesTheWindowThemeAndTheCodeColoursToTheirDefaults() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Light.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox(MessageBoxOutcome.Yes)));

		var settings = studio.Services.GetRequiredService<ISettings>();

		_ = await settings.SetAsync(StudioSettings.EditorTheme, "tombide.monokai");

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			model.SelectedPage = model.Pages.Single(static candidate => candidate.Id == "Theme");

			Assert.IsTrue(await model.ResetPageAsync());

			Assert.AreEqual(BuiltInThemes.Dark.Id, themes.StoredId, "The window theme is Dark again.");
			Assert.AreEqual(BuiltInThemes.Dark.Name, ThemeManager.Current.Name);
			Assert.AreEqual(StudioSettings.EditorTheme.DefaultValue, settings.Get(StudioSettings.EditorTheme), "The code colours follow the window theme again.");
			Assert.AreEqual(string.Empty, page.Model.SelectedId);
			Assert.IsFalse(page.HasChanges);
		}
		finally
		{
			model.Dispose();
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void TheCodeColours_OfTheWindowTheme_ReachTheOpenEditorsWhenTheThemeIsApplied() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Dark.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		var editors = studio.Services.GetRequiredService<EditorThemeService>();

		try
		{
			await themes.SelectAsync(BuiltInThemes.Light.Id);

			Assert.AreSame(themes.GetCodeTheme(themes.Catalog.Find(BuiltInThemes.Light.Id)!), editors.CodeTheme);
			Assert.AreEqual(SurfaceOf(themes, BuiltInThemes.Light.Id), ((SolidColorBrush)Application.Current.Resources[EditorResourceKeys.EditorSurfaceBackground]).Color);
		}
		finally
		{
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});
}
