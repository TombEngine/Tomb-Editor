using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.CustomControls;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The flat button and the flat toggle of the workbench bars (Problems severity toggles, status bar items, find in files tools) are the DarkUI styles ButtonFlat and ToggleButtonFlat:
/// they are square like every other primitive of the suite, the template honours the border thickness and the background of the style, a checked toggle shows another border than
/// a focused one (the focus is the focus visual, not a border), and the disabled state dims with the opacity token of the DarkUI styles. They replace the styles of the old
/// FlatControls dictionary of the workbench.
/// </summary>
[TestClass]
public class FlatStylesTests
{
    [TestMethod]
    public void TheFlatButtonAndToggle_AreSquare_AndHonourTheBorderThicknessAndTheBackground() => OnEveryTheme(_ =>
    {
        foreach (ButtonBase button in new ButtonBase[] { new Button(), new ToggleButton() })
        {
            button.SetResourceReference(FrameworkElement.StyleProperty, button is ToggleButton ? "ToggleButtonFlat" : "ButtonFlat");
            button.ApplyTemplate();

            var chrome = (ControlChrome)button.Template.FindName("Chrome", button);

            Assert.AreEqual(default, chrome.CornerRadius, $"{button.GetType().Name}: the flat chrome is square.");
            Assert.AreEqual(new Thickness(1), chrome.BorderThickness, $"{button.GetType().Name}: the style keeps the thickness of the frame.");

            button.BorderThickness = new Thickness(3);
            button.Background = Brushes.Red;
            button.ApplyTemplate();

            Assert.AreEqual(new Thickness(3), chrome.BorderThickness, $"{button.GetType().Name}: the template reads BorderThickness.");
            Assert.AreSame(Brushes.Red, chrome.Background, $"{button.GetType().Name}: the template reads Background.");
        }
    });

    [TestMethod]
    public void TheCheckedToggle_ShowsAnotherBorderThanTheFocusedOne() => WpfTestHost.Run(() =>
    {
        ControlTemplate template = TemplateOf("ToggleButtonFlat");

        Assert.AreEqual("Brush_Button_Border_Checked", BorderKeyOf(template, ToggleButton.IsCheckedProperty));

        // The focus is the focus visual of the style, so the template has no border for it that a checked toggle could share.
        Assert.IsFalse(template.Triggers.OfType<Trigger>().Any(static trigger => trigger.Property == UIElement.IsKeyboardFocusedProperty), "The template draws no focus border of its own.");
    });

    [TestMethod]
    public void TheDisabledState_DimsTheContentWithTheOpacityTokenOfDarkUi() => WpfTestHost.Run(() =>
    {
        foreach (string style in new[] { "ButtonFlat", "ToggleButtonFlat" })
        {
            Trigger disabled = TemplateOf(style).Triggers.OfType<Trigger>().Single(static trigger => trigger.Property == UIElement.IsEnabledProperty);
            Setter dimming = disabled.Setters.OfType<Setter>().Single(static setter => setter.Property == UIElement.OpacityProperty);

            Assert.AreEqual("content", dimming.TargetName, style);
            Assert.AreEqual("Opacity_DisabledContent", (string)((DynamicResourceExtension)dimming.Value).ResourceKey!, style);
        }
    });

    private static string BorderKeyOf(ControlTemplate template, DependencyProperty property)
    {
        Trigger trigger = template.Triggers.OfType<Trigger>().Single(trigger => trigger.Property == property);
        Setter border = trigger.Setters.OfType<Setter>().Single(static setter => setter.Property == Border.BorderBrushProperty);

        return (string)((DynamicResourceExtension)border.Value).ResourceKey!;
    }

    // The template of a style, or of the style that it is based on.
    private static ControlTemplate TemplateOf(string styleKey)
    {
        for (var style = (Style?)Application.Current.FindResource(styleKey); style is not null; style = style.BasedOn)
        {
            if (style.Setters.OfType<Setter>().FirstOrDefault(static setter => setter.Property == Control.TemplateProperty)?.Value is ControlTemplate template)
                return template;
        }

        throw new InvalidOperationException($"The style {styleKey} has no template.");
    }

    private static void OnEveryTheme(Action<Theme> check)
        => WpfTestHost.Run(() =>
        {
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
                ThemeManager.Apply(Theme.Dark);
            }
        });
}
