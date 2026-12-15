using System.Collections.Specialized;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.QuickPick.Wpf;
using Nickelony.Toolkit.TreeList.Wpf;
using TestSupport;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The bridge is a contributor of the theme service (R9 plan, slice I1): the test host registers it once, as the applications do, and every switch is one replace of the palette with the
/// bridge inside it.
/// </summary>
[TestClass]
public class NickelonyThemeBridgeTests
{
    private const string Midnight = """
        {
          "name": "Midnight",
          "type": "dark",
          "colors": { "sideBar.background": "#102030", "editor.foreground": "#CCCCFF", "button.background": "#304050" }
        }
        """;

    // A high-contrast file that describes only a few colors: the chrome comes from the high-contrast defaults of VS Code, and the popups are not described at all.
    private const string HighContrast = """
        {
          "name": "Bridge HC",
          "type": "hc",
          "colors": { "sideBar.background": "#000000", "editor.background": "#000000", "button.background": "#0000FF", "focusBorder": "#F38518" }
        }
        """;

    private static readonly Theme[] s_themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

    [TestMethod]
    public void TheBridgeDictionary_MapsEveryKeyToABrushOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    var bridge = new ResourceDictionary { Source = NickelonyThemeBridge.DictionaryUri };

                    Assert.IsTrue(bridge.Count > 50, "The bridge dictionary is empty.");

                    // The styles that make text follow its row are the only entries that are not brushes.
                    foreach (object key in bridge.Keys.Cast<object>().Where(static key => key is ComponentResourceKey))
                    {
                        object? resource = Application.Current.TryFindResource(key);

                        // The accent thickness and the insets of the tab strip and the tabs are numbers, the close glyph of a tab is a geometry, not colors, and the styles of the find bar are the DarkUI styles that its keys map to.
                        if (resource is double or Thickness or Style or Geometry)
                            continue;

                        Assert.IsInstanceOfType(resource, typeof(SolidColorBrush), $"{theme}: {key} is not a brush.");
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheBridge_MapsTheStyleKeysOfTheFindBarToTheStylesOfDarkUIOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                (object Key, Type Target, object DarkUi)[] expected =
                [
                    (EditorResourceKeys.FindBarButtonStyle, typeof(Button), "ButtonFlatIconOnly"),
                    (EditorResourceKeys.FindBarSplitButtonStyle, typeof(Button), "ButtonFlatIconOnly"),
                    (EditorResourceKeys.FindBarToggleButtonStyle, typeof(ToggleButton), ToolBar.ToggleButtonStyleKey),
                    (EditorResourceKeys.FindBarInputStyle, typeof(TextBox), "FlatDarkTextBox"),
                    (EditorResourceKeys.FindBarComboBoxStyle, typeof(ComboBox), typeof(ComboBox)),
                ];

                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    foreach ((object key, Type target, object darkUi) in expected)
                    {
                        var style = Application.Current.TryFindResource(key) as Style;

                        Assert.IsNotNull(style, $"{theme}: {key} is no style.");
                        Assert.AreEqual(target, style.TargetType, $"{theme}: {key}.");
                        Assert.AreSame(Application.Current.FindResource(darkUi), style.BasedOn, $"{theme}: {key} is not based on the DarkUI style.");
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheBridge_MapsTheWindowStyleOfTheModalHostToTheWindowStyleOfDarkUIOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    var style = Application.Current.TryFindResource(ModalResourceKeys.ModalWindowStyle) as Style;

                    Assert.IsNotNull(style, $"{theme}: the modal window style is not mapped.");
                    Assert.AreEqual(typeof(Window), style.TargetType, $"{theme}: the modal window style.");
                    Assert.AreSame(Application.Current.FindResource("CustomWindowStyle"), style.BasedOn, $"{theme}: the modal window style is not based on the DarkUI window style.");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheBridge_FollowsTheNextPaletteSwapWithoutRegisteringAgain()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    AssertBrushIsToken(TreeListResourceKeys.TreeListRowElementBackgroundSelected, "Color_Selection", theme);
                    AssertBrushIsToken(TreeListResourceKeys.TreeListRowElementForegroundSelected, "Color_Selection_Text", theme);
                    AssertBrushIsToken(QuickPickResourceKeys.QuickPickBoxBackground, "Color_Surface", theme);
                    AssertBrushIsToken(QuickPickResourceKeys.QuickPickBoxRowBackgroundHover, "Color_List_Overlay_Hover", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarButtonBackgroundHover, "Color_Overlay_Hover", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarButtonBackgroundPressed, "Color_Overlay_Pressed", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarToggleBackgroundChecked, "Color_Button_Overlay_Checked", theme);
                    AssertBrushIsToken(MessageBoxResourceKeys.MessageBoxContentErrorIconBrush, "Color_Text_Error", theme);
                    AssertBrushIsToken(ModalResourceKeys.ModalOverlayFrameBackground, "Color_Surface", theme);
                    AssertBrushIsToken(ModalResourceKeys.ModalOverlayFrameBorderBrush, "Color_WindowBorder", theme);
                    AssertBrushIsToken(DialogsResourceKeys.DialogFrameBackground, "Color_Surface", theme);
                    AssertBrushIsToken(DialogsResourceKeys.DialogFrameButtonRowBackground, "Color_Background_Alternative", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarSummaryForegroundProblem, "Color_Text_Error", theme);
                    AssertBrushIsToken(TreeListResourceKeys.TreeListViewEditBackground, "Color_Input_Background", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarInputBackground, "Color_Input_Background", theme);
                    AssertBrushIsToken(TreeListResourceKeys.TreeListViewEditMessageForegroundWarning, "Color_Text_Warning", theme);
                    AssertBrushIsToken(DocumentViewsResourceKeys.ChangeReviewPanelButtonBackground, "Color_Control_Background", theme);
                    AssertBrushIsToken(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundHover, "Color_Tab_Overlay_Hover", theme);
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheEditorTabs_SizeAndCloseButtonFollowTheBridgeInEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    // What the bridge chooses: the tab hover fill from the tab hover token (so a VS Code theme drives it), the close button fills from the toolbar button fills, and the accent.
                    AssertBrushIsToken(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundHover, "Color_Tab_Overlay_Hover", theme);
                    AssertBrushIsToken(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabCloseBackgroundHover, "Color_Toolbar_Overlay_Hover", theme);
                    AssertBrushIsToken(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabCloseBackgroundPressed, "Color_Toolbar_Overlay_Pressed", theme);
                    AssertBrushIsToken(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabAccentBrush, "Color_Text_Info", theme);
                    Assert.AreEqual(2.0, Application.Current.FindResource(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabAccentThickness), $"{theme}: the accent thickness.");

                    // The padding and the margin of a tab and the inset of the strip are the defaults of the library today; the bridge states them so that a later default does not move the tabs.
                    Assert.AreEqual(new Thickness(12.0, 0.0, 8.0, 0.0), Application.Current.FindResource(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabPadding), $"{theme}: the tab padding.");
                    Assert.AreEqual(new Thickness(0.0), Application.Current.FindResource(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabMargin), $"{theme}: the tab margin.");
                    Assert.AreEqual(new Thickness(0.0), Application.Current.FindResource(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabStripPadding), $"{theme}: the strip padding.");

                    var glyph = (Geometry)Application.Current.FindResource(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabCloseGeometry);

                    // The close glyph is the bridge's own (the cross of DarkUI, 8 by 8, where the library's default is 7 by 7), and it is drawn inside the 16 by 16 slot of the tab, so it must stay inside it.
                    Assert.IsTrue(new Rect(0.0, 0.0, 16.0, 16.0).Contains(glyph.Bounds), $"{theme}: the close glyph {glyph.Bounds} leaves the 16 by 16 slot.");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheTreeListEditSelection_IsTranslucentOnEveryTheme_SoTheSelectedNameStaysReadable()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    var brush = (SolidColorBrush)Application.Current.FindResource(TreeListResourceKeys.TreeListViewEditSelectionBrush);

                    // The text box draws the selection over the text, so a selection at full opacity hides the selected characters: the brush is the opaque token and the opacity key makes it translucent.
                    var opacity = (double)Application.Current.FindResource(TreeListResourceKeys.TreeListViewEditSelectionOpacity);

                    Assert.IsTrue(opacity is > 0.0 and <= 0.6, $"{theme}: the edit selection has opacity {opacity}.");
                    Assert.AreEqual(1.0, brush.Opacity, $"{theme}: the brush is the opaque token; the opacity key does the translucency.");
                    AssertBrushIsToken(TreeListResourceKeys.TreeListViewEditSelectionBrush, "Color_Focus", theme);

                    Color box = ThemeTestKit.Resolve(TreeListResourceKeys.TreeListViewEditBackground);
                    Color selected = ThemeTestKit.Resolve(TreeListResourceKeys.TreeListViewEditSelectionBrush, box, opacity);
                    double ratio = ThemeTestKit.ContrastRatio(ThemeTestKit.Resolve(TreeListResourceKeys.TreeListViewEditForeground), selected);

                    Assert.IsTrue(ratio >= ContrastReport.Secondary, $"{theme}: the text of the rename box reads at {ratio:0.0}:1 on its selection.");
                    Assert.IsTrue(ThemeTestKit.ContrastRatio(selected, box) >= 1.2, $"{theme}: the selection of the rename box is not visible against the box.");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheTreeListExpander_DrawsTheChevronOfDarkUI_OnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    var expander = Application.Current.FindResource(TreeListResourceKeys.TreeListRowElementExpanderGeometry) as Geometry;
                    var chevron = Application.Current.FindResource("ChevronRight") as Geometry;

                    Assert.IsNotNull(expander, $"{theme}: the expander of the tree list has no geometry.");
                    Assert.IsNotNull(chevron, $"{theme}: DarkUI has no ChevronRight.");
                    Assert.AreEqual(chevron.Bounds, expander.Bounds, $"{theme}: the expander of the tree list is not the chevron of the section headers.");
                    Assert.AreEqual(chevron.ToString(), expander.ToString(), $"{theme}: the expander of the tree list is not the chevron of the section headers.");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void EnsureRegistered_IsIdempotent_AndTheBridgeIsInTheApplicationOnce()
    {
        WpfTestHost.Run(() =>
        {
            var changes = new List<NotifyCollectionChangedAction>();
            var notifier = (INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries;

            void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
                => changes.Add(e.Action);

            try
            {
                notifier.CollectionChanged += OnCollectionChanged;

                // The host registered it already: asking again neither adds a contributor nor applies the theme again.
                NickelonyThemeBridge.EnsureRegistered(WpfTestHost.Themes);
                NickelonyThemeBridge.EnsureRegistered(WpfTestHost.Themes);

                Assert.AreEqual(0, changes.Count, "A second registration applied the theme again.");

                int before = CountMerged(Application.Current.Resources, NickelonyThemeBridge.DictionaryUri);

                ThemeManager.Apply(Theme.Light);
                ThemeManager.Apply(Theme.Black);
                ThemeManager.Apply(Theme.Dark);

                Assert.AreEqual(1, before, "One bridge dictionary is merged, inside the palette.");
                Assert.AreEqual(1, CountMerged(Application.Current.Resources, NickelonyThemeBridge.DictionaryUri), "The bridge dictionary is replaced, not stacked.");
                Assert.AreEqual(3, changes.Count(static action => action == NotifyCollectionChangedAction.Replace), "One replace for each apply.");
            }
            finally
            {
                notifier.CollectionChanged -= OnCollectionChanged;
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void ASwitchThroughTheService_IsOneSwap_AndNothingIsMergedWhenTheThemeEventFires()
    {
        WpfTestHost.Run(() =>
        {
            var changes = new List<NotifyCollectionChangedAction>();
            var changesAtTheEvent = new List<int>();
            var notifier = (INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries;

            void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
                => changes.Add(e.Action);

            void OnDefinitionChanged(ThemeDefinition definition)
                => changesAtTheEvent.Add(changes.Count);

            try
            {
                notifier.CollectionChanged += OnCollectionChanged;
                ThemeManager.ThemeDefinitionChanged += OnDefinitionChanged;

                foreach (string id in new[] { BuiltInThemes.Light.Id, BuiltInThemes.Classic.Id, BuiltInThemes.Black.Id, BuiltInThemes.Dark.Id })
                {
                    changes.Clear();
                    changesAtTheEvent.Clear();

                    WpfTestHost.Themes.Preview(id);
                    WpfTestHost.Flush();

                    CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, changes, $"{id}: one replace of the palette, nothing merged after it");
                    CollectionAssert.AreEqual(new[] { 1 }, changesAtTheEvent, $"{id}: one swap, and the replace was done before the theme event fired");
                }
            }
            finally
            {
                notifier.CollectionChanged -= OnCollectionChanged;
                ThemeManager.ThemeDefinitionChanged -= OnDefinitionChanged;
                WpfTestHost.Themes.ApplyStored();
            }
        });
    }

    [TestMethod]
    public void ABridgeKey_FollowsDark_Light_AUserTheme_AndDark()
    {
        WpfTestHost.Run(() =>
        {
            WpfTestHost.WriteUserTheme("midnight.json", Midnight);

            Assert.IsNotNull(WpfTestHost.Themes.Catalog.Find("user.midnight"), "The user theme is in the catalog.");

            try
            {
                var surfaces = new HashSet<Color>();

                foreach (string id in new[] { BuiltInThemes.Dark.Id, BuiltInThemes.Light.Id, "user.midnight", BuiltInThemes.Dark.Id })
                {
                    WpfTestHost.Themes.Preview(id);

                    Color surface = ThemeManager.Current.Colors["Color_Surface"];

                    _ = surfaces.Add(surface);

                    Assert.AreEqual(surface, ((SolidColorBrush)Application.Current.FindResource(QuickPickResourceKeys.QuickPickBoxBackground)).Color, $"{id}: the quick pick box background.");
                    Assert.AreEqual(surface, ((SolidColorBrush)Application.Current.FindResource(LanguageFeaturesResourceKeys.CompletionPresenterPopupBackground)).Color, $"{id}: the completion popup background.");
                    Assert.AreEqual(surface, ((SolidColorBrush)Application.Current.FindResource(ModalResourceKeys.ModalOverlayFrameBackground)).Color, $"{id}: a key of the dialogs bridge.");
                }

                Assert.IsTrue(surfaces.Count >= 3, "Dark, Light and the user theme draw three surfaces, or the test proves nothing.");
            }
            finally
            {
                WpfTestHost.Themes.ApplyStored();
                WpfTestHost.DeleteUserTheme("midnight.json");
            }
        });
    }

    [TestMethod]
    public void AHighContrastUserFile_HasTheHighContrastChrome_AndAPopupKeyTheFileDoesNotDescribeKeepsTheBridgeValue()
    {
        WpfTestHost.Run(() =>
        {
            WpfTestHost.WriteUserTheme("bridge-hc.json", HighContrast);

            try
            {
                WpfTestHost.Themes.Preview("user.bridge-hc");

                ThemeDefinition applied = ThemeManager.Current;
                ThemeDefinition expected = ThemeResolver.Resolve("Bridge HC", VsCodeThemeKind.HighContrastDark, DarkUiSectionReader.ReadWorkbenchColors(HighContrast), DarkUiSectionReader.Read(HighContrast));

                Assert.AreEqual(VsCodeThemeKind.HighContrastDark, applied.Kind, "The kind is the one CodeKit read from the file.");
                Assert.IsTrue(applied.IsDark);

                // The chrome tokens are the result of the resolver for a high-contrast file, not something the bridge or the catalog changed.
                foreach ((string token, Color color) in expected.Colors)
                {
                    Assert.AreEqual(color, applied.Colors[token], $"{token}: the applied definition.");
                    Assert.AreEqual(color, (Color)Application.Current.FindResource(token), $"{token}: the palette of the application.");
                }

                // The file describes no popup, so every popup key keeps the value that the bridge maps from the chrome: the Dark files of the packages are under it, not the Light ones.
                Color surface = expected.Colors["Color_Surface"];

                foreach (object key in new object[]
                {
                    LanguageFeaturesResourceKeys.CompletionPresenterPopupBackground,
                    LanguageFeaturesResourceKeys.FeaturePopupChromeBackground,
                    LanguageFeaturesResourceKeys.BreadcrumbBarMenuBackground,
                    QuickPickResourceKeys.QuickPickBoxBackground,
                    EditorResourceKeys.FindBarBackground
                })
                {
                    Assert.AreEqual(surface, ((SolidColorBrush)Application.Current.FindResource(key)).Color, $"{key}: keeps the bridge value.");
                }

                Assert.IsTrue(NickelonyThemeBridge.GetPackageThemeUris(applied).SequenceEqual(NickelonyThemeBridge.GetPackageThemeUris(ThemeDefinition.FromBuiltIn(Theme.Dark))), "A high-contrast dark file takes the Dark files of the packages.");
            }
            finally
            {
                WpfTestHost.Themes.ApplyStored();
                WpfTestHost.DeleteUserTheme("bridge-hc.json");
            }
        });
    }

    [TestMethod]
    public void BridgeSource_FixesNoColor()
    {
        string path = Path.Combine(FindRepositoryRoot(), "TombLib", "TombLib.Workbench.Wpf", "Theming", "NickelonyThemeBridge.xaml");
        string xaml = File.ReadAllText(path);

        // Transparent is the one literal a border may keep. A hex color, a named color or an opacity constant would not follow the palette. The two exceptions are the
        // defaults of the error and warning colors of the editor theme (a theme writes those keys itself and wins): a brush that follows the palette cannot be frozen, and
        // the theme applier restores the previous value of a key from whatever thread disposes it.
        string withoutThemeDefaults = Regex.Replace(xaml, "<SolidColorBrush x:Key=\"\\{x:Static editor:EditorResourceKeys\\.DiagnosticsRenderer(Error|Warning)Brush\\}\"[^>]*/>", string.Empty);
        MatchCollection fixedColors = Regex.Matches(withoutThemeDefaults, "Color=\"(?!\\{DynamicResource|Transparent)[^\"]*\"");

        // The translucency of the selection of the rename box is a number (TreeListViewEditSelectionOpacity), a constant of a text selection and not a palette value; no brush fixes an opacity.
        MatchCollection fixedOpacities = Regex.Matches(xaml, "Opacity=\"(?!\\{DynamicResource)[^\"]*\"");

        Assert.AreEqual(0, fixedColors.Count, "Fixed colours: " + string.Join(", ", fixedColors.Select(static match => match.Value)));
        Assert.AreEqual(0, fixedOpacities.Count, "Fixed opacities: " + string.Join(", ", fixedOpacities.Select(static match => match.Value)));
    }

    /// <summary>Counts the merged dictionaries with a source anywhere below a dictionary, the palette that holds the contributions included.</summary>
    internal static int CountMerged(ResourceDictionary root, Uri source)
        => root.MergedDictionaries.Sum(dictionary => (dictionary.Source == source ? 1 : 0) + CountMerged(dictionary, source));

    private static void AssertBrushIsToken(object key, string token, Theme theme)
    {
        var brush = (SolidColorBrush)Application.Current.FindResource(key);
        var expected = (Color)Application.Current.FindResource(token);

        Assert.AreEqual(expected, brush.Color, $"{theme}: {key} should follow {token}.");
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new DirectoryNotFoundException("Tomb Editor.sln was not found above " + AppContext.BaseDirectory);
    }
}
