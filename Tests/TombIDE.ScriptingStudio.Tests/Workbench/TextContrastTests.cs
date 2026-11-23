using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using System.Windows;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The documentation text that a popup shows (the hover, and the Markdown of a completion tooltip) is held to 4.5:1 on its own surface, for every bundled editor theme
/// on every palette, as the studio applies them. The completion tooltip draws Markdown whose text key belongs to the hover, so a theme that colours one surface and not
/// the other would leave dark text on a dark tooltip (finding M1 of preview.69; PalettePopupColors keeps the pair on the palette until preview.70).
/// </summary>
[TestClass]
public class TextContrastTests
{
	private const double Required = 4.5;

	[TestMethod]
	public void ThePopupDocumentationReadsAtFourPointFiveToOne_ForEveryBundledEditorThemeOnEveryPalette() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();
		int measured = 0;

		try
		{
			foreach (Theme palette in ThemeTestKit.Themes)
			{
				ThemeManager.Apply(palette);

				await using StudioHarness studio = await StudioHarness.StartAsync();

				var themes = studio.Services.GetRequiredService<EditorThemeService>();
				var settings = studio.Services.GetRequiredService<ISettings>();
				var resources = Application.Current.Resources;

				foreach (ScriptTheme theme in themes.Catalog.Themes)
				{
					_ = await settings.SetAsync(StudioSettings.EditorTheme, theme.Id);
					await WpfTestHost.WaitUntilAsync(() => string.Equals(themes.Current?.Id, theme.Id, StringComparison.OrdinalIgnoreCase), "the theme " + theme.Id + " is on");

					(string Pair, object Surface)[] pairs =
					[
						("hover", LanguageFeaturesResourceKeys.FeaturePopupChromeBackground),
						("completion tooltip", LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground)
					];

					foreach ((string pair, object surface) in pairs)
					{
						Color back = ((SolidColorBrush)resources[surface]).Color;
						Color front = ((SolidColorBrush)resources[MarkdownResourceKeys.MarkdownRendererForeground]).Color;
						double ratio = ThemeTestKit.ContrastRatio(front, back);

						measured++;

						if (ratio < Required)
							failures.Add($"{palette} + {theme.Id}: the Markdown text on the {pair} is {ratio:0.00}:1 ({front} on {back})");
					}
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}

		Assert.IsTrue(measured >= 2 * 4 * 7, "Every bundled theme on every palette was measured.");
		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
