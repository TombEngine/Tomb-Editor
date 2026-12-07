using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Options;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The previews of the page "Theme" show the colors of the selected theme, the background of the editor included, before the theme is applied.
/// </summary>
[TestClass]
public class ThemePreviewTests
{
	// The colour that a theme gives a key, as the editor of the application would see it.
	private static Color ColorOf(AppThemeService themes, ThemeCatalogEntry theme, object key)
	{
		var resources = new ResourceDictionary();

		using IDisposable lease = EditorThemeColorApplier.Apply(resources, themes.GetEditorColors(theme)!);

		return ((SolidColorBrush)resources[key]).Color;
	}

	private static Color PreviewColorOf(ThemeOptionsView view, object key)
	{
		var preview = (ScriptEditorView)((TabItem)view.PreviewTabs.Items[0]!).Content;

		return ((SolidColorBrush)preview.Editor.FindResource(key)).Color;
	}

	[TestMethod]
	public void ChoosingATheme_ChangesTheBackgroundOfThePreviews_NotOnlyTheColoursOfTheText() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		OptionsViewModel model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);
		var themes = studio.Services.GetRequiredService<AppThemeService>();
		ThemeOptionsPage page = model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single();

		ThemeCatalogEntry dark = themes.Catalog.Find("tombide.vs15")!;
		ThemeCatalogEntry light = themes.Catalog.Find("vscode.light-modern")!;
		object key = EditorResourceKeys.EditorSurfaceBackground;

		Assert.AreNotEqual(ColorOf(themes, dark, key), ColorOf(themes, light, key), "The two themes differ in the background.");

		var view = (ThemeOptionsView)page.CreateContent(model);

		try
		{
			foreach (ThemeCatalogEntry theme in new[] { dark, light, dark })
			{
				page.Model.Picker.SelectedItem = page.Model.Picker.Items.Single(item => string.Equals(item.Id, theme.Id, StringComparison.OrdinalIgnoreCase));

				Assert.AreEqual(ColorOf(themes, theme, key), PreviewColorOf(view, key), "The preview shows the background of " + theme.Id + ".");
			}

			// The editors of the application keep the colours of the window theme that is applied: the preview is a draft.
			Assert.AreEqual(ColorOf(themes, themes.Current, key), ((SolidColorBrush)Application.Current.Resources[key]).Color);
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
	public void EveryPreview_ShowsAnUnmodifiedFile_WithNoChangedLines() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StudioHarness.StartAsync();

		var factory = studio.Services.GetRequiredService<EditorPreviewFactory>();

		Assert.IsTrue(factory.Languages.Count > 0);

		foreach (var language in factory.Languages)
		{
			using ScriptEditorView preview = factory.Create(language, new ScriptEditorSettings(), theme: null);

			Assert.IsTrue(preview.Editor.Document.LineCount > 1, language.Id.Value + " shows its sample.");
			Assert.AreEqual(0, preview.ChangedLines.Count, language.Id.Value + " preview marks no line as changed.");
		}
	});
}
