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
/// the other would leave dark text on a dark tooltip (finding M1 of preview.69, fixed by the library in preview.70, which aliases the Markdown keys of the completion tooltip to its own).
/// </summary>
[TestClass]
public class TextContrastTests
{
	private const double Required = 4.5;

	// Links and secondary text are dimmer on purpose, so they are held to 3:1 (the large-text and graphics level of WCAG), body text and inline code to 4.5:1.
	private const double Secondary = 3.0;

	// The colours of two bundled upstream themes that are below that on every surface, kept as the authors made them: the orange link of Ayu Light on its white, and the
	// comment grey of Tokyo Night (#515670 on #16161E, the colour of its comments) as muted text.
	private static readonly HashSet<string> s_faithful = ["ayu-light|hover link", "ayu-light|completion link", "tokyo-night|hover muted text", "tokyo-night|completion muted text"];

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

					(string Pair, object Text, object Surface, double Needed)[] pairs =
					[
						("hover text", MarkdownResourceKeys.MarkdownRendererForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, Required),
						("hover link", MarkdownResourceKeys.MarkdownRendererLinkForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, Secondary),
						("hover muted text", MarkdownResourceKeys.MarkdownRendererMutedForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, Secondary),
						("hover inline code", MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.MarkdownRendererCodeBackground, Required),
						("completion text", LanguageFeaturesResourceKeys.CompletionPresenterTooltipForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, Required),
						("completion link", LanguageFeaturesResourceKeys.CompletionPresenterTooltipLinkForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, Secondary),
						("completion muted text", LanguageFeaturesResourceKeys.CompletionPresenterTooltipMutedForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, Secondary),
						("completion inline code", LanguageFeaturesResourceKeys.CompletionPresenterTooltipForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipCodeBackground, Required)
					];

					foreach ((string pair, object text, object surface, double needed) in pairs)
					{
						Color back = ((SolidColorBrush)resources[surface]).Color;
						Color front = ((SolidColorBrush)resources[text]).Color;
						double ratio = ThemeTestKit.ContrastRatio(front, back);

						measured++;

						if (ratio < needed && !s_faithful.Contains($"{theme.Id}|{pair}"))
							failures.Add($"{palette} + {theme.Id}: the {pair} is {ratio:0.00}:1 ({front} on {back})");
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
