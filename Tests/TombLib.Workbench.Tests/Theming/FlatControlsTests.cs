using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using DarkUI.WPF;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The flat button and the flat toggle of the workbench bars (Problems severity toggles, status bar items, find in files tools): they are square like
/// every other primitive of the suite, the template honours the border thickness and the background of the style, a checked toggle shows another border
/// than a focused one, and the disabled state dims with the opacity token of the DarkUI styles.
/// </summary>
[TestClass]
public class FlatControlsTests
{
    [TestMethod]
    public void TheFlatButtonAndToggle_AreSquare_AndHonourTheBorderThicknessAndTheBackground() => OnEveryTheme(_ =>
    {
        foreach (ButtonBase button in new ButtonBase[] { new Button(), new ToggleButton() })
        {
            button.SetResourceReference(FrameworkElement.StyleProperty, button is ToggleButton ? "Workbench_FlatToggleButton" : "Workbench_FlatButton");
            button.ApplyTemplate();

            var root = (Border)button.Template.FindName("Root", button);

            Assert.AreEqual(default, root.CornerRadius, $"{button.GetType().Name}: the flat chrome is square.");
            Assert.AreEqual(new Thickness(1), root.BorderThickness, $"{button.GetType().Name}: the style keeps the thickness of the frame that the template had.");

            button.BorderThickness = new Thickness(3);
            button.Background = Brushes.Red;
            button.ApplyTemplate();

            Assert.AreEqual(new Thickness(3), root.BorderThickness, $"{button.GetType().Name}: the template reads BorderThickness.");
            Assert.AreSame(Brushes.Red, root.Background, $"{button.GetType().Name}: the template reads Background.");
        }
    });

    [TestMethod]
    public void TheCheckedToggle_ShowsAnotherBorderThanTheFocusedOne()
    {
        WpfTestHost.Run(() =>
        {
            ControlTemplate template = TemplateOf("Workbench_FlatToggleButton");

            string checkedKey = BorderKeyOf(template, ToggleButton.IsCheckedProperty);
            string focusedKey = BorderKeyOf(template, UIElement.IsKeyboardFocusedProperty);

            Assert.AreNotEqual(focusedKey, checkedKey, "The checked border and the focus border read the same token.");
            Assert.AreEqual("Brush_CheckedHighlight", checkedKey);
        });
    }

    [TestMethod]
    public void TheDisabledState_DimsWithTheOpacityTokenOfDarkUi()
    {
        WpfTestHost.Run(() =>
        {
            foreach (string style in new[] { "Workbench_FlatButton", "Workbench_FlatToggleButton" })
            {
                Trigger disabled = TemplateOf(style).Triggers.OfType<Trigger>().Single(static trigger => trigger.Property == UIElement.IsEnabledProperty);
                Setter dimming = disabled.Setters.OfType<Setter>().Single(static setter => setter.Property == UIElement.OpacityProperty);

                Assert.AreEqual("Opacity_DisabledContent", (string)((DynamicResourceExtension)dimming.Value).ResourceKey!, style);
            }
        });
    }

    private static string BorderKeyOf(ControlTemplate template, DependencyProperty property)
    {
        Trigger trigger = template.Triggers.OfType<Trigger>().Single(trigger => trigger.Property == property);
        Setter border = trigger.Setters.OfType<Setter>().Single(static setter => setter.Property == Border.BorderBrushProperty);

        return (string)((DynamicResourceExtension)border.Value).ResourceKey!;
    }

    private static ControlTemplate TemplateOf(string styleKey)
    {
        NickelonyThemeBridge.Install();

        try
        {
            var style = (Style)Application.Current.FindResource(styleKey);

            return (ControlTemplate)style.Setters.OfType<Setter>().Single(static setter => setter.Property == Control.TemplateProperty).Value;
        }
        finally
        {
            NickelonyThemeBridge.Uninstall();
        }
    }

    private static void OnEveryTheme(Action<Theme> check)
    {
        WpfTestHost.Run(() =>
        {
            NickelonyThemeBridge.Install();

            try
            {
                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);
                    check(theme);
                }
            }
            finally
            {
                NickelonyThemeBridge.Uninstall();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
