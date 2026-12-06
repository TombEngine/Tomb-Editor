using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The text rendering of a theme (the <c>textRendering</c> member of the <c>darkui</c> object) reaches the roots that DarkUI.WPF ships: the window style, the
/// content of a popup (the drop-downs of the combo boxes, the submenus), the context menu, the tool tip and the AvalonDock floating windows. The styles read
/// <c>Text_RenderingMode</c>, <c>Text_FormattingMode</c> and <c>Text_FontFamily</c> with DynamicResource, so a runtime theme switch restores the defaults.
/// </summary>
[TestClass]
public class TextRenderingTests
{
    private const string DockStylesFile = "DarkUI/DarkUI.WPF/Styles/AvalonDock/Theme.xaml";

    private static readonly XNamespace s_presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    private static readonly Dictionary<string, Color> s_none = [];

    private static readonly FontFamily ClassicFont = new("Tahoma");

    [TestMethod]
    [DataRow(ThemeTextRendering.Auto, TextRenderingMode.Auto, TextFormattingMode.Ideal)]
    [DataRow(ThemeTextRendering.Grayscale, TextRenderingMode.Grayscale, TextFormattingMode.Ideal)]
    [DataRow(ThemeTextRendering.ClearType, TextRenderingMode.ClearType, TextFormattingMode.Ideal)]
    [DataRow(ThemeTextRendering.Aliased, TextRenderingMode.Aliased, TextFormattingMode.Display)]
    public void TheDictionary_HoldsTheModesOfTheSetting(ThemeTextRendering rendering, TextRenderingMode mode, TextFormattingMode formatting)
    {
        var dictionary = ThemeDictionaryBuilder.Build(Sample(rendering));

        Assert.AreEqual(mode, dictionary[ThemeDictionaryBuilder.TextRenderingModeKey]);
        Assert.AreEqual(formatting, dictionary[ThemeDictionaryBuilder.TextFormattingModeKey]);
        Assert.IsInstanceOfType(dictionary[ThemeDictionaryBuilder.TextFontFamilyKey], typeof(FontFamily));
    }

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.Light)]
    public void TheBuiltInThemesButClassic_RenderTheTextAsAuto_InTheSystemFont(Theme theme)
    {
        var dictionary = ThemeDictionaryBuilder.Build(theme);

        Assert.AreEqual(ThemeTextRendering.Auto, ThemeDefinition.FromBuiltIn(theme).TextRendering);
        Assert.AreEqual(TextRenderingMode.Auto, dictionary[ThemeDictionaryBuilder.TextRenderingModeKey]);
        Assert.AreEqual(TextFormattingMode.Ideal, dictionary[ThemeDictionaryBuilder.TextFormattingModeKey]);
        Assert.AreEqual(SystemFonts.MessageFontFamily, dictionary[ThemeDictionaryBuilder.TextFontFamilyKey]);
    }

    [TestMethod]
    public void Classic_RendersTheTextAliasedInTahoma_WhetherItIsAppliedAsAThemeOrAsADefinition()
    {
        foreach (var dictionary in new[] { ThemeDictionaryBuilder.Build(Theme.WinRoomEdit), ThemeDictionaryBuilder.Build(ThemeDefinition.FromBuiltIn(Theme.WinRoomEdit)) })
        {
            Assert.AreEqual(TextRenderingMode.Aliased, dictionary[ThemeDictionaryBuilder.TextRenderingModeKey]);
            Assert.AreEqual(TextFormattingMode.Display, dictionary[ThemeDictionaryBuilder.TextFormattingModeKey]);
            Assert.AreEqual(ClassicFont, dictionary[ThemeDictionaryBuilder.TextFontFamilyKey]);
        }

        Assert.AreEqual(ThemeTextRendering.Aliased, ThemeDefinition.FromBuiltIn(Theme.WinRoomEdit).TextRendering);
    }

    [TestMethod]
    public void TheRoots_AreAliasedOnClassic_AndNotOnTheOtherBuiltInThemes()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(Theme.Dark);

                var live = LiveRoots.Create();

                try
                {
                    foreach (Theme theme in new[] { Theme.WinRoomEdit, Theme.Dark, Theme.WinRoomEdit, Theme.Light, Theme.WinRoomEdit, Theme.Black, Theme.Dark })
                    {
                        ThemeManager.Apply(theme);

                        if (theme == Theme.WinRoomEdit)
                            AssertRoots(live, TextRenderingMode.Aliased, TextFormattingMode.Display, ClassicFont, "Classic");
                        else
                            AssertRoots(live, TextRenderingMode.Auto, TextFormattingMode.Ideal, SystemFonts.MessageFontFamily, theme.ToString());
                    }
                }
                finally
                {
                    live.Dispose();
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void ClassicText_HasOnlyTheTextColourAndTheBackgroundColour_AndDarkTextHasGreyFringes()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(Theme.WinRoomEdit);

                int classic = CountColours();

                ThemeManager.Apply(Theme.Dark);

                int dark = CountColours();

                Assert.AreEqual(2, classic, "Aliased text has pixels that are fully on or fully off.");
                Assert.IsTrue(dark > 2, $"Dark text is anti-aliased ({dark} colours).");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void EveryRootStyle_TakesTheModesOfTheTheme_AndASwitchRestoresTheDefaults()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(Sample(ThemeTextRendering.Aliased));

                var live = LiveRoots.Create();

                try
                {
                    AssertRoots(live, TextRenderingMode.Aliased, TextFormattingMode.Display, SystemFonts.MessageFontFamily, "aliased theme");

                    ThemeManager.Apply(Theme.Dark);

                    AssertRoots(live, TextRenderingMode.Auto, TextFormattingMode.Ideal, SystemFonts.MessageFontFamily, "Dark after the switch");

                    ThemeManager.Apply(Sample(ThemeTextRendering.Grayscale));

                    AssertRoots(live, TextRenderingMode.Grayscale, TextFormattingMode.Ideal, SystemFonts.MessageFontFamily, "grayscale theme");

                    ThemeManager.Apply(Theme.Dark);

                    AssertRoots(live, TextRenderingMode.Auto, TextFormattingMode.Ideal, SystemFonts.MessageFontFamily, "Dark again");
                }
                finally
                {
                    live.Dispose();
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    [DataRow("LayoutDocumentFloatingWindowControl")]
    [DataRow("LayoutAnchorableFloatingWindowControl")]
    public void TheFloatingWindowStyles_SetTheModesFromTheTheme(string type)
        => AssertSetsTheModes(DockStyle(type), type);

    [TestMethod]
    public void TheAutoHideTab_FollowsTheFormattingModeOfTheTheme()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                var dock = new ResourceDictionary { Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Styles/AvalonDock/Theme.xaml") };
                var template = (ControlTemplate)dock["AvalonDockThemeVs2013AnchorTemplate"];

                foreach (var (theme, formatting) in new[] { (Theme.WinRoomEdit, TextFormattingMode.Display), (Theme.Dark, TextFormattingMode.Ideal), (Theme.WinRoomEdit, TextFormattingMode.Display) })
                {
                    ThemeManager.Apply(theme);

                    var tab = (Border)template.LoadContent();

                    Assert.AreEqual(formatting, TextOptions.GetTextFormattingMode(tab), theme.ToString());
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheAutoHidePaneStyle_SetsTheModesFromTheTheme_BecauseThePaneIsTheRootOfItsWindow()
    {
        // The pane is hosted in a window of its own: the setters belong to the style of the pane, not to the auto-hide control.
        var autoHide = DockStyle("LayoutAutoHideWindowControl");
        var pane = autoHide.Descendants(s_presentation + "Style").Single(style => ((string?)style.Attribute("TargetType") ?? string.Empty).EndsWith("LayoutAnchorableControl", StringComparison.Ordinal));

        AssertSetsTheModes(pane, "LayoutAnchorableControl in LayoutAutoHideWindowControl");
    }

    private static XElement DockStyle(string type)
    {
        string path = Path.Combine(RepoPaths.Root, DockStylesFile.Replace('/', Path.DirectorySeparatorChar));

        return XDocument.Load(path).Descendants(s_presentation + "Style")
            .Single(element => ((string?)element.Attribute("TargetType") ?? string.Empty).EndsWith(":" + type + "}", StringComparison.Ordinal)
                && element.Parent?.Name.LocalName == "ResourceDictionary");
    }

    private static void AssertSetsTheModes(XElement style, string name)
    {
        string[] setters = [.. style.Elements(s_presentation + "Setter").Select(static setter => $"{(string?)setter.Attribute("Property")}={(string?)setter.Attribute("Value")}")];

        CollectionAssert.IsSubsetOf(
            new[]
            {
                "TextOptions.TextRenderingMode={DynamicResource Text_RenderingMode}",
                "TextOptions.TextFormattingMode={DynamicResource Text_FormattingMode}"
            },
            setters,
            name);
    }

    // Draws a line of black text on a white face inside a window of the applied theme and counts the colours inside the face.
    private static int CountColours()
    {
        var text = new TextBlock { Text = "Classic text 1234 gjpqy", Foreground = Brushes.Black, Margin = new Thickness(4) };
        var face = new Border { Background = Brushes.White, Child = text, SnapsToDevicePixels = true, UseLayoutRounding = true };
        var window = new Window
        {
            Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
            Content = face,
            Width = 260,
            Height = 120,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        try
        {
            window.Show();
            window.UpdateLayout();

            // The window is drawn as a whole, because the mode of a root applies to what is drawn from that root: drawing only the face would ignore it.
            int width = (int)Math.Ceiling(window.ActualWidth);
            int height = (int)Math.Ceiling(window.ActualHeight);
            var bitmap = new RenderTargetBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32);

            bitmap.Render(window);

            byte[] pixels = ImageFiles.ReadPixels(bitmap);
            var origin = face.TranslatePoint(new Point(0, 0), window);
            int left = (int)Math.Round(origin.X);
            int top = (int)Math.Round(origin.Y);
            var colours = new HashSet<int>();

            for (int y = top; y < top + (int)face.ActualHeight; y++)
            {
                for (int x = left; x < left + (int)face.ActualWidth; x++)
                    colours.Add(BitConverter.ToInt32(pixels, ((y * width) + x) * 4));
            }

            return colours.Count;
        }
        finally
        {
            window.Close();
        }
    }

    private static ThemeDefinition Sample(ThemeTextRendering rendering)
        => ThemeResolver.Resolve("Sample", VsCodeThemeKind.Dark, s_none, s_none, [], TokenTable.Instance, rendering);

    private static void AssertRoots(LiveRoots live, TextRenderingMode mode, TextFormattingMode formatting, FontFamily family, string step)
    {
        var fresh = new List<(string Name, FrameworkElement Element)>();
        var menu = new ContextMenu();
        var tip = new ToolTip { Content = "Tip" };

        // These are not in a tree that a switch can reach, so each step creates them again.
        using var toolbox = new FloatingToolbox((FrameworkElement)live.Window.Content, new TextBlock { Text = "Tools" });

        menu.Items.Add(new MenuItem { Header = "Item" });
        fresh.Add(("ContextMenu", menu));
        fresh.Add(("ToolTip", tip));
        fresh.Add(("FloatingToolbox", (FrameworkElement)toolbox.Child));

        foreach ((_, FrameworkElement element) in fresh.Take(2))
        {
            element.Measure(new Size(160, 80));
            element.Arrange(new Rect(0, 0, 160, 80));
            element.UpdateLayout();
        }

        live.Window.UpdateLayout();
        ElementKit.Settle();

        foreach ((string name, FrameworkElement element) in live.Roots.Concat(fresh))
        {
            Assert.AreEqual(mode, TextOptions.GetTextRenderingMode(element), $"{name}, rendering, {step}");
            Assert.AreEqual(formatting, TextOptions.GetTextFormattingMode(element), $"{name}, formatting, {step}");
            Assert.AreEqual(family, TextElement.GetFontFamily(element), $"{name}, font family, {step}");

            // WPF draws a root with the mode that is set on the root itself: a value that the root only inherits is not applied to its own window.
            foreach (DependencyProperty property in new[] { TextOptions.TextRenderingModeProperty, TextOptions.TextFormattingModeProperty })
            {
                var source = DependencyPropertyHelper.GetValueSource(element, property).BaseValueSource;

                Assert.IsTrue(source is not (BaseValueSource.Inherited or BaseValueSource.Default or BaseValueSource.Unknown), $"{name}, {property.Name} comes from {source}, not from the style or template of the root, {step}");
            }
        }
    }

    // A shown window with the controls whose popups are roots. The elements that the assertions read are the root of each popup.
    private sealed class LiveRoots : IDisposable
    {
        private LiveRoots(Window window, List<(string Name, FrameworkElement Element)> roots)
        {
            Window = window;
            Roots = roots;
        }

        public Window Window { get; }

        public List<(string Name, FrameworkElement Element)> Roots { get; }

        public static LiveRoots Create()
        {
            var combo = new ComboBox { ItemsSource = new[] { "One", "Two" } };
            var searchable = new SearchableComboBox { ItemsSource = new[] { "One", "Two" } };
            var inner = new MenuItem { Header = "Inner" };
            var sub = new MenuItem { Header = "Sub" };
            var top = new MenuItem { Header = "Top" };
            var menu = new Menu();

            sub.Items.Add(inner);
            top.Items.Add(sub);
            top.Items.Add(new MenuItem { Header = "Other" });
            menu.Items.Add(top);

            var panel = new StackPanel { Children = { menu, combo, searchable } };
            var window = new Window
            {
                Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
                Content = panel,
                Width = 300,
                Height = 400,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            window.Show();
            window.UpdateLayout();

            combo.IsDropDownOpen = true;
            searchable.IsDropDownOpen = true;
            top.IsSubmenuOpen = true;
            window.UpdateLayout();
            ElementKit.Settle();

            var subItem = (MenuItem)top.ItemContainerGenerator.ContainerFromIndex(0);

            subItem.IsSubmenuOpen = true;
            window.UpdateLayout();
            ElementKit.Settle();

            var roots = new List<(string, FrameworkElement)>
            {
                ("Window", window),
                ("ComboBox popup", PopupChild(combo)),
                ("SearchableComboBox popup", PopupChild(searchable)),
                ("Menu submenu popup", PopupChild(top)),
                ("MenuItem submenu popup", PopupChild(subItem))
            };

            return new LiveRoots(window, roots);
        }

        public void Dispose()
            => Window.Close();

        private static FrameworkElement PopupChild(Control owner)
        {
            var popup = ElementKit.Descendants(owner).OfType<Popup>().First();

            return (FrameworkElement)popup.Child;
        }
    }
}
