using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.QuickPick.Wpf;
using Nickelony.Toolkit.TreeList.Wpf;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;

namespace TombLib.Workbench.Tests.Theming;

[TestClass]
public class NickelonyThemeBridgeTests
{
    private static readonly Theme[] s_themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

    [TestMethod]
    public void Install_MapsEveryKeyToABrushOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                foreach (Theme theme in s_themes)
                {
                    ThemeManager.Apply(theme);

                    ResourceDictionary bridge = NickelonyThemeBridge.Current!;

                    Assert.IsTrue(bridge.Count > 50, "The bridge dictionary is empty.");

                    // The styles that make text follow its row are the only entries that are not brushes.
                    foreach (object key in bridge.Keys.Cast<object>().Where(static key => key is ComponentResourceKey))
                    {
                        object? resource = Application.Current.TryFindResource(key);

                        // The accent thickness and the inset of the tab strip are numbers, not colours, and the styles of the find bar are the DarkUI styles that its keys map to.
                        if (resource is double or Thickness or Style)
                            continue;

                        Assert.IsInstanceOfType(resource, typeof(SolidColorBrush), $"{theme}: {key} is not a brush.");
                    }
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
    public void Install_MapsTheStyleKeysOfTheFindBarToTheStylesOfDarkUIOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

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
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void Install_MapsTheWindowStyleOfTheModalHostToTheWindowStyleOfDarkUIOnEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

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
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void Install_FollowsTheNextPaletteSwapWithoutReinstalling()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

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
                    AssertBrushIsToken(EditorAvalonDockResourceKeys.EditorAvalonDockPresenterTabBackgroundHover, "Color_Control_Background", theme);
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
    public void Install_ReplacesItsDictionaryInsteadOfStackingCopies()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                int before = CountBridgeDictionaries();

                ThemeManager.Apply(Theme.Light);
                ThemeManager.Apply(Theme.Black);
                ThemeManager.Apply(Theme.Dark);

                Assert.AreEqual(1, before);
                Assert.AreEqual(1, CountBridgeDictionaries());
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
            }
        });
    }

    [TestMethod]
    public void Uninstall_StopsFollowingTheTheme()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();
            NickelonyThemeBridge.Uninstall();

            ThemeManager.Apply(Theme.Light);
            ThemeManager.Apply(Theme.Dark);

            Assert.IsNull(NickelonyThemeBridge.Current);
            Assert.AreEqual(0, CountBridgeDictionaries());
        });
    }

    [TestMethod]
    public void BridgeSource_FixesNoColour()
    {
        string path = Path.Combine(FindRepositoryRoot(), "TombLib", "TombLib.Workbench.Wpf", "Theming", "NickelonyThemeBridge.xaml");
        string xaml = File.ReadAllText(path);

        // Transparent is the one literal a border may keep. A hex colour, a named colour or an opacity constant would not follow the palette. The two exceptions are the
        // defaults of the error and warning colours of the editor theme (a theme writes those keys itself and wins): a brush that follows the palette cannot be frozen, and
        // the theme applier restores the previous value of a key from whatever thread disposes it.
        string withoutThemeDefaults = Regex.Replace(xaml, "<SolidColorBrush x:Key=\"\\{x:Static editor:EditorResourceKeys\\.DiagnosticsRenderer(Error|Warning)Brush\\}\"[^>]*/>", string.Empty);
        MatchCollection fixedColours = Regex.Matches(withoutThemeDefaults, "Color=\"(?!\\{DynamicResource|Transparent)[^\"]*\"");
        MatchCollection fixedOpacities = Regex.Matches(xaml, "Opacity=\"(?!\\{DynamicResource)[^\"]*\"");

        Assert.AreEqual(0, fixedColours.Count, "Fixed colours: " + string.Join(", ", fixedColours.Select(static match => match.Value)));
        Assert.AreEqual(0, fixedOpacities.Count, "Fixed opacities: " + string.Join(", ", fixedOpacities.Select(static match => match.Value)));
    }

    private static int CountBridgeDictionaries()
        => Application.Current.Resources.MergedDictionaries.Count(static dictionary => dictionary.Source == NickelonyThemeBridge.DictionaryUri);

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
