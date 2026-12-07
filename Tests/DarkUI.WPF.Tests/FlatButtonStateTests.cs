using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The flat family (R8 plan, C2): <c>ButtonFlat</c>, <c>ToggleButtonFlat</c> and the tool bar radio button. Each is one <see cref="ControlChrome"/> that is
/// empty at rest and takes the tool bar overlays on hover and press; a toggle also shows the checked fill and frame, and a checked toggle looks different
/// from a focused one.
/// </summary>
[TestClass]
public class FlatButtonStateTests
{
    [TestMethod]
    public void TheFlatTextButton_HasNoFillNoFrameAndNoFixedHeight_AtRest()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button button, ControlChrome chrome) = Build(new Button { Style = ElementKit.FindStyle("ButtonFlat"), Content = "Ag" });

            Assert.IsNull(chrome.OverlayBrush);
            Assert.AreEqual(0, ElementKit.ColorOf(chrome.Background).A);
            Assert.AreEqual(0, ElementKit.ColorOf(chrome.BorderBrush).A);
            Assert.AreEqual(new Thickness(1), chrome.BorderThickness);
            Assert.AreEqual(new Thickness(6, 1, 6, 1), chrome.Padding);
            Assert.IsTrue(double.IsNaN(button.Height), "No fixed height.");
            Assert.AreEqual(0.0, button.MinHeight);
            Assert.AreEqual(ElementKit.ColorOf(Brush("Brush_Text")), ElementKit.ColorOf(button.Foreground));
        });
    }

    [TestMethod]
    public void TheFlatTextButton_AndTheTwoFlatIconButtons_ShareOneTemplate()
    {
        DarkUiTestHost.Run(() =>
        {
            var shared = (ControlTemplate)Application.Current.FindResource("ButtonFlatTemplate");

            foreach (string key in new[] { "ButtonFlat", "ButtonFlatIconOnly", "ButtonFlatIconAndText" })
            {
                var button = new Button { Style = ElementKit.FindStyle(key) };

                button.BeginInit();
                button.EndInit();

                Assert.AreSame(shared, button.Template, key);
            }
        });
    }

    [TestMethod]
    public void TheFlatTextButton_FollowsItsContentAlignment_CenteredByDefault()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button centered, _) = Build(new Button { Style = ElementKit.FindStyle("ButtonFlat"), Content = "Ag", HorizontalAlignment = HorizontalAlignment.Stretch });
            (Button left, _) = Build(new Button { Style = ElementKit.FindStyle("ButtonFlat"), Content = "Ag", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left });

            double centeredX = ElementKit.FindRequiredPart(centered, "content").TranslatePoint(new Point(0, 0), centered).X;
            double leftX = ElementKit.FindRequiredPart(left, "content").TranslatePoint(new Point(0, 0), left).X;

            Assert.AreEqual(HorizontalAlignment.Center, centered.HorizontalContentAlignment, "the implicit style centres");
            Assert.IsTrue(centeredX > 40.0, "centred: " + centeredX);
            Assert.AreEqual(7.0, leftX, 0.5, "left: the frame and the padding only");
        });
    }

    [TestMethod]
    public void TheFlatTextButton_TakesTheToolBarOverlays_OnHoverAndPress()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button button, ControlChrome chrome) = Build(new Button { Style = ElementKit.FindStyle("ButtonFlat"), Content = "Ag" });

            ElementKit.ForceState(button, PrimitiveState.Hover);
            ElementKit.Settle();

            AssertColor("Brush_Toolbar_Overlay_Hover", chrome.OverlayBrush, "hover");
            AssertColor("Brush_Toolbar_Border_Overlay_Hover", chrome.BorderBrush, "hover frame");

            (button, chrome) = Build(new Button { Style = ElementKit.FindStyle("ButtonFlat"), Content = "Ag" });
            ElementKit.ForceState(button, PrimitiveState.Pressed);
            ElementKit.Settle();

            AssertColor("Brush_Toolbar_Overlay_Pressed", chrome.OverlayBrush, "pressed");
        });
    }

    [TestMethod]
    public void TheFlatTextButton_Disabled_DimsItsContent()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (Button button, _) = Build(new Button { Style = ElementKit.FindStyle("ButtonFlat"), Content = "Ag" });

            button.IsEnabled = false;
            ElementKit.Settle();

            double opacity = ElementKit.FindRequiredPart(button, "content").Opacity;

            Assert.AreEqual((double)Application.Current.FindResource("Opacity_DisabledContent"), opacity);
        });
    }

    [DataTestMethod]
    [DataRow("ToggleButtonFlat", false)]
    [DataRow("RadioButtonToolBar", true)]
    public void TheFlatToggle_ShowsHoverCheckedCheckedHoverAndPress(string kind, bool radio)
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            ToggleButton Make()
                => radio
                    ? new RadioButton { Style = ElementKit.FindStyle(ToolBar.RadioButtonStyleKey), Content = ElementKit.CreateContent(ContentKind.Rectangle) }
                    : new ToggleButton { Style = ElementKit.FindStyle(kind), Content = "Ag" };

            // The radio button has the template of the tool bar toggle, which draws the button overlays; the flat toggle draws the tool bar overlays.
            string hoverKey = radio ? "Brush_Button_Overlay_Hover" : "Brush_Toolbar_Overlay_Hover";
            string pressedKey = radio ? "Brush_Button_Overlay_Checked" : "Brush_Toolbar_Overlay_Pressed";

            (ToggleButton toggle, ControlChrome chrome) = Build(Make());

            Assert.IsNull(chrome.OverlayBrush, kind + " at rest");

            ElementKit.ForceState(toggle, PrimitiveState.Hover);
            ElementKit.Settle();

            AssertColor(hoverKey, chrome.OverlayBrush, kind + " hover");

            (toggle, chrome) = Build(Make());
            ElementKit.ForceState(toggle, PrimitiveState.Checked);
            ElementKit.Settle();

            AssertColor("Brush_Button_Overlay_Checked", chrome.OverlayBrush, kind + " checked");
            AssertColor("Brush_Button_Border_Checked", chrome.BorderBrush, kind + " checked frame");

            (toggle, chrome) = Build(Make());
            ElementKit.ForceState(toggle, PrimitiveState.CheckedHover);
            ElementKit.Settle();

            AssertColor("Brush_Button_Overlay_CheckedHover", chrome.OverlayBrush, kind + " checked and hover");

            (toggle, chrome) = Build(Make());
            ElementKit.ForceState(toggle, PrimitiveState.Pressed);
            ElementKit.Settle();

            AssertColor(pressedKey, chrome.OverlayBrush, kind + " pressed");
        });
    }

    [TestMethod]
    public void ACheckedFlatToggle_DoesNotLookLikeAFocusedOne_AndKeepsTheTextColor()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            (ToggleButton focused, ControlChrome focusedChrome) = Build(new ToggleButton { Style = ElementKit.FindStyle("ToggleButtonFlat"), Content = "Ag" });
            ElementKit.ForceState(focused, PrimitiveState.Focused);
            ElementKit.Settle();

            (ToggleButton isChecked, ControlChrome checkedChrome) = Build(new ToggleButton { Style = ElementKit.FindStyle("ToggleButtonFlat"), Content = "Ag" });
            ElementKit.ForceState(isChecked, PrimitiveState.Checked);
            ElementKit.Settle();

            Assert.IsNull(focusedChrome.OverlayBrush, "A focused toggle has no fill: the focus ring is the focus visual.");
            Assert.AreEqual(0, ElementKit.ColorOf(focusedChrome.BorderBrush).A, "A focused toggle keeps a transparent frame.");
            Assert.IsNotNull(checkedChrome.OverlayBrush);
            Assert.AreEqual(ElementKit.ColorOf(Brush("Brush_Text")), ElementKit.ColorOf(isChecked.Foreground), "The text stays in the text colour when checked.");
            Assert.AreEqual(Application.Current.FindResource("ControlFocusVisualStyle"), focused.FocusVisualStyle);
        });
    }

    [TestMethod]
    public void TheToolBarRadioButton_UsesTheTemplateOfTheToolBarToggle()
    {
        DarkUiTestHost.Run(() =>
        {
            var toggleTemplate = (ControlTemplate)Application.Current.FindResource("ToggleButtonTemplate");
            var radio = new RadioButton { Style = ElementKit.FindStyle(ToolBar.RadioButtonStyleKey) };
            var toggle = new ToggleButton { Style = ElementKit.FindStyle(ToolBar.ToggleButtonStyleKey) };

            foreach (ToggleButton button in new ToggleButton[] { radio, toggle })
            {
                button.BeginInit();
                button.EndInit();
            }

            Assert.AreSame(toggleTemplate, radio.Template);
            Assert.AreSame(toggleTemplate, toggle.Template);
            Assert.AreEqual(toggle.Height, radio.Height);
            Assert.AreEqual(toggle.MinWidth, radio.MinWidth);
            Assert.AreEqual(toggle.Padding, radio.Padding);
        });
    }

    private static (T Button, ControlChrome Chrome) Build<T>(T button)
        where T : ButtonBase
    {
        // BeginInit and EndInit are when WPF looks up the implicit style of an element that is made in code.
        button.BeginInit();
        button.EndInit();

        var host = new Border { Width = 160, Height = 60, Child = button };
        var size = new Size(160, 60);

        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();
        ElementKit.Settle();

        return (button, ElementKit.FindRequiredPart<ControlChrome>(button, "Chrome"));
    }

    private static Brush Brush(string key)
        => (Brush)Application.Current.Resources[key];

    private static void AssertColor(string key, Brush? actual, string message)
        => Assert.AreEqual(ElementKit.ColorOf(Brush(key)), ElementKit.ColorOf(actual), message);
}
