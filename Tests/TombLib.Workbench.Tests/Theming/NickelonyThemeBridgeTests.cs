using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using DarkUI.WPF;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.Editor.Wpf.FindReplace;
using Nickelony.Toolkit.MessageBox.Wpf;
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
    public void Install_MakesTheTextOfTheQuickPickAndTheFindBarFollowTheirRows()
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                foreach (Type type in new[] { typeof(QuickPickBox), typeof(FindBar) })
                {
                    var style = (Style)Application.Current.FindResource(type);

                    Assert.IsTrue(style.Setters.OfType<Setter>().Any(static setter => setter.Property == TextBlockForeground.InheritProperty), type.Name);
                }
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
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
                    AssertBrushIsToken(TreeListResourceKeys.TreeListRowElementForegroundSelected, "Color_Text_OnHighlight", theme);
                    AssertBrushIsToken(QuickPickResourceKeys.QuickPickBoxBackground, "Color_Background", theme);
                    AssertBrushIsToken(MessageBoxResourceKeys.MessageBoxContentErrorIconBrush, "Color_Text_Error", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarSummaryForegroundProblem, "Color_Text_Error", theme);
                    AssertBrushIsToken(TreeListResourceKeys.TreeListViewEditBackground, "Color_Background_TextControl", theme);
                    AssertBrushIsToken(EditorResourceKeys.FindBarInputBackground, "Color_Background_TextControl", theme);
                    AssertBrushIsToken(TreeListResourceKeys.TreeListViewEditMessageForegroundWarning, "Color_Text_Warning", theme);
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

        // Transparent is the one literal a border may keep. A hex colour, a named colour or an opacity constant would not follow the palette.
        MatchCollection fixedColours = Regex.Matches(xaml, "Color=\"(?!\\{DynamicResource|Transparent)[^\"]*\"");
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
