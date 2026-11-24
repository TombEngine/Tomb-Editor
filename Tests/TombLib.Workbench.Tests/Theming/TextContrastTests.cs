using System.IO;
using System.Windows;
using System.Windows.Media;
using AvalonDock.Themes.VS2013.Themes;
using DarkUI.WPF;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using TestSupport;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The text that a person reads most (body text, the documentation of a hover, the text of a tab) is measured against 4.5:1, the WCAG level for normal text, on
/// every palette. The ratio is guidance and goes to the contrast report (decision O3); the measured table is written to the temp folder too, for the
/// record of the visual pass.
/// </summary>
[TestClass]
public class TextContrastTests
{
    private static readonly (string Name, object Foreground, object Background, object? Backdrop)[] s_pairs =
    [
        ("Body text", "Brush_Text", "Brush_Background", null),
        ("Body text on the low panel", "Brush_Text", "Brush_Background_Low", null),
        ("Hover documentation", MarkdownResourceKeys.MarkdownRendererForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null),
        ("Hover code block", MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.MarkdownRendererCodeBackground, null),
        ("Hover link", MarkdownResourceKeys.MarkdownRendererLinkForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null),
        ("Tool tab, selected", ResourceKeys.ToolWindowTabSelectedActiveText, ResourceKeys.ToolWindowTabSelectedActiveBackground, null),
        ("Tool tab, not selected", ResourceKeys.ToolWindowTabUnselectedText, ResourceKeys.ToolWindowTabUnselectedBackground, "Brush_Background"),
        ("Tool tab, hovered", ResourceKeys.ToolWindowTabUnselectedHoveredText, ResourceKeys.ToolWindowTabUnselectedHoveredBackground, null),
        ("Document tab, selected", EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundSelected, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected, null),
        ("Document tab, not selected", EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForeground, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackground, null),
        ("Document tab, hovered", EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundHover, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundHover, null)
    ];

    [TestMethod]
    public void BodyHoverAndTabTextAreMeasuredAgainstFourPointFiveToOneOnEveryPalette()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                var table = new List<string> { "| Text | " + string.Join(" | ", ThemeTestKit.Themes) + " |", "| --- | --- | --- | --- | --- |" };
                var rows = new Dictionary<string, List<string>>();

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    // The tabs of the tool windows come from the dock theme, which the docking manager merges; here it is merged for the measure.
                    var dock = new ResourceDictionary { Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Styles/AvalonDock/Theme.xaml") };

                    Application.Current.Resources.MergedDictionaries.Add(dock);

                    foreach ((string name, object foreground, object background, object? backdrop) in s_pairs)
                    {
                        Color under = backdrop is null ? Colors.Black : ThemeTestKit.Resolve(backdrop);
                        Color back = ThemeTestKit.Resolve(background, under);
                        Color front = ThemeTestKit.Resolve(foreground, back);
                        double ratio = ThemeTestKit.ContrastRatio(front, back);

                        if (!rows.TryGetValue(name, out List<string>? row))
                            rows[name] = row = [];

                        row.Add($"{ratio:0.00}:1");

                        ContrastReport.Record("TextContrast", name, theme.ToString(), $"{front} on {back}", ratio, ContrastReport.BodyText);
                    }

                    Application.Current.Resources.MergedDictionaries.Remove(dock);

                    Application.Current.Resources.MergedDictionaries.Remove(dock);
                }

                foreach ((string name, List<string> ratios) in rows)
                    table.Add($"| {name} | {string.Join(" | ", ratios)} |");

                Directory.CreateDirectory(ThemeTestKit.RenderFolder);
                File.WriteAllLines(Path.Combine(ThemeTestKit.RenderFolder, "text-contrast.md"), table);

                Assert.AreEqual(s_pairs.Length, rows.Count, "Every pair is measured.");
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
