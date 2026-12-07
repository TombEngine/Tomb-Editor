using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using System.Windows;
using System.Windows.Media;
using TestSupport;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Settings;
using TombIDE.ScriptingStudio.Tests.Infrastructure;
using TombLib.Theming.Wpf;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Tests.Workbench;

/// <summary>
/// The documentation text that a popup shows (the hover, and the Markdown of a completion tooltip) is measured against 4.5:1 on its own surface (the report, decision O3), for every theme of the
/// catalog, as the studio applies them. The completion tooltip draws Markdown whose text key belongs to the hover, so a theme that colours one surface and not
/// the other would leave dark text on a dark tooltip (finding M1 of preview.69, fixed by the library in preview.70, which aliases the Markdown keys of the completion tooltip to its own).
/// </summary>
[TestClass]
public class TextContrastTests
{
	[TestMethod]
	public void ThePopupDocumentation_IsMeasuredAgainstFourPointFiveToOne_ForEveryTheme() => WpfTestHost.RunAsync(async () =>
	{
		var failures = new List<string>();
		var surfaces = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
		int measured = 0;
		AppThemeService themes = WpfTestHost.Themes;

		try
		{
			await using StudioHarness studio = await StudioHarness.StartAsync();

			var resources = Application.Current.Resources;

			// One theme colors the window, the editors and the code (F43): each theme of the catalog is measured as the whole theme.
			foreach (ThemeCatalogEntry theme in themes.Catalog.Entries)
			{
				await studio.ShowThemeAsync(theme.Id);

				surfaces[theme.Id] = ((SolidColorBrush)resources[LanguageFeaturesResourceKeys.FeaturePopupChromeBackground]).Color;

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
					ContrastReport.Record("PopupDocumentation", $"{theme.Id}: {pair}", theme.Kind.ToString(), $"{front} on {back}", ratio, needed);

					if (front == back)
						failures.Add($"{theme.Id}: the {pair} has the colour of its surface ({front}): a key that is not mapped.");
				}
			}
		}
		finally
		{
			themes.ApplyStored();
		}

		// The five DarkUI themes, the seven TombIDE themes and the six VS Code themes at least; a catalog that lost its bundled themes would pass the loop above.
		Assert.IsTrue(themes.Catalog.Entries.Count >= 18, $"The catalog has the bundled themes ({themes.Catalog.Entries.Count} entries).");
		Assert.AreEqual(8 * themes.Catalog.Entries.Count, measured, "Every theme of the catalog was measured.");
		Assert.AreNotEqual(surfaces[BuiltInThemes.Dark.Id], surfaces[BuiltInThemes.Light.Id], "Each theme was shown: Dark and Light do not share the popup surface.");
		Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
	});
}
