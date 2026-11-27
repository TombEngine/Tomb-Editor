using System.Collections;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using DarkUI.WPF;
using Nickelony.CodeKit.Documents.Views.Docking.AvalonDock.Wpf;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.QuickPick.Wpf;
using Nickelony.Toolkit.TreeList.Wpf;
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

    // Each pair reads on its background. A background that is translucent is mixed over the backdrop named last.
    private static readonly (object Foreground, object Background, object? Backdrop, string Name)[] s_pairs =
    [
        (QuickPickResourceKeys.QuickPickBoxForeground, QuickPickResourceKeys.QuickPickBoxBackground, null, "QuickPick text"),
        (QuickPickResourceKeys.QuickPickBoxForeground, QuickPickResourceKeys.QuickPickBoxRowBackgroundHover, QuickPickResourceKeys.QuickPickBoxBackground, "QuickPick hovered row"),
        (QuickPickResourceKeys.QuickPickBoxRowForegroundSelected, QuickPickResourceKeys.QuickPickBoxRowBackgroundSelected, null, "QuickPick selected row"),

        (TreeListResourceKeys.TreeListRowElementForeground, TreeListResourceKeys.TreeListViewBackground, null, "TreeList row"),
        (TreeListResourceKeys.TreeListRowElementMutedForeground, TreeListResourceKeys.TreeListViewBackground, null, "TreeList muted text"),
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
        (MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.ChatTranscriptViewBackground, null, "Chat transcript"),
        (MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.ChatTranscriptViewUserMessageBackground, null, "Chat user message"),
        (MarkdownResourceKeys.MarkdownRendererForeground, MarkdownResourceKeys.ChatTranscriptViewSystemMessageBackground, null, "Chat system message"),

        (DocumentViewsResourceKeys.ChangeReviewPanelForeground, DocumentViewsResourceKeys.ChangeReviewPanelBackground, null, "Review panel"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonForeground, DocumentViewsResourceKeys.ChangeReviewPanelButtonBackground, null, "Review panel button"),
        (DocumentViewsResourceKeys.ChangeReviewPanelButtonForegroundHover, DocumentViewsResourceKeys.ChangeReviewPanelButtonBackgroundHover, null, "Review panel hovered button"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListForeground, DocumentViewsResourceKeys.ChangeReviewPanelListBackground, null, "Review panel list"),
        (DocumentViewsResourceKeys.ChangeReviewPanelListRowForegroundSelected, DocumentViewsResourceKeys.ChangeReviewPanelListRowBackgroundSelected, null, "Review panel selected row"),

        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForeground, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackground, null, "Dock tab"),
        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundHover, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundHover, null, "Dock hovered tab"),
        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabForegroundSelected, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundSelected, null, "Dock selected tab"),
(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabAccentBrush, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabStripBackground, null, "Document tab accent stripe"),
        (EditorAvalonDockResourceKeys.EditorAvalonDockPresenterMenuButtonForeground, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabStripBackground, null, "Dock tab list button")
    ];

    // The colour keys of Modal and Dialogs are in the dictionary of the dialogs bridge of TombLib.WPF, which the bridge of the Workbench merges as well.
    private static bool IsMapped(object key)
        => NickelonyThemeBridge.Current!.Contains(key)
            || Application.Current.Resources.MergedDictionaries.Any(dictionary => dictionary.Source == DialogsThemeBridge.DictionaryUri && dictionary.Contains(key));

    [TestMethod]
    public void EveryColourKeyIsMappedOrLeftToItsOwnerOnPurpose()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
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
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
            }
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
            NickelonyThemeBridge.Install();

            try
            {
                var wrong = new List<string>();

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    var variant = new Dictionary<object, Color>();

                    foreach (Uri uri in NickelonyThemeBridge.GetPackageThemeUris(theme))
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
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheBridgeKeepsOneCopyOfEachPackageFileAcrossPaletteSwaps()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                int expected = NickelonyThemeBridge.GetPackageThemeUris(Theme.Dark).Count;

                foreach (Theme theme in ThemeTestKit.Themes.Concat(ThemeTestKit.Themes))
                {
                    ThemeManager.Apply(theme);

                    var files = NickelonyThemeBridge.GetPackageThemeUris(theme).ToHashSet();
                    int merged = Application.Current.Resources.MergedDictionaries.Count(dictionary => dictionary.Source is not null && files.Contains(dictionary.Source));

                    Assert.AreEqual(expected, merged, $"{theme}: the files of the packages are merged {merged} times.");
                }
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void EveryTextReadsOnItsBackgroundOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                var failures = new List<string>();

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    foreach ((object foreground, object background, object? backdrop, string name) in s_pairs)
                    {
                        Color under = backdrop is null ? Colors.Black : ThemeTestKit.Resolve(backdrop);
                        Color back = ThemeTestKit.Resolve(background, under);
                        Color front = ThemeTestKit.Resolve(foreground, back);
                        double ratio = ThemeTestKit.ContrastRatio(front, back);

                        if (ratio < ThemeTestKit.MinimumContrast)
                            failures.Add($"{theme}: {name} is {ratio:0.0}:1 ({front} on {back})");
                    }
                }

                Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    // The hover fill lies over the surface that is hovered, so it is a translucent tint of the palette. The studio used the opaque brush of DarkUI for it
    // (Brush_HoverHighlight is solid white on Dark), which painted a hovered row white with the text of the row unreadable on it.
    [TestMethod]
    public void TheFlatHoverBrush_IsATranslucentTintWhoseTextReadsOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                var failures = new List<string>();

                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    Color surface = ThemeTestKit.Resolve("Brush_Background");

                    foreach (string key in new[] { "Workbench_FlatHoverBrush" })
                    {
                        var brush = (SolidColorBrush)Application.Current.FindResource(key);
                        double alpha = brush.Color.A / 255.0 * brush.Opacity;

                        if (alpha is <= 0.0 or >= 0.6)
                            failures.Add($"{theme}: {key} paints at an alpha of {alpha:0.00}, which is no tint of the surface");

                        Color tinted = ThemeTestKit.Resolve(key, surface);
                        double ratio = ThemeTestKit.ContrastRatio(ThemeTestKit.Resolve("Brush_Text"), tinted);

                        if (ratio < ThemeTestKit.MinimumContrast)
                            failures.Add($"{theme}: the text on {key} is {ratio:0.0}:1");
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
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
