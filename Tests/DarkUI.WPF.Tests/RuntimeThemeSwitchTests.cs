using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;
using DarkUI.WPF.AvalonDock;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A theme switch reaches live elements: the colours that are drawn follow Dark, then Light, then Dark again (review 1, finding B1). It
/// guards the applier of phase R3c, which replaces the palette files by one detached dictionary: a brush that is merged once is not
/// re-evaluated when only its colour changes, so the test reads the brushes that the visual tree draws with, not the resource lookup.
/// </summary>
/// <remarks>
/// The DataGrid rows (alternation, selection) and the AvalonDock palette follow a switch through <see cref="ThemeManager.Apply(ThemeDefinition)"/> as
/// well (review 3, M1): a row used to take its fill from a visual state storyboard, which keeps the brush that it resolved when it started.
///
/// Not covered here, because the test project references DarkUI.WPF alone: the TombLib.Workbench.Wpf bridge keys and an ElementHost root
/// (HostedThemeRoots).
/// </remarks>
[TestClass]
public class RuntimeThemeSwitchTests
{
    // The values of Color_Button_Background, Color_Control_Background and Color_Selection_Inactive on Dark (DarkColors.xaml) and on Light (the Light theme file, R7).
    private static readonly Dictionary<Theme, (Color Button, Color Control, Color SelectionLostFocus)> s_expected = new()
    {
        [Theme.Dark] = (Color.FromRgb(0x45, 0x49, 0x4A), Color.FromRgb(0x45, 0x49, 0x4A), Color.FromRgb(0x5C, 0x5C, 0x5C)),
        [Theme.Light] = (Color.FromRgb(0xE5, 0xE5, 0xE5), Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xE4, 0xE6, 0xF1))
    };

    [TestMethod]
    public void SwitchingDarkLightDark_RepaintsALiveWindow()
    {
        DarkUiTestHost.Run(() =>
        {
            var button = new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle), Width = 80, Height = 24 };
            var list = new ListBox { Width = 120, Height = 60 };
            var alias = new Border { Width = 40, Height = 20 };

            list.Items.Add("One");
            list.Items.Add("Two");
            list.SelectedIndex = 0;
            alias.SetResourceReference(Border.BackgroundProperty, "Brush_Background_ClickableControl");

            var panel = new StackPanel();

            panel.Children.Add(button);
            panel.Children.Add(list);
            panel.Children.Add(alias);

            var window = new Window
            {
                Content = panel,
                Width = 300,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            try
            {
                window.Show();

                foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.Dark })
                {
                    ThemeManager.Apply(theme);
                    window.UpdateLayout();
                    ElementKit.Settle();

                    (Color buttonFace, Color control, Color selectionLostFocus) = s_expected[theme];

                    Assert.AreEqual(buttonFace, DrawnBackground(ElementKit.FindRequired<Border>(button)), $"Button, {theme}");
                    Assert.AreEqual(control, DrawnBackground(alias), $"Old alias key, {theme}");
                    Assert.AreEqual(
                        selectionLostFocus,
                        DrawnBackground(ElementKit.FindRequired<Border>((ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0))),
                        $"Selected ListBox item, {theme}");
                }
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void SwitchingDarkLightDark_RepaintsTheStatusFaceAndFrameOfALiveInput()
    {
        DarkUiTestHost.Run(() =>
        {
            var box = new TextBox();
            var window = CreateWindow(box);

            Status.SetSeverity(box, StatusSeverity.Error);

            try
            {
                window.Show();

                foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.Dark })
                {
                    ThemeManager.Apply(theme);
                    window.UpdateLayout();
                    ElementKit.Settle();

                    var chrome = ElementKit.FindRequiredPart<ControlChrome>(box, "Chrome");
                    var definition = ThemeDefinition.FromBuiltIn(theme);

                    Assert.AreEqual(definition.Colors["Color_Status_Error_Background"], ElementKit.ColorOf(chrome.Background), $"face, {theme}");
                    Assert.AreEqual(definition.Colors["Color_Status_Error_Border"], ElementKit.ColorOf(chrome.BorderBrush), $"frame, {theme}");
                }
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void SwitchingDarkLightDark_RepaintsTheBadgeAndTheSelectionMarqueeOfALiveWindow()
    {
        DarkUiTestHost.Run(() =>
        {
            var badge = new Badge { Content = "3" };
            var marquee = new Border { Style = ElementKit.FindStyle("SelectionMarquee"), Width = 60, Height = 30 };
            var window = CreateWindow(new StackPanel { Children = { badge, marquee } });

            try
            {
                window.Show();

                foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.Dark })
                {
                    ThemeManager.Apply(theme);
                    window.UpdateLayout();
                    ElementKit.Settle();

                    var definition = ThemeDefinition.FromBuiltIn(theme);
                    var face = FindRequired<ControlChrome>(badge);
                    var text = FindRequired<TextBlock>(badge);

                    Assert.AreEqual(definition.Colors["Color_Badge_Background"], ElementKit.ColorOf(face.Background), $"badge face, {theme}");
                    Assert.AreEqual(definition.Colors["Color_Badge_Text"], ElementKit.ColorOf(text.Foreground), $"badge text, {theme}");
                    Assert.AreEqual(definition.Colors["Color_Overlay_Marquee"], ElementKit.ColorOf(marquee.Background), $"marquee veil, {theme}");
                    Assert.AreEqual(definition.Colors["Color_Focus"], ElementKit.ColorOf(marquee.BorderBrush), $"marquee frame, {theme}");
                }
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void SwitchingThroughAThemeDefinition_RepaintsADataGridAndTheDock()
    {
        var sample = ThemeResolver.Resolve(
            "Sample",
            VsCodeThemeKind.Light,
            new Dictionary<string, Color>(),
            new Dictionary<string, Color>
            {
                ["Color_Surface"] = Color.FromRgb(0x20, 0x40, 0x60),
                ["Color_Surface_Header"] = Color.FromRgb(0x30, 0x60, 0x90),
                ["Color_Selection_Inactive"] = Color.FromRgb(0x90, 0x30, 0x30),
                ["Color_Control_Background_Disabled"] = Color.FromRgb(0x30, 0x90, 0x30)
            });

        DarkUiTestHost.Run(() =>
        {
            DataGrid grid = CreateGrid(isEnabled: true);
            DataGrid disabledGrid = CreateGrid(isEnabled: false);
            var manager = new DockingManager { Theme = new DarkUIDockTheme(), Layout = CreateDockLayout() };
            var panel = new StackPanel();

            panel.Children.Add(grid);
            panel.Children.Add(disabledGrid);
            panel.Children.Add(manager);

            var window = CreateWindow(panel);

            try
            {
                window.Show();

                // Dark, then a theme of another kind with its own colours, then Dark again, then each built-in theme through its definition.
                var steps = new List<(string Name, Action Apply)>
                {
                    ("Dark", () => ThemeManager.Apply(Theme.Dark)),
                    ("Sample", () => ThemeManager.Apply(sample)),
                    ("Dark again", () => ThemeManager.Apply(Theme.Dark)),
                    ("Light definition", () => ThemeManager.Apply(ThemeDefinition.FromBuiltIn(Theme.Light))),
                    ("Dark definition", () => ThemeManager.Apply(ThemeDefinition.FromBuiltIn(Theme.Dark)))
                };

                var seen = new HashSet<Color>();

                foreach ((string name, Action apply) in steps)
                {
                    apply();
                    window.UpdateLayout();
                    ElementKit.Settle();

                    Color header = ResourceColor("Color_Surface_Header");

                    seen.Add(header);

                    DataGridRow[] rows = [.. ElementKit.Descendants(grid).OfType<DataGridRow>()];

                    Assert.AreEqual(3, rows.Length, name);
                    Assert.AreEqual(ResourceColor("Color_Surface"), DrawnBackground(manager), $"Dock background, {name}");
                    Assert.AreEqual(header, DrawnBackground(FindRequired<AnchorablePaneTitle>(manager)), $"Dock tool window caption, {name}");
                    Assert.AreEqual(ResourceColor("Color_List_Background_Alternate"), ChromeBackground(rows[1]), $"Alternating row, {name}");
                    Assert.AreEqual(ResourceColor("Color_Selection_Inactive"), ChromeBackground(rows[0]), $"Selected row, {name}");
                    Assert.AreEqual(
                        ResourceColor("Color_Control_Background_Disabled"),
                        DrawnBackground(FindRequired<Border>(disabledGrid, border => border.Name == "border")),
                        $"Disabled grid, {name}");
                }

                Assert.IsTrue(seen.Count >= 3, "The steps must draw different colours, or the test proves nothing.");
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void ApplyingADefinition_KeepsItsOwnName_NotTheNameOfItsBaseTheme()
    {
        var sample = ThemeResolver.Resolve("My Theme", VsCodeThemeKind.Light, new Dictionary<string, Color>(), new Dictionary<string, Color>());
        ThemeDefinition? announced = null;

        void OnThemeDefinitionChanged(ThemeDefinition definition) => announced = definition;

        DarkUiTestHost.Run(() =>
        {
            ThemeManager.ThemeDefinitionChanged += OnThemeDefinitionChanged;

            try
            {
                ThemeManager.Apply(sample);

                Assert.AreSame(sample, ThemeManager.Current);
                Assert.AreSame(sample, announced);
                Assert.AreEqual("My Theme", ThemeManager.Current.Name);
                Assert.AreEqual(Theme.Light, Defaults.CurrentTheme, "The base theme still drives the old consumers.");

                ThemeManager.Apply(Theme.Black);

                Assert.AreEqual("Black", ThemeManager.Current.Name);
                Assert.AreEqual(Theme.Black, ThemeManager.Current.BaseTheme);
                Assert.AreEqual("Black", announced?.Name);
            }
            finally
            {
                ThemeManager.ThemeDefinitionChanged -= OnThemeDefinitionChanged;
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private sealed record GridRow(string First);

    private static DataGrid CreateGrid(bool isEnabled)
    {
        var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, Width = 160, Height = 90, IsEnabled = isEnabled };

        grid.Columns.Add(new DataGridTextColumn { Header = "A", Binding = new Binding(nameof(GridRow.First)), Width = 60 });
        grid.ItemsSource = new[] { new GridRow("a"), new GridRow("b"), new GridRow("c") };
        grid.SelectedIndex = 0;

        return grid;
    }

    private static LayoutRoot CreateDockLayout()
    {
        var pane = new LayoutAnchorablePane();

        pane.Children.Add(new LayoutAnchorable { Title = "Tool", Content = new TextBlock { Text = "Tool" } });

        var panel = new LayoutPanel();

        panel.Children.Add(pane);

        return new LayoutRoot { RootPanel = panel };
    }

    private static Window CreateWindow(object content)
        => new()
        {
            Content = content,
            Width = 300,
            Height = 500,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

    private static T FindRequired<T>(DependencyObject root, Func<T, bool>? predicate = null)
        where T : DependencyObject
    {
        var found = ElementKit.FindFirst(root, predicate);

        Assert.IsNotNull(found, $"{typeof(T).Name} was not found.");

        return found;
    }

    private static Color ResourceColor(string key)
        => (Color)Application.Current.Resources[key];

    private static Color ChromeBackground(DataGridRow row)
        => ((SolidColorBrush)FindRequired<ControlChrome>(row).Background).Color;

    private static Color DrawnBackground(Border border)
        => ((SolidColorBrush)border.Background).Color;

    private static Color DrawnBackground(Control control)
        => ((SolidColorBrush)control.Background).Color;
}
