using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using Path = System.Windows.Shapes.Path;

namespace DarkUI.WPF.Tests;

/// <summary>
/// An icon of DarkUI has a name, and a host replaces it by defining the same name in the resources of the application, a window or a control. The templates read the name when they are drawn, so
/// the replacement also holds after a change of the theme, which swaps the palette in the resources of the application.
/// </summary>
[TestClass]
public class IconResourceTests
{
    private static readonly Geometry s_square = Freeze(Geometry.Parse("M 2,2 H 14 V 14 H 2 Z"));

    // The templates of the caption buttons, which are no geometries (Styles/Window.xaml).
    private static readonly string[] s_captionIcons = ["WindowMinimizeIcon", "WindowMaximizeIcon", "WindowRestoreIcon", "WindowCloseIcon"];

    private static readonly Uri s_definitions = new("pack://application:,,,/DarkUI.WPF;component/Dictionaries/PathDefinitions.xaml");

    [TestMethod]
    public void AnIconOfTheApplicationResources_ReplacesTheOneOfDarkUI_InEveryTemplate()
    {
        DarkUiTestHost.Run(() =>
        {
            ResourceDictionary resources = Application.Current.Resources;

            try
            {
                resources["SearchGlyph"] = s_square;
                resources["CloseMark"] = s_square;
                resources["SeverityWarningGlyph"] = s_square;
                resources["IconStrokeThickness"] = 2.0;

                var box = new SearchBox { Text = "a" };
                var bar = new InfoBar { Severity = StatusSeverity.Warning, Message = "m", IsClosable = true };

                using var shown = new ShownPanel(box, bar);

                foreach (Theme theme in new[] { Theme.Dark, Theme.Light })
                {
                    shown.Apply(theme);

                    AssertLineIcon(ElementKit.FindRequiredPart<Path>(box, "SearchIcon"), 2.0);
                    AssertLineIcon(ElementKit.FindRequired<Path>(ElementKit.FindRequiredPart(box, "PART_ClearButton")), 2.0);
                    AssertLineIcon(ElementKit.FindRequired<Path>(ElementKit.FindRequiredPart(bar, "PART_Close")), 2.0);
                    Assert.AreSame(s_square, ElementKit.FindRequiredPart<Path>(bar, "Glyph").Data);
                }
            }
            finally
            {
                foreach (string name in new[] { "SearchGlyph", "CloseMark", "SeverityWarningGlyph", "IconStrokeThickness" })
                    resources.Remove(name);

                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void AnIconOfAParentOrOfTheControl_ReplacesTheOneOfDarkUI_ThereOnly_AlsoAfterAThemeChange()
    {
        DarkUiTestHost.Run(() =>
        {
            var ofParent = new SearchBox();
            var ofControl = new SearchBox();
            var plain = new SearchBox();
            var parent = new Border { Child = ofParent };

            parent.Resources["SearchGlyph"] = s_square;
            ofControl.Resources["SearchGlyph"] = s_square;
            ofControl.Resources["IconStrokeThickness"] = 1.5;

            using var shown = new ShownPanel(parent, ofControl, plain);

            try
            {
                foreach (Theme theme in new[] { Theme.Dark, Theme.Light })
                {
                    shown.Apply(theme);

                    AssertLineIcon(ElementKit.FindRequiredPart<Path>(ofParent, "SearchIcon"), 1.0);
                    AssertLineIcon(ElementKit.FindRequiredPart<Path>(ofControl, "SearchIcon"), 1.5);

                    Path icon = ElementKit.FindRequiredPart<Path>(plain, "SearchIcon");

                    Assert.AreSame(Application.Current.FindResource("SearchGlyph"), icon.Data, "Another box keeps the icon of DarkUI.");
                    Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text_Muted")), ElementKit.ColorOf(icon.Stroke), "The icon has the color of the theme " + theme + ".");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void AnIconOfACaptionButton_IsReplacedByATemplateOfTheSameName()
    {
        DarkUiTestHost.Run(() =>
        {
            var window = new Window
            {
                Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            foreach (string name in s_captionIcons)
                window.Resources[name] = new ControlTemplate(typeof(Control)) { VisualTree = new FrameworkElementFactory(typeof(Ellipse)) };

            try
            {
                window.Show();
                window.UpdateLayout();

                foreach (string button in new[] { "btnMinimize", "btnRestore", "btnClose" })
                    Assert.IsNotNull(ElementKit.FindFirst<Ellipse>((DependencyObject)window.Template.FindName(button, window)), button);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void TheIconsOfTheDock_AreReplacedByTheApplication()
    {
        DarkUiTestHost.Run(() =>
        {
            var dock = new ResourceDictionary { Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Styles/AvalonDock/Theme.xaml") };

            // The theme of the dock is merged into the dock itself, so a name that it defines would win over the application.
            foreach (string name in DefinedNames(new ResourceDictionary { Source = s_definitions }))
                Assert.IsFalse(dock.Contains(name), name + " is defined by the theme of the dock.");
        });
    }

    [TestMethod]
    public void EveryIconName_IsInTheDocument()
    {
        string document = File.ReadAllText(System.IO.Path.Combine(RepoPaths.Root, "docs", "darkui-wpf.md"));

        string[] missing = DarkUiTestHost.Run(() => DefinedNames(new ResourceDictionary { Source = s_definitions }).Concat(s_captionIcons)
            .Where(name => !document.Contains($"`{name}`", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray());

        Assert.AreEqual(string.Empty, string.Join(", ", missing), "docs/darkui-wpf.md lists the names that a host can replace.");
    }

    private static IEnumerable<string> DefinedNames(ResourceDictionary dictionary)
        => dictionary.Keys.OfType<string>().Concat(dictionary.MergedDictionaries.SelectMany(DefinedNames));

    private static void AssertLineIcon(Path icon, double lineWidth)
    {
        Assert.AreSame(s_square, icon.Data);
        Assert.AreEqual(lineWidth, icon.StrokeThickness);
        Assert.IsNull(icon.Fill);
    }

    private static Geometry Freeze(Geometry geometry)
    {
        geometry.Freeze();

        return geometry;
    }

    /// <summary>Controls in a window outside the screen: only a window hears that the resources of the application changed.</summary>
    private sealed class ShownPanel : IDisposable
    {
        private readonly Window _window = new()
        {
            Width = 300,
            Height = 200,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        public ShownPanel(params UIElement[] elements)
        {
            var panel = new StackPanel();

            foreach (UIElement element in elements)
                panel.Children.Add(element);

            _window.Content = panel;
            _window.Show();
        }

        public void Apply(Theme theme)
        {
            ThemeManager.Apply(theme);
            ElementKit.Settle();
            _window.UpdateLayout();
        }

        public void Dispose()
            => _window.Close();
    }
}
