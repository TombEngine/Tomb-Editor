using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A theme switch reaches live elements: the colours that are drawn follow Dark, then Light, then Dark again (review 1, finding B1). It
/// guards the applier of phase R3c, which replaces the palette files by one detached dictionary: a brush that is merged once is not
/// re-evaluated when only its colour changes, so the test reads the brushes that the visual tree draws with, not the resource lookup.
/// </summary>
/// <remarks>
/// Not covered here, because the test project references DarkUI.WPF alone: the TombLib.Workbench.Wpf bridge keys and an ElementHost root
/// (HostedThemeRoots).
/// </remarks>
[TestClass]
public class RuntimeThemeSwitchTests
{
    // The values of Color_Control_Background and Color_Selection_Inactive on Dark (DarkColors.xaml) and on Light (the Light theme file, R7).
    private static readonly Dictionary<Theme, (Color Control, Color SelectionLostFocus)> s_expected = new()
    {
        [Theme.Dark] = (Color.FromRgb(0x45, 0x49, 0x4A), Color.FromRgb(0x5C, 0x5C, 0x5C)),
        [Theme.Light] = (Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0xE4, 0xE6, 0xF1))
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

                    (Color control, Color selectionLostFocus) = s_expected[theme];

                    Assert.AreEqual(control, DrawnBackground(ElementKit.FindFirst<Border>(button)!), $"Button, {theme}");
                    Assert.AreEqual(control, DrawnBackground(alias), $"Old alias key, {theme}");
                    Assert.AreEqual(
                        selectionLostFocus,
                        DrawnBackground(ElementKit.FindFirst<Border>((ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0))!),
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

    private static Color DrawnBackground(Border border)
        => ((SolidColorBrush)border.Background).Color;
}
