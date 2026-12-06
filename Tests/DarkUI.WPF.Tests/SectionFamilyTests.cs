using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The section family (R8 plan, C6): <c>SectionGroupBoxFlat</c>, <see cref="SectionHeader"/> and <c>GroupHeaderToggle</c>. The band is the header colour with a hairline under it, the
/// section takes the checked overlay while it is active, and the group header is a row of the list family with a chevron that turns.
/// </summary>
[TestClass]
public class SectionFamilyTests
{
    [TestMethod]
    public void TheFlatSection_HasTheHeaderBandAndNoFrame()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var box = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBoxFlat"), Header = "Ag", Content = new Rectangle { Width = 40, Height = 20, Fill = Brushes.Gray } };

                Show(box);

                ControlChrome band = Chrome(box);

                Assert.AreEqual(new Thickness(0), box.BorderThickness, theme + " no frame");
                Assert.AreEqual(new Thickness(0, 0, 0, 1), band.BorderThickness, theme + " hairline");
                Assert.AreEqual(new Thickness(4, 2, 4, 2), band.Padding, theme + " band padding");
                Assert.AreEqual(Brush("Brush_Surface_Header"), ElementKit.ColorOf(band.Background), theme + " band");
                Assert.AreEqual(Brush("Brush_Border_Subtle"), ElementKit.ColorOf(band.BorderBrush), theme + " hairline colour");
                Assert.IsNull(band.OverlayBrush, theme + " at rest");
            });
        }
    }

    [TestMethod]
    public void TheFlatSection_ShowsTheCheckedOverlay_WhileFocusIsWithin_LikeTheSectionGroupBox()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var flat = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBoxFlat"), Header = "Ag", Content = new Button() };
            var framed = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBox"), Header = "Ag", Content = new Button() };

            Show(flat);
            Show(framed);

            ElementKit.ForceState(flat, PrimitiveState.Focused);
            ElementKit.ForceState(framed, PrimitiveState.Focused);
            ElementKit.Settle();

            Assert.AreEqual(Brush("Brush_Overlay_Checked"), ElementKit.ColorOf(Chrome(flat).OverlayBrush));
            Assert.AreEqual(ElementKit.ColorOf(Chrome(framed).OverlayBrush), ElementKit.ColorOf(Chrome(flat).OverlayBrush), "The same look as the framed section.");
        });
    }

    [TestMethod]
    public void TheSectionHeader_IsTheBand_AndTakesTheCheckedOverlayWhileActive()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var header = new SectionHeader { Content = "Ag" };

                Show(header);

                ControlChrome band = Chrome(header);

                Assert.AreEqual(new Thickness(0, 0, 0, 1), band.BorderThickness, theme.ToString());
                Assert.AreEqual(new Thickness(4, 2, 4, 2), band.Padding, theme.ToString());
                Assert.AreEqual(Brush("Brush_Surface_Header"), ElementKit.ColorOf(band.Background), theme.ToString());
                Assert.IsFalse(header.IsActive);
                Assert.IsNull(band.OverlayBrush, theme + " inactive");

                header.IsActive = true;
                ElementKit.Settle();

                Assert.AreEqual(Brush("Brush_Overlay_Checked"), ElementKit.ColorOf(band.OverlayBrush), theme + " active");

                header.IsActive = false;
                ElementKit.Settle();

                Assert.IsNull(band.OverlayBrush, theme + " inactive again");
            });
        }
    }

    [TestMethod]
    public void TheSectionHeaderText_FollowsItsForeground()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var header = new SectionHeader { Content = "Ag", Foreground = Brushes.Orange };

            Show(header);

            Assert.AreEqual(Colors.Orange, ElementKit.ColorOf(ElementKit.FindRequired<TextBlock>(header).Foreground));
        });
    }

    [TestMethod]
    public void TheGroupHeaderToggle_HasAChevronThatTurnsWhenChecked()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ToggleButton toggle = Header();
            var chevron = ElementKit.FindRequiredPart<Path>(toggle, "Chevron");

            Assert.AreEqual(0.0, ((RotateTransform)chevron.RenderTransform).Angle, "closed");
            Assert.AreEqual(Brush("Brush_Glyph"), ElementKit.ColorOf(chevron.Stroke));

            toggle.IsChecked = true;
            ElementKit.Settle();

            Assert.AreEqual(90.0, ((RotateTransform)chevron.RenderTransform).Angle, "open");
        });
    }

    [TestMethod]
    public void TheGroupHeaderToggle_TakesTheListHoverAndTheListFocusOutline()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;

            resources["Brush_Outline_Focus"] = new SolidColorBrush(Colors.Cyan);

            try
            {
                ToggleButton toggle = Header();
                ControlChrome chrome = Chrome(toggle);

                Assert.IsNull(chrome.OverlayBrush, "at rest");
                Assert.IsNull(chrome.OutlineBrush, "no outline at rest");
                Assert.IsNull(toggle.FocusVisualStyle, "no focus visual: the list channel");

                ElementKit.ForceState(toggle, PrimitiveState.Hover);
                ElementKit.Settle();

                Assert.AreEqual(Brush("Brush_List_Overlay_Hover"), ElementKit.ColorOf(chrome.OverlayBrush), "hover");

                ElementKit.ForceState(toggle, PrimitiveState.Focused);
                ElementKit.Settle();

                Assert.AreEqual(Colors.Cyan, ElementKit.ColorOf(chrome.OutlineBrush), "keyboard focus");
                Assert.AreEqual(new CornerRadius(0), chrome.CornerRadius, "the radius of the list items");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheGroupHeaderToggle_Disabled_DimsItsContent()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ToggleButton toggle = Header();

            toggle.IsEnabled = false;
            ElementKit.Settle();

            Assert.AreEqual((double)Application.Current.FindResource("Opacity_DisabledContent"), ElementKit.FindRequiredPart(toggle, "content").Opacity);
        });
    }

    private static ToggleButton Header()
    {
        var toggle = new ToggleButton { Style = ElementKit.FindStyle("GroupHeaderToggle"), Content = "Ag" };

        Show(toggle);

        return toggle;
    }

    private static ControlChrome Chrome(FrameworkElement owner)
        => ElementKit.FindRequiredPart<ControlChrome>(owner, "Chrome");

    private static Color Brush(string key)
        => ElementKit.ColorOf((Brush)Application.Current.FindResource(key));

    private static void Show(FrameworkElement element)
    {
        element.BeginInit();
        element.EndInit();

        var host = new Border { Width = 160, Height = 80, Child = element };

        host.Measure(new Size(160, 80));
        host.Arrange(new Rect(0, 0, 160, 80));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();
    }
}
