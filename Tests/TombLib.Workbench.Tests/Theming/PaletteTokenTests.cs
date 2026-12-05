using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.Dictionaries;
using TestSupport;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Theming;

[TestClass]
public class PaletteTokenTests
{
    private static readonly Theme[] s_themes = [Theme.Dark, Theme.Black, Theme.Light, Theme.WinRoomEdit];

    private static readonly string[] s_newTokens =
    [
        "Color_Text_Error",
        "Color_Text_Info",
        "Color_Text_Muted",
        "Color_Text_Warning",
        "Color_Text_Highlight",
        "Color_Background_TextControl",
        "Brush_Text_Error",
        "Brush_Text_Info",
        "Brush_Text_Muted",
        "Brush_Text_Warning",
        "Brush_Text_Highlight",
        "Brush_Background_TextControl",
        "Opacity_Icon"
    ];

    [TestMethod]
    public void EveryPalette_HasEveryToken()
    {
        WpfTestHost.Run(() =>
        {
            Dictionary<Theme, HashSet<string>> keys = s_themes.ToDictionary(static theme => theme, static theme => ReadTokenKeys(LoadPalette(theme)));
            HashSet<string> union = [.. keys.Values.SelectMany(static set => set)];

            foreach (Theme theme in s_themes)
            {
                string[] missing = [.. union.Where(key => !keys[theme].Contains(key)).Order(StringComparer.Ordinal)];

                Assert.AreEqual(0, missing.Length, $"{theme} lacks: {string.Join(", ", missing)}");
            }
        });
    }

    [TestMethod]
    public void OnlyClassic_MakesTheOpenMenuHeaderTextFollowItsForeground()
    {
        WpfTestHost.Run(() =>
        {
            // Classic has a black highlight, where the implicit TextBlock style left the open header black on black. The other palettes
            // keep the text colour they always had.
            foreach (Theme theme in s_themes)
            {
                ResourceDictionary palette = LoadPalette(theme);

                Assert.AreEqual(theme == Theme.WinRoomEdit, (bool)FindInTree(palette, "Flag_MenuHeaderTextFollowsForeground")!, theme.ToString());
            }
        });
    }

    [TestMethod]
    public void EveryPalette_DefinesTheBridgeTokens()
    {
        WpfTestHost.Run(() =>
        {
            foreach (Theme theme in s_themes)
            {
                HashSet<string> keys = ReadTokenKeys(LoadPalette(theme));

                foreach (string token in s_newTokens)
                    Assert.IsTrue(keys.Contains(token), $"{theme} lacks {token}.");
            }
        });
    }

    [TestMethod]
    public void TextControlBackground_KeepsTheValueOfEveryPalette()
    {
        WpfTestHost.Run(() =>
        {
            (Theme Theme, Color Expected)[] expected =
            [
                (Theme.Dark, Color.FromRgb(0x45, 0x49, 0x4A)),
                (Theme.Black, Color.FromRgb(0x16, 0x16, 0x16)),
                (Theme.Light, Colors.White),
                (Theme.WinRoomEdit, Colors.White)
            ];

            foreach ((Theme theme, Color color) in expected)
            {
                ThemeManager.Apply(theme);

                var brush = (SolidColorBrush)Application.Current.FindResource("Brush_Background_TextControl");

                Assert.AreEqual(color, brush.Color, $"{theme} text control background.");
            }

            ThemeManager.Apply(Theme.Dark);
        });
    }

    [TestMethod]
    public void ClassicHover_IsVisible()
    {
        WpfTestHost.Run(() =>
        {
            ResourceDictionary classic = LoadPalette(Theme.WinRoomEdit);

            Assert.AreNotEqual((byte)0, ((Color)classic["Color_HoveredHighlight"]).A, "The hover colour of Classic is transparent.");
            Assert.IsTrue((double)classic["Opacity_HoveredHighlight"] > 0.0, "The hover opacity of Classic is zero.");
        });
    }

    [TestMethod]
    public void ErrorMutedAndInfoText_AreMeasuredOnTheBackgroundOfEveryPalette()
    {
        WpfTestHost.Run(() =>
        {
            foreach (Theme theme in s_themes)
            {
                ResourceDictionary palette = LoadPalette(theme);
                var background = (Color)palette["Color_Background"];

                foreach (string token in new[] { "Color_Text_Error", "Color_Text_Muted", "Color_Text_Info" })
                {
                    Assert.IsInstanceOfType(palette[token], typeof(Color), $"{theme} does not define {token}.");

                    // The contrast is guidance, not a gate (decision O3): it goes to the report.
                    double ratio = ThemeTestKit.ContrastRatio((Color)palette[token], background);

                    ContrastReport.Record("PaletteToken", $"{token} on Color_Background", theme.ToString(), $"{palette[token]} on {background}", ratio, ContrastReport.Secondary);
                }
            }
        });
    }

    [TestMethod]
    public void TextBlockForeground_FollowsTheContainerOnlyWhenAsked()
    {
        WpfTestHost.Run(() =>
        {
            ThemeManager.Apply(Theme.Dark);

            var plainText = new TextBlock { Text = "plain" };
            var followingText = new TextBlock { Text = "follows" };

            TextBlockForeground.SetInherit(followingText, true);

            var row = new StackPanel();
            var container = new ContentControl { Foreground = Brushes.Red, Content = row };

            row.Children.Add(plainText);
            row.Children.Add(followingText);

            var window = new Window { Content = container, ShowActivated = false, Width = 100, Height = 100 };

            try
            {
                window.Show();
                container.UpdateLayout();

                var defaultText = (SolidColorBrush)Application.Current.FindResource("Brush_Text");

                Assert.AreEqual(defaultText.Color, ((SolidColorBrush)plainText.Foreground).Color, "Text that does not ask keeps the DarkUI colour.");
                Assert.AreEqual(Colors.Red, ((SolidColorBrush)followingText.Foreground).Color, "Text that asks takes the foreground of its control.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    private static object? FindInTree(ResourceDictionary dictionary, string key)
    {
        if (dictionary.Contains(key))
            return dictionary[key];

        foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
        {
            if (FindInTree(merged, key) is { } found)
                return found;
        }

        return null;
    }

    private static HashSet<string> ReadTokenKeys(ResourceDictionary palette)
    {
        HashSet<string> keys = [];

        CollectKeys(palette, keys);

        // The classic dictionary keeps the Win95 title bar colours to itself.
        keys.RemoveWhere(static key => key.StartsWith("Color_TitleBar", StringComparison.Ordinal));

        return keys;
    }

    private static void CollectKeys(ResourceDictionary dictionary, HashSet<string> keys)
    {
        foreach (object key in dictionary.Keys)
        {
            if (key is string text && IsTokenName(text))
                keys.Add(text);
        }

        foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
            CollectKeys(merged, keys);
    }

    private static bool IsTokenName(string name)
        => name.StartsWith("Color_", StringComparison.Ordinal)
            || name.StartsWith("Brush_", StringComparison.Ordinal)
            || name.StartsWith("Opacity_", StringComparison.Ordinal)
            || name.StartsWith("DropShadow_", StringComparison.Ordinal)
            || name.StartsWith("Flag_", StringComparison.Ordinal);

    private static ResourceDictionary LoadPalette(Theme theme)
    {
        return theme switch
        {
            Theme.Dark => new DarkColors(),
            Theme.Black => new ResourceDictionary { Source = Pack("Dictionaries/BlackColors.xaml") },
            Theme.Light => new ResourceDictionary { Source = Pack("Dictionaries/LightColors.xaml") },
            _ => new ResourceDictionary { Source = Pack("ClassicRoomEdit/ClassicColors.xaml") }
        };
    }

    private static Uri Pack(string path)
        => new($"pack://application:,,,/DarkUI.WPF;component/{path}", UriKind.Absolute);
}
