using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.Editor.Wpf;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages.IrisScript.StringTable;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Languages;

/// <summary>
/// The rows of the string table grid are painted by the editor theme, not by the app theme (review 5, B1): the row stays off the DarkUI row (whose faces and hover fill are opaque app
/// colours) and shows translucent tints for its diagnostics, so the text of the editor theme reads on them under any pairing of a dark or light editor theme with a dark or light app theme.
/// </summary>
[TestClass]
public class StringTableRowTintTests
{
	private static IEnumerable<T> Descendants<T>(DependencyObject root)
		where T : DependencyObject
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);

			if (child is T match)
				yield return match;

			foreach (T inner in Descendants<T>(child))
				yield return inner;
		}
	}

	private static Color Over(Color tint, double opacity, Color surface)
		=> Color.FromRgb(
			(byte)((tint.R * opacity) + (surface.R * (1.0 - opacity))),
			(byte)((tint.G * opacity) + (surface.G * (1.0 - opacity))),
			(byte)((tint.B * opacity) + (surface.B * (1.0 - opacity))));

	private static async Task<StringTableEditorView> OpenViewAsync(StudioHarness studio)
	{
		var documents = studio.Services.GetRequiredService<DocumentSession>();

		_ = await documents.OpenAsync(Path.Combine(studio.ScriptFolder, "English.txt"));
		WpfTestHost.Flush();
		WpfTestHost.Flush();
		studio.View.UpdateLayout();

		return Descendants<StringTableEditorView>(studio.View).First();
	}

	private static Task<StudioHarness> StartAsync()
		=> StudioHarness.StartAsync(seed: static studio =>
		{
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "Script.txt"), "[Language]\r\nFile= 0,English.txt\r\n");
			File.WriteAllText(Path.Combine(studio.ScriptFolder, "English.txt"), "[Strings]\r\nOne\r\nTwo\r\n");
		});

	[TestMethod]
	public void TheRow_IsNotTheDarkUiRow_AndItsDiagnosticTintsAreTranslucent() => WpfTestHost.RunAsync(async () =>
	{
		await using StudioHarness studio = await StartAsync();

		StringTableEditorView view = await OpenViewAsync(studio);
		var rowStyle = (Style)view.FindResource("RowStyle");

		Assert.IsNull(rowStyle.BasedOn, "The row of the grid stays off the DarkUI row: it paints opaque app faces under the text of the editor theme.");

		foreach (TriggerBase trigger in rowStyle.Triggers)
		{
			foreach (Setter setter in ((DataTrigger)trigger).Setters.OfType<Setter>())
			{
				Assert.AreEqual(Control.BackgroundProperty, setter.Property, "A diagnostic trigger of the row sets the background only.");

				var tint = (SolidColorBrush)setter.Value;

				Assert.IsTrue(tint.Opacity < 0.5, "The tint of a diagnostic is translucent.");
			}
		}

		foreach (string key in new[] { "ErrorTint", "WarningTint" })
			Assert.IsTrue(((SolidColorBrush)view.FindResource(key)).Opacity < 0.5, $"{key} is translucent.");
	});

	[TestMethod]
	public void TheTintedRows_ReadUnderTheTextOfAnyEditorTheme_OnADarkAndOnALightAppTheme() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();
		int measured = 0;

		try
		{
			foreach (Theme app in new[] { Theme.Dark, Theme.Light })
			{
				ThemeManager.Apply(app);

				await using StudioHarness studio = await StartAsync();

				StringTableEditorView view = await OpenViewAsync(studio);
				var themes = studio.Services.GetRequiredService<EditorThemeService>();
				var settings = studio.Services.GetRequiredService<ISettings>();
				var resources = Application.Current.Resources;

				// Both pairings are covered: a dark editor theme on a light app and a light editor theme on a dark app, and the matching ones.
				Assert.IsTrue(themes.Catalog.Themes.Any(static theme => theme.Kind == ColorThemeKind.Dark) && themes.Catalog.Themes.Any(static theme => theme.Kind == ColorThemeKind.Light));

				foreach (ScriptTheme theme in themes.Catalog.Themes.Where(static theme => theme.Kind is ColorThemeKind.Dark or ColorThemeKind.Light))
				{
					_ = await settings.SetAsync(StudioSettings.EditorTheme, theme.Id);
					await WpfTestHost.WaitUntilAsync(() => string.Equals(themes.Current?.Id, theme.Id, StringComparison.OrdinalIgnoreCase), "the theme " + theme.Id + " is on");
					WpfTestHost.Flush();

					Color surface = ((SolidColorBrush)resources[EditorResourceKeys.EditorSurfaceBackground]).Color;
					Color text = ((SolidColorBrush)resources[EditorResourceKeys.EditorSurfaceForeground]).Color;

					foreach (string key in new[] { "ErrorTint", "WarningTint" })
					{
						var tint = (SolidColorBrush)view.FindResource(key);
						Color face = Over(tint.Color, tint.Opacity, surface);
						double ratio = ThemeTestKit.ContrastRatio(text, face);

						measured++;

						ContrastReport.Record("StringTableRows", $"{theme.Id}: text on {key}", app.ToString(), $"{text} on {face}", ratio, ContrastReport.BodyText);

						if (ratio < ContrastReport.BodyText)
							failures.Add($"{app} app + {theme.Id} editor: the text {text} on the {key} face {face} is {ratio:0.0}:1.");
					}
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}

		Assert.IsTrue(measured > 0, "Rows were measured.");
		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
