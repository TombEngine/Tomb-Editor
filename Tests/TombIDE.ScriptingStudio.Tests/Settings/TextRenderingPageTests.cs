using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.MessageBox;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.StatusBar;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.Options;

namespace TombIDE.ScriptingStudio.Tests.Settings;

/// <summary>
/// The choice "Text rendering" on the page "Theme" (owner round 6, F82), beside the theme: Aliased, Smooth, or Smooth in the script editor. It acts on the theme root (the window and
/// everything that inherits from it) and on the code editor, which has its own keys; it is enabled only while the Classic theme is on screen, shows at once, and is stored by Apply.
/// </summary>
[TestClass]
public class TextRenderingPageTests
{
	private static async Task<(OptionsViewModel Model, ThemeOptionsPage Page)> CreateAsync(StudioHarness studio)
	{
		WorkbenchKeyBindings keys = await studio.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync();
		OptionsViewModel model = studio.Services.GetRequiredService<OptionsService>().CreateModel(keys);

		return (model, model.AllPages.Select(static page => page.Custom).OfType<ThemeOptionsPage>().Single());
	}

	private static ScriptEditorView PreviewEditor(ThemeOptionsView view)
		=> view.PreviewTabs.Items[0] is TabItem { Content: ScriptEditorView preview } ? preview : throw new AssertFailedException("The first preview tab holds an editor.");

	// The page in a window of the DarkUI style, as the Options window shows it, with a plain text block beside it for the text of the window.
	private static Window Show(ThemeOptionsView view, TextBlock plain)
	{
		var window = new Window
		{
			Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
			Content = new StackPanel { Children = { plain, view } },
			Width = 960,
			Height = 640,
			WindowStartupLocation = WindowStartupLocation.Manual,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		window.Show();
		window.UpdateLayout();
		WpfTestHost.Flush();

		return window;
	}

	private static void SelectChoice(ThemePageViewModel pageModel, TextRenderingChoice choice)
		=> pageModel.SelectedTextRendering = pageModel.TextRenderingOptions.Single(option => option.Choice == choice);

	private static void AssertModes(DependencyObject element, TextRenderingMode rendering, TextFormattingMode formatting, string what)
	{
		Assert.AreEqual(rendering, TextOptions.GetTextRenderingMode(element), what + ": the rendering mode.");
		Assert.AreEqual(formatting, TextOptions.GetTextFormattingMode(element), what + ": the formatting mode.");
	}

	private static int CountColors(BitmapSource bitmap)
	{
		var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];

		bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);

		var colors = new HashSet<int>();

		for (int i = 0; i < pixels.Length; i += 4)
			_ = colors.Add(pixels[i] | (pixels[i + 1] << 8) | (pixels[i + 2] << 16));

		return colors.Count;
	}

	[TestMethod]
	public void EachChoice_SetsTheModesOnTheWindow_APlainTextBlock_AndTheCodeEditorText_AtOnce() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		themes.Preview(BuiltInThemes.Classic.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);
		var plain = new TextBlock { Text = "Plain text of the window" };
		Window window = Show(view, plain);

		try
		{
			ThemePageViewModel pageModel = page.Model;
			ScriptEditorView editor = PreviewEditor(view);
			var textView = editor.Editor.TextArea.TextView;

			// The choice, then what the window, a plain text block and the text of the code editor draw with, in the same turn: nothing waits for a restart.
			(TextRenderingChoice Choice, TextRenderingMode WindowRendering, TextFormattingMode WindowFormatting, TextRenderingMode EditorRendering, TextFormattingMode EditorFormatting)[] expected =
			[
				(TextRenderingChoice.Smooth, TextRenderingMode.Auto, TextFormattingMode.Ideal, TextRenderingMode.Auto, TextFormattingMode.Ideal),
				(TextRenderingChoice.SmoothInScriptEditor, TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal),
				(TextRenderingChoice.Aliased, TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Aliased, TextFormattingMode.Display),
				(TextRenderingChoice.SmoothInScriptEditor, TextRenderingMode.Aliased, TextFormattingMode.Display, TextRenderingMode.Auto, TextFormattingMode.Ideal)
			];

			foreach (var row in expected)
			{
				SelectChoice(pageModel, row.Choice);
				window.UpdateLayout();

				AssertModes(window, row.WindowRendering, row.WindowFormatting, row.Choice + " window");
				AssertModes(plain, row.WindowRendering, row.WindowFormatting, row.Choice + " plain TextBlock");
				AssertModes(textView, row.EditorRendering, row.EditorFormatting, row.Choice + " code editor text");

				// The parts of the editor view that are not code keep the rendering of the window, whatever the code is drawn with.
				AssertModes(editor.Breadcrumbs, row.WindowRendering, row.WindowFormatting, row.Choice + " breadcrumbs");
				AssertModes(editor.FindBar, row.WindowRendering, row.WindowFormatting, row.Choice + " find bar");
				AssertModes(editor.Overview, row.WindowRendering, row.WindowFormatting, row.Choice + " overview ruler");
			}
		}
		finally
		{
			window.Close();
			view.Dispose();
			model.Dispose();
			themes.ApplyStored();
			themes.RevertTextRendering();
		}
	});

	[TestMethod]
	public void TheCodeEditorText_IsDrawnAliasedOrSmooth_AsTheChoiceSays() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		themes.Preview(BuiltInThemes.Classic.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);
		Window window = Show(view, new TextBlock());

		try
		{
			ScriptEditorView editor = PreviewEditor(view);
			var counts = new Dictionary<TextRenderingChoice, int>();

			foreach (TextRenderingChoice choice in Enum.GetValues<TextRenderingChoice>())
			{
				SelectChoice(page.Model, choice);
				window.UpdateLayout();
				WpfTestHost.Flush();

				counts[choice] = CountColors(ThemeTestKit.Render(editor, 420, 220, "text-rendering-editor-" + choice));
			}

			// Aliased glyph pixels are the ink of a token or the background; smooth ones have every step in between, so they have far more colors (compared with each other, not with a fixed count).
			int aliased = counts[TextRenderingChoice.Aliased];

			Assert.IsTrue(aliased < counts[TextRenderingChoice.Smooth] / 2, "Smooth code text has many more colors than aliased: " + counts[TextRenderingChoice.Smooth] + " against " + aliased);
			Assert.IsTrue(aliased < counts[TextRenderingChoice.SmoothInScriptEditor] / 2, "The code is smooth in the script editor choice: " + counts[TextRenderingChoice.SmoothInScriptEditor] + " against " + aliased);
		}
		finally
		{
			window.Close();
			view.Dispose();
			model.Dispose();
			themes.ApplyStored();
			themes.RevertTextRendering();
		}
	});

	[TestMethod]
	public void TheChoice_IsEnabledOnlyOnClassic_StaysOnThePageForTheOtherThemes_AndSaysWhatItAppliesTo() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Classic.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);
		Window window = Show(view, new TextBlock());

		try
		{
			ThemePageViewModel pageModel = page.Model;
			var combo = (ComboBox)LogicalTreeHelper.FindLogicalNode(view, "TextRenderingCombo");
			var values = (TextBlock)LogicalTreeHelper.FindLogicalNode(view, "TextRenderingValues");
			var classicOnly = (TextBlock)LogicalTreeHelper.FindLogicalNode(view, "TextRenderingClassicOnly");

			Assert.IsTrue(pageModel.HasTextRendering);
			Assert.IsTrue(pageModel.IsTextRenderingEnabled, "Classic is on screen.");
			Assert.IsTrue(combo.IsEnabled);
			Assert.AreEqual(Visibility.Visible, values.Visibility);
			Assert.AreEqual(Visibility.Hidden, classicOnly.Visibility, "Hidden, not collapsed, so the page keeps its height.");
			Assert.AreEqual(3, combo.Items.Count);
			CollectionAssert.AreEqual(new[] { "Aliased", "Smooth", "Smooth in the script editor" }, pageModel.TextRenderingOptions.Select(static option => option.Label).ToArray());

			// Classic draws Tahoma in Display mode and the other themes the system font, so the lines are a pixel or two taller on the others: the page keeps its structure, and
			// the three themes that draw alike keep it to the pixel.
			double classicPickerTop = view.Picker.TranslatePoint(new Point(0, 0), view).Y;
			double? pickerTop = null;
			double? comboTop = null;

			foreach (string id in new[] { BuiltInThemes.Dark.Id, BuiltInThemes.Light.Id, BuiltInThemes.Black.Id })
			{
				themes.Preview(id);
				window.UpdateLayout();
				WpfTestHost.Flush();

				Assert.IsFalse(pageModel.IsTextRenderingEnabled, id);
				Assert.IsFalse(combo.IsEnabled, id + ": disabled.");
				Assert.AreEqual(Visibility.Visible, combo.Visibility, id + ": not hidden.");
				Assert.AreEqual(Visibility.Hidden, values.Visibility, id);
				Assert.AreEqual(Visibility.Visible, classicOnly.Visibility, id + ": the sentence says what it applies to.");
				StringAssert.Contains(classicOnly.Text, "Classic");

				pickerTop ??= view.Picker.TranslatePoint(new Point(0, 0), view).Y;
				comboTop ??= combo.TranslatePoint(new Point(0, 0), view).Y;

				Assert.AreEqual(comboTop.Value, combo.TranslatePoint(new Point(0, 0), view).Y, 0.5, id + ": the choice does not move.");
				Assert.AreEqual(pickerTop.Value, view.Picker.TranslatePoint(new Point(0, 0), view).Y, 0.5, id + ": the page does not jump.");
			}

			Assert.IsNotNull(pickerTop);
			Assert.AreEqual(classicPickerTop, pickerTop.Value, 6.0, "Classic and the others differ by the height of the font only.");

			themes.Preview(BuiltInThemes.Classic.Id);
			window.UpdateLayout();

			Assert.IsTrue(combo.IsEnabled, "Classic enables it again.");
			Assert.AreEqual(classicPickerTop, view.Picker.TranslatePoint(new Point(0, 0), view).Y, 0.5);
		}
		finally
		{
			window.Close();
			view.Dispose();
			model.Dispose();
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void ApplyStoresTheChoice_CancelAndResetTakeItBack_AndTheNextPageStartsOnIt() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Classic.Id);
		await themes.StoreTextRenderingAsync(TextRenderingChoice.Aliased);

		await using StudioHarness studio = await StudioHarness.StartAsync(configure: services => services.AddSingleton<IMessageBoxService>(new ScriptedMessageBox(MessageBoxOutcome.Yes)));

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			Assert.IsFalse(page.HasChanges);
			Assert.AreEqual(TextRenderingChoice.Aliased, pageModel.SelectedTextRendering.Choice);

			// A draft: shown at once, stored by nothing yet.
			SelectChoice(pageModel, TextRenderingChoice.Smooth);

			Assert.IsTrue(page.HasChanges);
			Assert.AreEqual(TextRenderingChoice.Smooth, themes.TextRendering, "Shown at once.");
			Assert.AreEqual(TextRenderingChoice.Aliased, themes.StoredTextRendering, "Not stored before Apply.");

			// Cancel shows the stored choice again.
			model.DiscardDrafts();

			Assert.AreEqual(TextRenderingChoice.Aliased, themes.TextRendering);
			Assert.AreEqual(TextRenderingChoice.Aliased, pageModel.SelectedTextRendering.Choice);
			Assert.IsFalse(page.HasChanges);
			Assert.AreEqual(TextRenderingMode.Aliased, Application.Current.FindResource(TextRenderingKeys.EditorRenderingMode));

			// Apply stores it.
			SelectChoice(pageModel, TextRenderingChoice.SmoothInScriptEditor);

			Assert.IsTrue(await model.ApplyAsync());

			Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, themes.StoredTextRendering);
			Assert.IsFalse(page.HasChanges);
			Assert.AreEqual(TextRenderingMode.Auto, Application.Current.FindResource(TextRenderingKeys.EditorRenderingMode));
			Assert.AreEqual(TextRenderingMode.Aliased, Application.Current.FindResource(ThemeDictionaryBuilder.TextRenderingModeKey));

			// A page of the next Options window starts on the stored choice.
			model.Dispose();
			(model, page) = await CreateAsync(studio);

			Assert.AreEqual(TextRenderingChoice.SmoothInScriptEditor, page.Model.SelectedTextRendering.Choice);
			Assert.IsFalse(page.HasChanges);

			// Reset to defaults takes it to Aliased and stores that.
			model.SelectedPage = model.Pages.Single(static candidate => candidate.Id == "Theme");

			Assert.IsTrue(await model.ResetPageAsync());

			Assert.AreEqual(TextRenderingChoice.Aliased, themes.StoredTextRendering);
			Assert.AreEqual(TextRenderingChoice.Aliased, page.Model.SelectedTextRendering.Choice);
		}
		finally
		{
			model.Dispose();
			await themes.StoreTextRenderingAsync(TextRenderingChoice.Aliased);
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	[TestMethod]
	public void TheArgumentHintOfTheStatusBar_FollowsTheTextOfTheWindow_UnderEveryChoice() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		themes.Preview(BuiltInThemes.Classic.Id);

		var hint = new ArgumentHintBox();
		var window = new Window
		{
			Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
			Content = hint,
			Width = 400,
			Height = 120,
			Left = -10000,
			Top = -10000,
			ShowInTaskbar = false,
			ShowActivated = false
		};

		try
		{
			window.Show();
			window.UpdateLayout();

			var text = (TextBlock)hint.Child;

			foreach (TextRenderingChoice choice in Enum.GetValues<TextRenderingChoice>())
			{
				themes.PreviewTextRendering(choice);
				WpfTestHost.Flush();

				// The hint measures the text with the mode that the text is drawn in, which is the mode of the window: the editor keys do not reach the status bar.
				Assert.AreEqual(TextOptions.GetTextFormattingMode(window), TextOptions.GetTextFormattingMode(text), choice.ToString());
				Assert.AreEqual(choice == TextRenderingChoice.Smooth ? TextFormattingMode.Ideal : TextFormattingMode.Display, TextOptions.GetTextFormattingMode(text), choice.ToString());
			}
		}
		finally
		{
			window.Close();
			themes.RevertTextRendering();
			themes.ApplyStored();

			await Task.CompletedTask;
		}
	});

	[TestMethod]
	public void AFailedThemeCommit_StoresNoTextRendering_KeepsTheDraft_AndTheNextApplyStoresBoth() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		await themes.SelectAsync(BuiltInThemes.Classic.Id);
		await themes.StoreTextRenderingAsync(TextRenderingChoice.Aliased);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		try
		{
			ThemePageViewModel pageModel = page.Model;

			pageModel.Picker.SelectedItem = pageModel.Picker.Items.Single(static item => item.Id == BuiltInThemes.Light.Id);
			SelectChoice(pageModel, TextRenderingChoice.Smooth);

			// The store of the theme refuses: the page says why, and nothing of the page is stored, the text rendering included.
			WpfTestHost.ThemeStore.FailWith = new IOException("The settings file is locked.");

			string? error = await page.ApplyAsync(CancellationToken.None);

			Assert.AreEqual("The settings file is locked.", error);
			Assert.AreEqual(TextRenderingChoice.Aliased, themes.StoredTextRendering, "A failed theme commit leaves no half apply.");
			Assert.IsTrue(page.HasChanges, "The draft stays on the page.");

			WpfTestHost.ThemeStore.FailWith = null;

			Assert.IsNull(await page.ApplyAsync(CancellationToken.None));
			Assert.AreEqual(TextRenderingChoice.Smooth, themes.StoredTextRendering);
			Assert.IsFalse(page.HasChanges);
		}
		finally
		{
			WpfTestHost.ThemeStore.FailWith = null;
			model.Dispose();
			await themes.StoreTextRenderingAsync(TextRenderingChoice.Aliased);
			await themes.SelectAsync(BuiltInThemes.Dark.Id);
		}
	});

	// The page as the Options window shows it on Classic, once for each choice, for a person to look at (the folder is ThemeTestKit.RenderFolder). The code of the previews carries
	// the difference: aliased in the first picture, smooth in the second, smooth in the code only in the third.
	[TestMethod]
	public void ThePage_RendersOnClassic_ForEveryChoice() => WpfTestHost.RunAsync(async () =>
	{
		AppThemeService themes = WpfTestHost.Themes;

		themes.Preview(BuiltInThemes.Classic.Id);

		await using StudioHarness studio = await StudioHarness.StartAsync();

		(OptionsViewModel model, ThemeOptionsPage page) = await CreateAsync(studio);

		var view = (ThemeOptionsView)page.CreateContent(model);
		Window window = Show(view, new TextBlock { Text = "Options - Theme", Margin = new Thickness(8) });

		try
		{
			foreach (TextRenderingChoice choice in Enum.GetValues<TextRenderingChoice>())
			{
				SelectChoice(page.Model, choice);
				window.UpdateLayout();
				WpfTestHost.Flush();

				BitmapSource picture = ThemeTestKit.Render((FrameworkElement)window.Content, 940, 560, "classic-text-rendering-" + choice);

				Assert.IsTrue(CountColors(picture) > 10);
			}
		}
		finally
		{
			window.Close();
			view.Dispose();
			model.Dispose();
			themes.ApplyStored();
			themes.RevertTextRendering();
		}
	});
}
