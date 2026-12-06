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
    public void TheHeaderText_OfAnActiveSection_ReachesFourPointFiveToOne_OnTheComposedBand_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color band = Over(Brush("Brush_Overlay_Checked"), Brush("Brush_Surface_Header"));
                var flat = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBoxFlat"), Header = "Ag", Content = new Button() };
                var framed = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBox"), Header = "Ag", Content = new Button() };
                var header = new SectionHeader { Content = "Ag" };

                foreach ((string name, FrameworkElement element) in new[] { ("flat section", (FrameworkElement)flat), ("framed section", framed), ("section header", header) })
                {
                    Show(element);

                    if (element is SectionHeader sectionHeader)
                        sectionHeader.IsActive = true;
                    else
                        ElementKit.ForceState(element, PrimitiveState.Focused);

                    ElementKit.Settle();

                    Color text = ElementKit.ColorOf(ElementKit.FindRequired<TextBlock>(element).Foreground);

                    Assert.AreEqual(Brush("Brush_Selection_Text"), text, $"{theme} {name}: the text takes the selection text colour");

                    double ratio = WcagContrast.Ratio(text, band);

                    if (ratio < 4.5)
                        low.Add($"{theme} {name}: {ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}");
                }
            });
        }

        Assert.AreEqual(0, low.Count, "The header text over the active band must reach 4.5:1: " + string.Join(", ", low));
    }

    [TestMethod]
    public void MutedText_InsideASectionHeaderAndAGroupHeader_KeepsTheMutedColour()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var inHeader = new SectionHeader { Content = new TextBlock { Text = "3", Style = ElementKit.FindStyle("MutedText") } };
                var inToggle = new ToggleButton { Style = ElementKit.FindStyle("GroupHeaderToggle"), Content = new TextBlock { Text = "3", Style = ElementKit.FindStyle("CaptionText") } };

                foreach (FrameworkElement owner in new FrameworkElement[] { inHeader, inToggle })
                {
                    Show(owner);

                    Assert.AreEqual(Brush("Brush_Text_Muted"), ElementKit.ColorOf(ElementKit.FindRequired<TextBlock>(owner).Foreground), $"{theme} {owner.GetType().Name}");
                }
            });
        }
    }

    [TestMethod]
    public void TheHeaderText_OfASectionAtRest_IsTheTextColour()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var flat = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBoxFlat"), Header = "Ag", Content = new Button() };

            Show(flat);

            Assert.AreEqual(Brush("Brush_Text"), ElementKit.ColorOf(ElementKit.FindRequired<TextBlock>(flat).Foreground));
        });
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
            Assert.AreEqual(Brush("Brush_Text"), ElementKit.ColorOf(chevron.Stroke), "The chevron strokes the foreground of the header, so it follows the row that holds the header.");
            Assert.AreEqual(0.7, chevron.Opacity, 0.0001);

            toggle.IsChecked = true;
            ElementKit.Settle();

            Assert.AreEqual(90.0, ((RotateTransform)chevron.RenderTransform).Angle, "open");
        });
    }

    [TestMethod]
    public void TheChevronOfAGroupHeader_ReachesThreeToOneOverTheHeaderBand_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                ToggleButton toggle = Header();
                var path = ElementKit.FindRequiredPart<Path>(toggle, "Chevron");
                Color stroke = ElementKit.ColorOf(path.Stroke);
                Color chevron = Over(Color.FromArgb((byte)Math.Round(255.0 * path.Opacity), stroke.R, stroke.G, stroke.B), Brush("Brush_Surface_Header"));
                double ratio = WcagContrast.Ratio(chevron, Brush("Brush_Surface_Header"));

                if (ratio < 3.0)
                    low.Add($"{theme}: {ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}");
            });
        }

        Assert.AreEqual(0, low.Count, "A glyph needs 3:1 over its ground: " + string.Join(", ", low));
    }

    [TestMethod]
    public void TheChevronOfAGroupHeader_FollowsTheForegroundOfTheRowThatHoldsIt_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                // A header in a selected list row takes the foreground of the row (the result lists bind it), and the chevron goes with it.
                ToggleButton toggle = Header();
                var path = ElementKit.FindRequiredPart<Path>(toggle, "Chevron");

                toggle.Foreground = new SolidColorBrush(Colors.HotPink);
                ElementKit.Settle();

                Assert.AreEqual(Colors.HotPink, ElementKit.ColorOf(path.Stroke), theme + " the chevron takes the foreground of the header");
            });
        }
    }
    [TestMethod]
    public void TheGroupHeaderToggle_TakesTheListHoverAndTheFocusColourAsItsKeyboardFocusOutline()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;

            resources["Brush_Outline_Focus"] = new SolidColorBrush(Colors.Magenta);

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

                Assert.AreEqual(Brush("Brush_Focus"), ElementKit.ColorOf(chrome.OutlineBrush), "keyboard focus: the focus colour, whatever the list outline is");
                Assert.AreNotEqual(Colors.Transparent, ElementKit.ColorOf(chrome.OutlineBrush), "visible");
                Assert.AreEqual(new CornerRadius(0), chrome.CornerRadius, "the radius of the list items");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheGroupHeaderToggle_ShowsTheKeyboardFocus_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                ToggleButton toggle = Header();

                ElementKit.ForceState(toggle, PrimitiveState.Focused);
                ElementKit.Settle();

                Color outline = ElementKit.ColorOf(Chrome(toggle).OutlineBrush);

                Assert.AreEqual(Brush("Brush_Focus"), outline, theme.ToString());
                Assert.IsTrue(outline.A > 0, theme + " the outline is not transparent");
            });
        }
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

    // The colour that a (partly transparent) top colour gives over an opaque bottom colour.
    private static Color Over(Color top, Color bottom)
    {
        double alpha = top.A / 255.0;

        return Color.FromRgb(
            (byte)Math.Round((top.R * alpha) + (bottom.R * (1.0 - alpha))),
            (byte)Math.Round((top.G * alpha) + (bottom.G * (1.0 - alpha))),
            (byte)Math.Round((top.B * alpha) + (bottom.B * (1.0 - alpha))));
    }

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
