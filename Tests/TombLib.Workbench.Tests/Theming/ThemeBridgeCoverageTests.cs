using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.QuickPick.Wpf;
using Nickelony.Toolkit.TreeList.Wpf;
using TestSupport;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Tests.Theming;

[TestClass]
public class ThemeBridgeCoverageTests
{
    private static readonly Type[] s_keyHolders =
    [
        typeof(QuickPickResourceKeys),
        typeof(TreeListResourceKeys),
        typeof(MessageBoxResourceKeys),
        typeof(ModalResourceKeys),
        typeof(DialogsResourceKeys),
        typeof(EditorResourceKeys),
        typeof(DocumentViewsResourceKeys),
        typeof(LanguageFeaturesResourceKeys),
        typeof(MarkdownResourceKeys),
        typeof(EditorAvalonDockResourceKeys)
    ];

    // The colour keys the bridge leaves to their owners, by the start of the key name.
    private static readonly string[] s_leftToTheEditorTheme =
    [
        // The editor surface and what draws on it belong to the VS Code theme (T31), whose colours follow the editor background.
        "EditorSurface",
        "OverviewRuler",
        "DiagnosticsRenderer",
        "DiagnosticTagColorizer",
        "IndentationGuideRenderer",
        "BracketPairColorizer",
        "CharacterMarkRenderer",
        "BookmarkMargin",
        "ChangeMarkerMargin",
        "LineStatusIconMargin",
        "FoldingChevronMargin",
        "FindMatchRenderer",
        "DiffPanel",
        "MergePanel",
        "DocumentHighlightRenderer",
        "CodeActionMarginIcon",
        "InlayHintGenerator",
        "InlineValueGenerator",
        "InlineCompletionGenerator",
        "CodeLensControllerFactory",
        "DocumentColorGenerator",
        "DocumentLinkColorizer",
        "StickyScrollStrip",
        "BreadcrumbBarBackground",
        "BreadcrumbBarForeground",
        "BreadcrumbBarSegmentBackground"
    ];

    // The library default is right on every palette: a translucent dimming layer, and transparent row chrome.
    private static readonly string[] s_libraryDefaultIsRight =
    [
        "ModalOverlayBackground",
        "TreeListRowElementBackground",
        "TreeListRowElementBorderBrush"
    ];

    // The keys that Toolkit 1.0 added (BREAKS-10.9, "New theme keys") and that apply to WPF, with the palette token or metric of DarkUI that each one follows. The Avalonia-only style
    // classes (ChangeReviewPanelButtonStyleClass, ChangeReviewPanelListRowStyleClass) have no WPF key.
    private static readonly (object Key, string Name, string Token)[] s_newBrushKeys =
    [
        (TreeListResourceKeys.TreeListRowElementBackgroundHover, "TreeListRowElementBackgroundHover", "Color_List_Overlay_Hover"),
        (LanguageFeaturesResourceKeys.CompletionPresenterRowBackgroundHover, "CompletionPresenterRowBackgroundHover", "Color_List_Overlay_Hover"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListRowBackgroundHover, "ChangeReviewPanelListRowBackgroundHover", "Color_List_Overlay_Hover"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonBackgroundPressed, "ChangeReviewPanelButtonBackgroundPressed", "Color_Button_Overlay_Pressed"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonForegroundPressed, "ChangeReviewPanelButtonForegroundPressed", "Color_Button_Text")
    ];

    private static readonly (object Key, string Name, string Metric)[] s_newRadiusKeys =
    [
        (EditorResourceKeys.EditorSurfaceScrollBarThumbCornerRadius, "EditorSurfaceScrollBarThumbCornerRadius", "Metric_CornerRadius_ScrollThumb"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonCornerRadius, "ChangeReviewPanelButtonCornerRadius", "Metric_CornerRadius_Control")
    ];

    // The new keys that the bridge leaves to the package on purpose, with the reason. The package styles read the brush and radius keys above, so the DarkUI colours and radii reach them.
    private static readonly (object Key, string Name, string Reason)[] s_newKeysLeftToThePackage =
    [
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonStyle, "ChangeReviewPanelButtonStyle", "the style of the package reads the button keys and the radius key that the bridge maps"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListRowStyle, "ChangeReviewPanelListRowStyle", "the style of the package reads the row keys that the bridge maps, hover included")
    ];

    // Each pair reads on its background. A background that is translucent is mixed over the backdrop named last.
    private static readonly (object Foreground, object Background, object? Backdrop, string Name)[] s_pairs =
    [
        (QuickPickResourceKeys.QuickPickBoxForeground, QuickPickResourceKeys.QuickPickBoxBackground, null, "QuickPick text"),
        (QuickPickResourceKeys.QuickPickBoxForeground, QuickPickResourceKeys.QuickPickBoxRowBackgroundHover, QuickPickResourceKeys.QuickPickBoxBackground, "QuickPick hovered row"),
        (QuickPickResourceKeys.QuickPickBoxRowForegroundSelected, QuickPickResourceKeys.QuickPickBoxRowBackgroundSelected, null, "QuickPick selected row"),

        (TreeListResourceKeys.TreeListRowElementForeground, TreeListResourceKeys.TreeListViewBackground, null, "TreeList row"),
        (TreeListResourceKeys.TreeListRowElementMutedForeground, TreeListResourceKeys.TreeListViewBackground, null, "TreeList muted text"),
        (TreeListResourceKeys.TreeListRowElementForeground, TreeListResourceKeys.TreeListRowElementBackgroundHover, TreeListResourceKeys.TreeListViewBackground, "TreeList hovered row"),
        (TreeListResourceKeys.TreeListRowElementForegroundSelected, TreeListResourceKeys.TreeListRowElementBackgroundSelected, null, "TreeList selected row"),
        (TreeListResourceKeys.TreeListRowElementForegroundSelected, TreeListResourceKeys.TreeListRowElementBackgroundSelectedInactive, null, "TreeList selected row without focus"),
        (TreeListResourceKeys.TreeListViewEditForeground, TreeListResourceKeys.TreeListViewEditBackground, null, "TreeList rename box"),
        (TreeListResourceKeys.TreeListViewEditMessageForegroundWarning, TreeListResourceKeys.TreeListViewBackground, null, "TreeList rename warning"),
        (TreeListResourceKeys.TreeListViewEditMessageForegroundError, TreeListResourceKeys.TreeListViewBackground, null, "TreeList rename error"),

        (MessageBoxResourceKeys.MessageBoxContentForeground, MessageBoxResourceKeys.MessageBoxContentBackground, null, "MessageBox text"),
        (MessageBoxResourceKeys.MessageBoxContentForeground, MessageBoxResourceKeys.MessageBoxContentButtonsPanelBackground, null, "MessageBox buttons panel"),
        (MessageBoxResourceKeys.MessageBoxContentQuestionIconBrush, MessageBoxResourceKeys.MessageBoxContentBackground, null, "MessageBox question icon"),
        (MessageBoxResourceKeys.MessageBoxContentInformationIconBrush, MessageBoxResourceKeys.MessageBoxContentBackground, null, "MessageBox information icon"),
        (MessageBoxResourceKeys.MessageBoxContentWarningIconBrush, MessageBoxResourceKeys.MessageBoxContentBackground, null, "MessageBox warning icon"),
        (MessageBoxResourceKeys.MessageBoxContentErrorIconBrush, MessageBoxResourceKeys.MessageBoxContentBackground, null, "MessageBox error icon"),
        (MessageBoxResourceKeys.MessageBoxContentInputErrorForeground, MessageBoxResourceKeys.MessageBoxContentBackground, null, "MessageBox input error"),
        (ModalResourceKeys.ModalOverlayCaptionForeground, ModalResourceKeys.ModalOverlayFrameBackground, null, "Modal overlay caption"),

        (DialogsResourceKeys.DialogFrameForeground, DialogsResourceKeys.DialogFrameBackground, null, "Dialog frame text"),
        (DialogsResourceKeys.DialogFrameForeground, DialogsResourceKeys.DialogFrameButtonRowBackground, null, "Dialog button row"),

        (EditorResourceKeys.FindBarForeground, EditorResourceKeys.FindBarBackground, null, "FindBar text"),
        (EditorResourceKeys.FindBarInputForeground, EditorResourceKeys.FindBarInputBackground, null, "FindBar input"),
        (EditorResourceKeys.FindBarButtonForegroundHover, EditorResourceKeys.FindBarButtonBackgroundHover, EditorResourceKeys.FindBarBackground, "FindBar hovered button"),
        (EditorResourceKeys.FindBarButtonForegroundPressed, EditorResourceKeys.FindBarButtonBackgroundPressed, EditorResourceKeys.FindBarBackground, "FindBar pressed button"),
        (EditorResourceKeys.FindBarToggleForegroundChecked, EditorResourceKeys.FindBarToggleBackgroundChecked, EditorResourceKeys.FindBarBackground, "FindBar checked toggle"),
        (EditorResourceKeys.FindBarSummaryForegroundProblem, EditorResourceKeys.FindBarBackground, null, "FindBar no-match summary"),

        (LanguageFeaturesResourceKeys.CompletionPresenterPopupForeground, LanguageFeaturesResourceKeys.CompletionPresenterPopupBackground, null, "Completion popup"),
        (LanguageFeaturesResourceKeys.CompletionPresenterPopupForeground, LanguageFeaturesResourceKeys.CompletionPresenterRowBackgroundHover, LanguageFeaturesResourceKeys.CompletionPresenterPopupBackground, "Completion popup hovered row"),
        (LanguageFeaturesResourceKeys.CompletionPresenterTooltipForeground, LanguageFeaturesResourceKeys.CompletionPresenterTooltipBackground, null, "Completion tooltip"),
        (LanguageFeaturesResourceKeys.CodeActionPresenterMenuForeground, LanguageFeaturesResourceKeys.CodeActionPresenterMenuBackground, null, "Code action menu"),
        (LanguageFeaturesResourceKeys.FeaturePopupChromeForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null, "Hover and signature popup"),
        (LanguageFeaturesResourceKeys.FeaturePopupChromeLinkForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null, "Popup link"),
        (LanguageFeaturesResourceKeys.BreadcrumbBarMenuForeground, LanguageFeaturesResourceKeys.BreadcrumbBarMenuBackground, null, "Breadcrumb sibling list"),

        (MarkdownResourceKeys.MarkdownRendererForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null, "Popup documentation"),
        (MarkdownResourceKeys.MarkdownRendererMutedForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null, "Popup muted documentation"),
        (MarkdownResourceKeys.MarkdownRendererLinkForeground, LanguageFeaturesResourceKeys.FeaturePopupChromeBackground, null, "Popup documentation link"),
        (MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.MarkdownRendererCodeBackground, null, "Popup code block"),
        (MarkdownResourceKeys.MarkdownRendererMutedForeground, MarkdownResourceKeys.MarkdownRendererCodeBackground, null, "Popup code block muted text"),

        (DocumentViewsResourceKeys.ChangeReviewPanelForeground, DocumentViewsResourceKeys.ChangeReviewPanelBackground, null, "Review panel"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonForeground, DocumentViewsResourceKeys.ChangeReviewPanelButtonBackground, null, "Review panel button"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonForegroundHover, DocumentViewsResourceKeys.ChangeReviewPanelButtonBackgroundHover, null, "Review panel hovered button"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonForegroundPressed, DocumentViewsResourceKeys.ChangeReviewPanelButtonBackgroundPressed, DocumentViewsResourceKeys.ChangeReviewPanelBackground, "Review panel pressed button"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListForeground, DocumentViewsResourceKeys.ChangeReviewPanelListBackground, null, "Review panel list"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListForeground, DocumentViewsResourceKeys.ChangeReviewPanelListRowBackgroundHover, DocumentViewsResourceKeys.ChangeReviewPanelListBackground, "Review panel hovered row"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListRowForegroundSelected, DocumentViewsResourceKeys.ChangeReviewPanelListRowBackgroundSelected, null, "Review panel selected row"),

        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForeground, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackground, null, "Dock tab"),
        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundHover, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundHover, null, "Dock hovered tab"),
        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundSelected, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected, null, "Dock selected tab"),
(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabAccentBrush, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabStripBackground, null, "Document tab accent stripe"),
        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterMenuButtonForeground, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabStripBackground, null, "Dock tab list button")
    ];

    // The colour keys of Modal and Dialogs are in the dictionary of the dialogs bridge of TombLib.WPF, which the bridge of the Workbench merges as well. Both are loaded fresh, as an apply merges them.
    private static bool IsMapped(object key)
        => new ResourceDictionary { Source = NickelonyThemeBridge.DictionaryUri }.Contains(key)
            || new ResourceDictionary { Source = DialogsThemeBridge.DictionaryUri }.Contains(key);

    [TestMethod]
    public void EveryColourKeyIsMappedOrLeftToItsOwnerOnPurpose()
    {
        WpfTestHost.Run(() =>
        {
            var unaccounted = new List<string>();

            foreach (Type holder in s_keyHolders)
            {
                foreach (PropertyInfo property in holder.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(static property => property.PropertyType == typeof(ComponentResourceKey)))
                {
                    object key = property.GetValue(null)!;

                    if (IsMapped(key) || Application.Current.TryFindResource(key) is not Brush)
                        continue;

                    if (s_leftToTheEditorTheme.Concat(s_libraryDefaultIsRight).Any(prefix => property.Name.StartsWith(prefix, StringComparison.Ordinal)))
                        continue;

                    unaccounted.Add($"{holder.Name}.{property.Name}");
                }
            }

            Assert.AreEqual(0, unaccounted.Count, "Colour keys that the bridge neither maps nor leaves out on purpose (a new library key?): " + string.Join(", ", unaccounted));
        });
    }

    [TestMethod]
    public void EveryLeftOutPrefixStillNamesAKey()
    {
        // A prefix that no key starts with any more is a stale exemption.
        string[] names =
        [
            .. s_keyHolders.SelectMany(static holder => holder.GetProperties(BindingFlags.Public | BindingFlags.Static)
                .Where(static property => property.PropertyType == typeof(ComponentResourceKey))
                .Select(static property => property.Name))
        ];

        foreach (string prefix in s_leftToTheEditorTheme.Concat(s_libraryDefaultIsRight))
            Assert.IsTrue(names.Any(name => name.StartsWith(prefix, StringComparison.Ordinal)), $"No key starts with '{prefix}' any more.");
    }

    [TestMethod]
    public void EveryKeyThatTheBridgeDoesNotMapTakesTheVariantOfThePalette()
    {
        // A key that nothing maps resolves from the Light file that Generic.xaml of its package merges. On a dark palette that is black text on a dark popup.
        WpfTestHost.Run(() =>
        {
            try
            {
                var wrong = new List<string>();

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    var variant = new Dictionary<object, Color>();

                    foreach (Uri uri in NickelonyThemeBridge.GetPackageThemeUris(ThemeDefinition.FromBuiltIn(theme)))
                    {
                        foreach (DictionaryEntry entry in new ResourceDictionary { Source = uri })
                        {
                            if (entry.Value is SolidColorBrush brush)
                                variant[entry.Key] = brush.Color;
                        }
                    }

                    foreach (Type holder in s_keyHolders)
                    {
                        foreach (PropertyInfo property in holder.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(static property => property.PropertyType == typeof(ComponentResourceKey)))
                        {
                            object key = property.GetValue(null)!;

                            if (IsMapped(key) || !variant.TryGetValue(key, out Color expected))
                                continue;

                            if (Application.Current.TryFindResource(key) is not SolidColorBrush resolved || resolved.Color != expected)
                                wrong.Add($"{theme}: {holder.Name}.{property.Name}");
                        }
                    }
                }

                Assert.AreEqual(0, wrong.Count, "Keys that do not take the file of their palette: " + string.Join(", ", wrong));
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheBridgeKeepsOneCopyOfEachPackageFileAcrossPaletteSwaps()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                int expected = NickelonyThemeBridge.GetPackageThemeUris(ThemeDefinition.FromBuiltIn(Theme.Dark)).Count;

                foreach (Theme theme in ThemeTestKit.Themes.Concat(ThemeTestKit.Themes))
                {
                    ThemeManager.Apply(theme);

                    var files = NickelonyThemeBridge.GetPackageThemeUris(ThemeDefinition.FromBuiltIn(theme)).ToHashSet();
                    // The contribution level: the palette dictionary holds each file once. (The message box file merges the file of Modal inside itself, which is the package's own nesting.)
                    var contributed = Application.Current.Resources.MergedDictionaries.Where(static dictionary => dictionary.Source is null).SelectMany(static dictionary => dictionary.MergedDictionaries).ToList();
                    int merged = contributed.Count(dictionary => dictionary.Source is not null && files.Contains(dictionary.Source));

                    Assert.AreEqual(expected, merged, $"{theme}: the files of the packages are merged {merged} times.");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void EveryTextPairOfTheBridge_IsMeasuredOnEveryTheme()
    {
        // The 44 pairs go to the contrast report (decision O3); what stays hard is that every pair resolves to brushes.
        WpfTestHost.Run(() =>
        {
            try
            {
                int measured = 0;

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    foreach ((object foreground, object background, object? backdrop, string name) in s_pairs)
                    {
                        Color under = backdrop is null ? Colors.Black : ThemeTestKit.Resolve(backdrop);
                        Color back = ThemeTestKit.Resolve(background, under);
                        Color front = ThemeTestKit.Resolve(foreground, back);
                        double ratio = ThemeTestKit.ContrastRatio(front, back);

                        ContrastReport.Record("ThemeBridgeCoverage", name, theme.ToString(), $"{front} on {back}", ratio, ContrastReport.Secondary);
                        measured++;
                    }
                }

                Assert.AreEqual(s_pairs.Length * ThemeTestKit.Themes.Length, measured, "Every pair is measured on every theme.");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheSelectionOfTheEditor_IsDrawnSquare_AsADoubleOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    Assert.AreEqual(0.0, Application.Current.FindResource(EditorResourceKeys.EditorSurfaceSelectionRadius), $"{theme}: the key is a double, and the package reads a double (3.0 by default).");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void EveryNewKeyOfToolkit10_IsMappedToATokenOnEveryTheme_OrLeftToThePackageWithAReason()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    foreach ((object key, string name, string token) in s_newBrushKeys)
                    {
                        Assert.IsTrue(IsMapped(key), $"{name} is not in the bridge dictionary.");

                        var brush = (SolidColorBrush)Application.Current.FindResource(key);

                        Assert.AreEqual((Color)Application.Current.FindResource(token), brush.Color, $"{theme}: {name} should follow {token}.");
                    }

                    foreach ((object key, string name, string metric) in s_newRadiusKeys)
                    {
                        Assert.AreEqual(Application.Current.FindResource(metric), Application.Current.FindResource(key), $"{theme}: {name} should follow {metric}.");
                    }

                    var menuButton = Application.Current.FindResource(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterMenuButtonStyle) as Style;

                    Assert.IsNotNull(menuButton, $"{theme}: the tab list button of the docking presenter has no style.");
                    Assert.AreEqual(typeof(ToggleButton), menuButton.TargetType, $"{theme}: the tab list button style.");
                    Assert.AreSame(Application.Current.FindResource(ToolBar.ToggleButtonStyleKey), menuButton.BasedOn, $"{theme}: the tab list button is not based on the DarkUI toggle style.");

                    foreach ((object key, string name, string reason) in s_newKeysLeftToThePackage)
                    {
                        Assert.IsFalse(IsMapped(key), $"{name} is mapped now; take it off the list of keys that are left to the package ({reason}).");
                        Assert.IsInstanceOfType(Application.Current.TryFindResource(key), typeof(Style), $"{theme}: the package has no style under {name}.");
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    // The hover fill lies over the surface that is hovered, so it is an overlay of the palette that paints something and leaves the text readable. The studio used the opaque brush
    // of DarkUI for it (Brush_HoverHighlight is solid white on Dark), which painted a hovered row white with the text of the row unreadable on it.
    [TestMethod]
    public void TheHoverFillsOfTheBridge_PaintOverlaysWhoseTextReadsOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                var failures = new List<string>();

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    Color surface = ThemeTestKit.Resolve("Brush_Background");

                    foreach (object key in new object[]
                    {
                        QuickPickResourceKeys.QuickPickBoxRowBackgroundHover,
                        EditorResourceKeys.FindBarButtonBackgroundHover,
                        TreeListResourceKeys.TreeListRowElementBackgroundHover,
                        LanguageFeaturesResourceKeys.CompletionPresenterRowBackgroundHover,
                        DocumentViewsResourceKeys.ChangeReviewPanelListRowBackgroundHover
                    })
                    {
                        var brush = (SolidColorBrush)Application.Current.FindResource(key);
                        double alpha = brush.Color.A / 255.0 * brush.Opacity;

                        if (alpha <= 0.0)
                            failures.Add($"{theme}: {key} paints nothing");

                        Color tinted = ThemeTestKit.Resolve(key, surface);
                        double ratio = ThemeTestKit.ContrastRatio(ThemeTestKit.Resolve("Brush_Text"), tinted);

                        ContrastReport.Record("ThemeBridgeCoverage", $"text on {key}", theme.ToString(), $"Brush_Text on {tinted}", ratio, ContrastReport.Secondary);

                        if (ratio < ContrastReport.Secondary)
                            failures.Add($"{theme}: the text of the palette reads at {ratio:0.0}:1 on {key}");
                    }

                    // The opaque brush of DarkUI is what a hover must not use.
                    var opaque = (SolidColorBrush)Application.Current.FindResource("Brush_HoverHighlight");

                    if (opaque.Color.A * opaque.Opacity < 255)
                        failures.Add($"{theme}: Brush_HoverHighlight is translucent now, so the studio could use it again");
                }

                Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
