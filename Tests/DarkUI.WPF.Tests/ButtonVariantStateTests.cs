using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The state fill of the outline, link and flat icon buttons and the focus highlight of the section group box: each is
/// one <see cref="ControlChrome"/> whose fill is empty at rest and takes the family overlay token in a state.
/// </summary>
[TestClass]
public class ButtonVariantStateTests
{
    [DataTestMethod]
    [DataRow("ButtonOutline")]
    [DataRow("ButtonLink")]
    public void TheButtonVariant_HasNoFillAtRest_AndTakesTheButtonOverlays(string styleKey)
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button button, ControlChrome chrome) = BuildButton(styleKey);

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(button, PrimitiveState.Hover);
            ElementKit.Settle();

            AssertColor(Brush("Brush_Button_Overlay_Hover"), chrome.OverlayBrush, "hover");

            (button, chrome) = BuildButton(styleKey);
            ElementKit.ForceState(button, PrimitiveState.Pressed);
            ElementKit.Settle();

            AssertColor(Brush("Brush_Button_Overlay_Pressed"), chrome.OverlayBrush, "pressed");
        });
    }

    [DataTestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.WinRoomEdit)]
    public void TheLinkButton_ShowsItsTextInTheLinkColor_ThatDiffersFromTheTextColor(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            var button = new Button { Style = ElementKit.FindStyle("ButtonLink"), Content = "Open themes folder" };

            Show(button);

            var text = ElementKit.FindRequired<TextBlock>(button);

            AssertColor(Brush("Brush_Text_Link"), text.Foreground, "the text of the link");
            Assert.AreNotEqual(((SolidColorBrush)Brush("Brush_Text")).Color, ((SolidColorBrush)Brush("Brush_Text_Link")).Color, "a link has a cue besides the underline");
        });
    }

    [DataTestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.WinRoomEdit)]
    public void ADisabledPrimaryButton_LooksLikeADisabledDefaultButton(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            var primary = new Button { Content = "Open", IsDefault = true, IsEnabled = false };
            var plain = new Button { Content = "Open", IsEnabled = false };

            Show(primary);
            Show(plain);

            AssertColor(plain.Background, primary.Background, "the fill");
            AssertColor(plain.BorderBrush, primary.BorderBrush, "the border");
            AssertColor(plain.Foreground, primary.Foreground, "the text");
        });
    }

    [DataTestMethod]
    [DataRow("ButtonFlatIconOnly")]
    [DataRow("ButtonFlatIconAndText")]
    public void TheFlatButton_HasNoFillAtRest_AndTakesTheToolBarOverlays(string styleKey)
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button button, ControlChrome chrome) = BuildButton(styleKey);

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(button, PrimitiveState.Hover);
            ElementKit.Settle();

            AssertColor(Brush("Brush_Toolbar_Overlay_Hover"), chrome.OverlayBrush, "hover");
            AssertColor(Brush("Brush_Toolbar_Border_Overlay_Hover"), chrome.BorderBrush, "hover border");

            (button, chrome) = BuildButton(styleKey);
            ElementKit.ForceState(button, PrimitiveState.Pressed);
            ElementKit.Settle();

            AssertColor(Brush("Brush_Toolbar_Overlay_Pressed"), chrome.OverlayBrush, "pressed");
        });
    }

    [TestMethod]
    public void TheOutlineButton_FillsItsFaceOnHover_AndKeepsItTransparentAtRest()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button button, ControlChrome chrome) = BuildButton("ButtonOutline");

            Assert.IsTrue(chrome.Background is null || ((SolidColorBrush)chrome.Background).Color.A == 0, "at rest");

            ElementKit.ForceState(button, PrimitiveState.Hover);
            ElementKit.Settle();

            AssertColor(Brush("Brush_Button_Background"), chrome.Background, "hover");
        });
    }

    [TestMethod]
    public void TheSectionGroupBox_ShowsTheCheckedOverlay_WhileFocusIsWithin()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var box = new GroupBox { Style = ElementKit.FindStyle("SectionGroupBox"), Header = "Ag", Content = new Button() };

            Show(box);

            ControlChrome chrome = Chrome(box);

            Assert.IsNull(chrome.OverlayBrush, "at rest");

            ElementKit.ForceState(box, PrimitiveState.Focused);
            ElementKit.Settle();

            AssertColor(Brush("Brush_Overlay_Checked"), chrome.OverlayBrush, "focus within");
        });
    }

    private static (Button Button, ControlChrome Chrome) BuildButton(string styleKey)
    {
        var button = new Button { Style = ElementKit.FindStyle(styleKey), Content = ElementKit.CreateContent(ContentKind.Rectangle) };

        Show(button);

        return (button, Chrome(button));
    }

    private static void Show(FrameworkElement element)
    {
        // BeginInit and EndInit are when WPF looks up the implicit style of an element that is made in code.
        element.BeginInit();
        element.EndInit();

        var host = new Border { Width = 160, Height = 60, Child = element };
        var size = new Size(160, 60);

        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();
        ElementKit.Settle();
    }

    private static ControlChrome Chrome(FrameworkElement owner)
        => ElementKit.FindPart(owner, "Chrome") as ControlChrome ?? throw new InvalidOperationException("The template has no part named Chrome.");

    private static Brush Brush(string key)
        => (Brush)Application.Current.Resources[key];

    private static void AssertColor(Brush expected, Brush? actual, string message)
        => Assert.AreEqual(((SolidColorBrush)expected).Color, ((SolidColorBrush?)actual)?.Color, message);
}
