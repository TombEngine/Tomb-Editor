using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The small library items of the R8 plan (C8): the data grid cell button, the selection of the sidebar tabs, the checkerboard and the marquee.
/// </summary>
[TestClass]
public class SmallLibraryItemsTests
{
    [TestMethod]
    public void TheDataGridCellButton_Is20PxHigh_WithNoPaddingAndAOnePixelMargin()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var button = new Button { Style = ElementKit.FindStyle("DataGridCellButton"), Content = ElementKit.CreateRectangle() };

            Show(button, 100, 40);

            Assert.AreEqual(20.0, button.Height);
            Assert.AreEqual(20.0, button.ActualHeight);
            Assert.AreEqual(0.0, button.MinHeight);
            Assert.AreEqual(new Thickness(0), button.Padding);
            Assert.AreEqual(new Thickness(1), button.Margin);
            Assert.AreEqual(VerticalAlignment.Center, button.VerticalAlignment);
            Assert.AreEqual(24.0, button.MinWidth, "It is an icon button, so it keeps the icon button width.");
        });
    }

    [TestMethod]
    public void TheSelectedSidebarTab_IsTheInactiveSelectionAtRest_AndTheActiveSelectionWithItsTextOnlyWhileTheTabStripHasFocus()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                TabControl tabs = SidebarTabs();
                TabItem selected = (TabItem)tabs.Items[0];
                var chrome = ElementKit.FindRequiredPart<DarkUI.WPF.CustomControls.ControlChrome>(selected, "Chrome");
                Color inactive = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection_Inactive"));
                Color active = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection"));

                Assert.AreEqual(inactive, ElementKit.ColorOf(chrome.Background), theme + " at rest");
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text")), ElementKit.ColorOf(selected.Foreground), theme + " text at rest");

                ForceFocusWithin(selected.Content);
                ForceFocusWithin(tabs);
                ElementKit.ForceSelectionActive(tabs);
                ElementKit.Settle();

                Assert.AreEqual(inactive, ElementKit.ColorOf(chrome.Background), theme + " a field of the page has the focus: the tab strip does not");
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text")), ElementKit.ColorOf(selected.Foreground), theme + " text while a field has the focus");

                ElementKit.ForceTabStripFocus(tabs);
                ElementKit.Settle();

                Assert.AreEqual(active, ElementKit.ColorOf(chrome.Background), theme + " active");
                Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection_Text")), ElementKit.ColorOf(selected.Foreground), theme + " text active");

                var other = (TabItem)tabs.Items[1];

                Assert.AreEqual(0, ElementKit.ColorOf(ElementKit.FindRequiredPart<DarkUI.WPF.CustomControls.ControlChrome>(other, "Chrome").Background).A, theme + " an unselected tab has no fill");
            });
        }
    }

    [TestMethod]
    public void TheSidebarTabText_FollowsTheTabForeground()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            TabControl tabs = SidebarTabs(headers: true);

            ElementKit.ForceTabStripFocus(tabs);
            ElementKit.Settle();

            var text = ElementKit.FindRequired<TextBlock>((TabItem)tabs.Items[0]);

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection_Text")), ElementKit.ColorOf(text.Foreground));
        });
    }

    [TestMethod]
    public void TheCheckerboardInXaml_IsFrozen_AndDrawsTheSamePixelsAsPatternsCreateCheckerboard()
    {
        DarkUiTestHost.Run(() =>
        {
            var fromXaml = (DrawingBrush)Application.Current.FindResource("Pattern_Checkerboard");
            DrawingBrush fromCode = Patterns.CreateCheckerboard(8);

            Assert.IsTrue(fromXaml.IsFrozen, "the resource is frozen");
            Assert.IsTrue(fromCode.IsFrozen, "the code brush is frozen");
            CollectionAssert.AreEqual(Render(fromXaml), Render(fromCode));

            byte[] pixels = Render(fromXaml);

            Assert.AreEqual(Color.FromRgb(0x99, 0x99, 0x99), PixelAt(pixels, 2, 2), "top left cell is light");
            Assert.AreEqual(Color.FromRgb(0x66, 0x66, 0x66), PixelAt(pixels, 10, 2), "the next cell is dark");
            Assert.AreEqual(Color.FromRgb(0x66, 0x66, 0x66), PixelAt(pixels, 2, 10), "the cell below is dark");
            Assert.AreEqual(Color.FromRgb(0x99, 0x99, 0x99), PixelAt(pixels, 10, 10), "the diagonal cell is light");
            Assert.AreEqual(Color.FromRgb(0x99, 0x99, 0x99), PixelAt(pixels, 18, 2), "the pattern repeats every 16 px");
        });
    }

    [TestMethod]
    public void TheCheckerboardOfACellSize_TilesTwoCells()
    {
        DarkUiTestHost.Run(() =>
        {
            DrawingBrush brush = Patterns.CreateCheckerboard(4);

            Assert.AreEqual(new Rect(0, 0, 8, 8), brush.Viewport);
            Assert.AreEqual(TileMode.Tile, brush.TileMode);
            Assert.ThrowsException<ArgumentOutOfRangeException>(() => Patterns.CreateCheckerboard(0));
        });
    }

    [TestMethod]
    public void TheMarquee_IsTheFocusColourAtAnEighth_WithAFocusFrame_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var border = new Border { Style = ElementKit.FindStyle("SelectionMarquee"), Width = 60, Height = 30 };

                Show(border, 100, 60);

                Color focus = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Focus"));
                Color veil = ElementKit.ColorOf(border.Background);

                Assert.AreEqual(32, veil.A, theme + " alpha");
                Assert.AreEqual(Color.FromRgb(focus.R, focus.G, focus.B), Color.FromRgb(veil.R, veil.G, veil.B), theme + " the focus colour");
                Assert.AreEqual(focus, ElementKit.ColorOf(border.BorderBrush), theme + " frame");
                Assert.AreEqual(new Thickness(1), border.BorderThickness);
                Assert.IsFalse(border.IsHitTestVisible, "the drag goes on under the marquee");
            });
        }
    }

    [TestMethod]
    public void TheMarqueeToken_FollowsTheFocusColour_OfAUserTheme()
    {
        var definition = ThemeResolver.Resolve(
            "Sample",
            DarkUI.WPF.Theming.VsCode.VsCodeThemeKind.Dark,
            new Dictionary<string, Color>(),
            new Dictionary<string, Color> { ["Color_Focus"] = Color.FromRgb(0x10, 0x80, 0x20) });

        Assert.AreEqual(Color.FromArgb(32, 0x10, 0x80, 0x20), definition.Colors["Color_Overlay_Marquee"]);
    }

    // The keyboard focus within an element that is not shown, as the owners of a focused field have it.
    private static void ForceFocusWithin(object element)
        => ElementKit.SetReadOnly((FrameworkElement)element, typeof(UIElement), "IsKeyboardFocusWithinPropertyKey", true);

    private static TabControl SidebarTabs(bool headers = false)
    {
        var tabs = new TabControl { Style = ElementKit.FindStyle("SidebarTabControlStyle") };

        for (int i = 0; i < 2; i++)
        {
            tabs.Items.Add(new TabItem
            {
                Header = headers ? "Ag" : ElementKit.CreateRectangle(),
                Content = new Rectangle { Width = 40, Height = 20, Fill = Brushes.Gray }
            });
        }

        tabs.SelectedIndex = 0;
        Show(tabs, 300, 100);

        return tabs;
    }

    private static void Show(FrameworkElement element, double width, double height)
    {
        element.BeginInit();
        element.EndInit();

        var host = new Border { Width = width, Height = height, Child = element };

        host.Measure(new Size(width, height));
        host.Arrange(new Rect(0, 0, width, height));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();
    }

    private static byte[] Render(Brush brush)
    {
        var visual = new DrawingVisual();

        using (DrawingContext context = visual.RenderOpen())
            context.DrawRectangle(brush, null, new Rect(0, 0, 32, 32));

        var bitmap = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(visual);

        var pixels = new byte[32 * 32 * 4];

        bitmap.CopyPixels(pixels, 32 * 4, 0);

        return pixels;
    }

    private static Color PixelAt(byte[] pixels, int x, int y)
    {
        int index = ((y * 32) + x) * 4;

        return Color.FromRgb(pixels[index + 2], pixels[index + 1], pixels[index]);
    }
}
