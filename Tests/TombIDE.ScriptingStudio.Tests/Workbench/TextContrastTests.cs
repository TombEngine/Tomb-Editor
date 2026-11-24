using DarkUI.WPF;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using System.Windows;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The documentation text that a popup shows (the hover, and the Markdown of a completion tooltip) is measured against 4.5:1 on its own surface (the report, decision O3), for every bundled editor theme
/// on every palette, as the studio applies them. The completion tooltip draws Markdown whose text key belongs to the hover, so a theme that colours one surface and not
/// the other would leave dark text on a dark tooltip (finding M1 of preview.69, fixed by the library in preview.70, which aliases the Markdown keys of the completion tooltip to its own).
/// </summary>
[TestClass]
public class TextContrastTests
{
	[TestMethod]
	public void ThePopupDocumentation_IsMeasuredAgainstFourPointFiveToOne_ForEveryBundledEditorThemeOnEveryPalette() => WpfTestHost.RunAsync(async () =>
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

					(string Pair, object Text, object Surface, double Needed)[] pairs =
					[
						("hover text", MarkdownResourceKeys.MarkdownRendererForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, ContrastReport.BodyText),
						("hover link", MarkdownResourceKeys.MarkdownRendererLinkForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, ContrastReport.Secondary),
						("hover muted text", MarkdownResourceKeys.MarkdownRendererMutedForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, ContrastReport.Secondary),
						("hover inline code", MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.MarkdownRendererCodeBackground, ContrastReport.BodyText),
						("completion text", LanguageFeaturesResourceKeys.CompletionPresenterTooltipForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, ContrastReport.BodyText),
						("completion link", LanguageFeaturesResourceKeys.CompletionPresenterTooltipLinkForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, ContrastReport.Secondary),
						("completion muted text", LanguageFeaturesResourceKeys.CompletionPresenterTooltipMutedForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, ContrastReport.Secondary),
						("completion inline code", LanguageFeaturesResourceKeys.CompletionPresenterTooltipForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipCodeBackground, ContrastReport.BodyText)
					];

					foreach ((string pair, object text, object surface, double needed) in pairs)
					{
						Color back = ((SolidColorBrush)resources[surface]).Color;
						Color front = ((SolidColorBrush)resources[text]).Color;
						double ratio = ThemeTestKit.ContrastRatio(front, back);

						measured++;

						// How well it reads is guidance and goes to the report, with the colours of the bundled upstream themes as their authors made them. A text that has the
						// colour of its own surface is a key that is not mapped (finding M1), and that stays a failure: it is a defect, whatever the colours are.
						ContrastReport.Record("PopupDocumentation", $"{theme.Id}: {pair}", palette.ToString(), $"{front} on {back}", ratio, needed);

						if (front == back)
							failures.Add($"{palette} + {theme.Id}: the {pair} has the colour of its surface ({front}): a key that is not mapped.");
					}
				}
			}
		}
		finally
		{
			ThemeManager.Apply(Theme.Dark);
		}

		Assert.IsTrue(measured >= 8 * 4 * 7, "Every bundled theme on every palette was measured.");
		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
