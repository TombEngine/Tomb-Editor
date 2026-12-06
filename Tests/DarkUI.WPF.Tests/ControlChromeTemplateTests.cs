using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Guards for the templates that are built on <see cref="ControlChrome"/> (rework plan, "R6 template pattern" and review 2, S6): one radius
/// token per template, a focus visual that reads the radius of the same family, an empty element that keeps its size, the states of the
/// Button, and a theme switch while an element is hovered. A template that moves to <see cref="ControlChrome"/> is picked up by the scans.
/// </summary>
[TestClass]
public partial class ControlChromeTemplateTests
{
    private static readonly string[] s_templateFolders = ["DarkUI/DarkUI.WPF/Styles", "DarkUI/DarkUI.WPF/ClassicRoomEdit"];

    [GeneratedRegex(@"^\{StaticResource (?<key>Metric_CornerRadius_(?<family>\w+))\}$")]
    private static partial Regex RadiusReference();

    [GeneratedRegex(@"^\{DynamicResource (?<name>\w+)\}$")]
    private static partial Regex FocusStyleReference();

    [TestMethod]
    public void EveryChromeTemplate_ReadsOneRadiusToken_AndItsFocusVisualReadsTheSameFamily()
    {
        var problems = new List<string>();
        int templates = 0;

        foreach (SourceFile file in SourceScanner.FilesBelow(s_templateFolders).Where(static file => file.IsXaml))
        {
            foreach (XElement template in XDocument.Parse(file.Code).Descendants().Where(static element => element.Name.LocalName == "ControlTemplate"))
            {
                if (!template.Descendants().Any(static element => element.Name.LocalName == "ControlChrome"))
                    continue;

                templates++;

                string[] radii = [.. template.Descendants().Select(static element => (string?)element.Attribute("CornerRadius")).OfType<string>().Distinct(StringComparer.Ordinal)];
                string owner = $"{file.RelativePath} template of {(string?)template.Attribute("TargetType")}";

                // An ellipse ignores CornerRadius, so a template whose chromes are all ellipses reads no radius.
                bool allEllipses = template.Descendants().Where(static element => element.Name.LocalName == "ControlChrome")
                    .All(static element => string.Equals((string?)element.Attribute("Shape"), "Ellipse", StringComparison.Ordinal));

                if (radii.Length == 0 && allEllipses)
                    continue;

                if (radii.Length != 1)
                {
                    problems.Add($"{owner} reads {radii.Length} CornerRadius values ({string.Join(", ", radii)}); a template reads one radius token.");

                    continue;
                }

                Match radius = RadiusReference().Match(radii[0]);

                if (!radius.Success)
                {
                    problems.Add($"{owner} reads {radii[0]}, which is not a Metric_CornerRadius_* token.");

                    continue;
                }

                string? focus = FocusVisualStyleOf(template);

                if (focus is not null && !string.Equals(focus, radius.Groups["family"].Value + "FocusVisualStyle", StringComparison.Ordinal))
                    problems.Add($"{owner} reads {radius.Groups["key"].Value} but its focus visual is {focus}.");
            }
        }

        Assert.IsTrue(templates >= 39, $"The scan sees {templates} ControlChrome templates; the migrated ones are Button with the outline, link and two flat icon variants, ListBoxItem, ToggleButton, CheckBox, RadioButton, TextBox, ColorPickerButton, the combo box toggle, NumericUpDown with its spinner, TreeViewItem, the four MenuItem templates with the menu scroll button, the three tab items, the two scroll thumbs, the two tool bar overflow buttons, the DataGridRow, the two dock buttons, the section group box, the popups of the searchable combo box and the auto-complete box, and the flat toggle, the search box, the badge and the chip, the flat section group box, the section header and the group header toggle of R8, which are thirty-nine.");
        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void EveryFamilyFocusVisualStyle_ReadsTheRadiusTokenOfItsName()
    {
        SourceFile file = SourceScanner.Files.Single(static file => file.RelativePath == "DarkUI/DarkUI.WPF/Styles/FocusVisualStyle.xaml");
        var problems = new List<string>();
        int styles = 0;

        foreach (XElement style in XDocument.Parse(file.Code).Descendants().Where(static element => element.Name.LocalName == "Style"))
        {
            string? key = style.Attributes().FirstOrDefault(static attribute => attribute.Name.LocalName == "Key")?.Value;

            if (key is null || !key.EndsWith("FocusVisualStyle", StringComparison.Ordinal) || key.StartsWith('{'))
                continue;

            styles++;

            string family = key[..^"FocusVisualStyle".Length];
            string[] radii = [.. style.Descendants().Select(static element => (string?)element.Attribute("CornerRadius")).OfType<string>()];

            if (radii.Length == 0 || radii.Any(radius => radius != $"{{StaticResource Metric_CornerRadius_{family}}}"))
                problems.Add($"{key} reads [{string.Join(", ", radii)}] where Metric_CornerRadius_{family} is expected.");
        }

        Assert.IsTrue(styles >= 1, "The scan sees no family focus visual style.");
        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    public void AnEmptyUnpaddedElement_MeasuresLikeABorder_AlsoWithAnOutline()
    {
        foreach (Theme theme in new[] { Theme.Dark, Theme.WinRoomEdit })
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var resources = Application.Current.Resources;

                // An outline that draws something, as the high-contrast themes have it, must still take no space.
                resources["Brush_Outline"] = new SolidColorBrush(Colors.Red);
                resources["Brush_Outline_Active"] = new SolidColorBrush(Colors.Red);
                resources["Brush_Outline_Focus"] = new SolidColorBrush(Colors.Red);

                try
                {
                    foreach (Thickness border in new Thickness[] { new(0), new(1), new(2, 1, 0, 3) })
                    {
                        // BeginInit and EndInit are when WPF looks up the implicit style of an element that is made in code.
                        var button = new Button { Padding = new Thickness(0), BorderThickness = border, Height = double.NaN };
                        var item = new ListBoxItem { Padding = new Thickness(0), BorderThickness = border };
                        var reference = new Border { BorderThickness = border };

                        foreach (Control control in new Control[] { button, item })
                        {
                            control.BeginInit();
                            control.EndInit();
                            control.Measure(new Size(200, 200));
                            reference.Measure(new Size(200, 200));

                            Assert.AreEqual(reference.DesiredSize, control.DesiredSize, $"{control.GetType().Name}, border {border}, {theme}");
                        }
                    }
                }
                finally
                {
                    resources.Remove("Brush_Outline");
                    resources.Remove("Brush_Outline_Active");
                    resources.Remove("Brush_Outline_Focus");
                }
            });
        }
    }

    [TestMethod]
    public void TheButtonStates_SetTheStateFillTheOutlineAndTheBorder()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var resources = Application.Current.Resources;

            resources["Brush_Outline"] = new SolidColorBrush(Colors.Blue);
            resources["Brush_Outline_Hover"] = new SolidColorBrush(Colors.Yellow);
            resources["Brush_Outline_Active"] = new SolidColorBrush(Colors.Orange);

            try
            {
                (Button button, ControlChrome chrome) = BuildButton();

                Assert.IsNull(chrome.OverlayBrush, "rest: no fill");
                Assert.AreEqual(Colors.Blue, ElementKit.ColorOf(chrome.OutlineBrush), "rest: the rest outline");
                Assert.AreEqual(1.0, chrome.OutlineOpacity, "rest: outline opacity");

                ElementKit.ForceState(button, PrimitiveState.Hover);
                ElementKit.Settle();

                AssertColor(Brush("Brush_Button_Overlay_Hover"), chrome.OverlayBrush, "hover: the hover fill");
                Assert.AreEqual(Colors.Yellow, ElementKit.ColorOf(chrome.OutlineBrush), "hover: the hover outline");

                (button, chrome) = BuildButton();
                ElementKit.ForceState(button, PrimitiveState.Pressed);
                ElementKit.Settle();

                AssertColor(Brush("Brush_Button_Overlay_Pressed"), chrome.OverlayBrush, "pressed: the pressed fill hides the hover fill");
                Assert.AreEqual(Colors.Yellow, ElementKit.ColorOf(chrome.OutlineBrush), "pressed: the outline stays");

                (button, chrome) = BuildButton();
                ElementKit.ForceState(button, PrimitiveState.Focused);
                ElementKit.Settle();

                Assert.IsNull(chrome.OverlayBrush, "focused: no fill");
                Assert.AreEqual(Colors.Blue, ElementKit.ColorOf(chrome.OutlineBrush), "focused: the focus ring is the focus visual, not the outline");
                AssertColor(Brush("Brush_FocusHighlight"), chrome.BorderBrush, "focused: the border takes the focus colour");

                (button, chrome) = BuildButton();
                ElementKit.ForceState(button, PrimitiveState.Default);
                ElementKit.Settle();

                Assert.IsNull(chrome.OverlayBrush, "default: no fill at rest");
                AssertColor(Brush("Brush_Background_Defaulted"), chrome.Background, "default: the accent background");

                ElementKit.ForceState(button, PrimitiveState.Hover);
                ElementKit.Settle();

                AssertColor(Brush("Brush_Button_Default_Overlay_Hover"), chrome.OverlayBrush, "default and hover: the default hover fill");

                (button, chrome) = BuildButton();
                ElementKit.ForceState(button, PrimitiveState.Disabled);
                ElementKit.Settle();

                Assert.AreEqual((double)Application.Current.Resources["Opacity_DisabledContent"], chrome.OutlineOpacity, "disabled: the outline is dimmed with the content");
                AssertColor(Brush("Brush_Background_Disabled"), chrome.Background, "disabled: the disabled background");
            }
            finally
            {
                resources.Remove("Brush_Outline");
                resources.Remove("Brush_Outline_Hover");
                resources.Remove("Brush_Outline_Active");
            }
        });
    }

    [TestMethod]
    public void ASwitchOfTheTheme_WhileAnElementIsHovered_ChangesItsStateFill()
    {
        DarkUiTestHost.Run(() =>
        {
            var button = new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle) };
            var list = new ListBox();

            list.Items.Add(new ListBoxItem { Content = ElementKit.CreateContent(ContentKind.Rectangle) });

            var panel = new StackPanel();

            panel.Children.Add(button);
            panel.Children.Add(list);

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
                ThemeManager.Apply(Theme.Dark);
                window.Show();
                window.UpdateLayout();

                var item = (ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(0);

                ElementKit.ForceState(button, PrimitiveState.Hover);
                ElementKit.ForceState(item, PrimitiveState.Hover);
                ElementKit.Settle();

                ControlChrome buttonChrome = ElementKit.FindRequired<ControlChrome>(button);
                ControlChrome itemChrome = ElementKit.FindRequired<ControlChrome>(item);

                foreach (Theme theme in new[] { Theme.Dark, Theme.Light, Theme.Dark })
                {
                    ThemeManager.Apply(theme);
                    window.UpdateLayout();
                    ElementKit.Settle();

                    AssertColor(Brush("Brush_Button_Overlay_Hover"), buttonChrome.OverlayBrush, $"Button, {theme}");
                    AssertColor(Brush("Brush_List_Overlay_Hover"), itemChrome.OverlayBrush, $"ListBoxItem, {theme}");
                }

                ThemeManager.Apply(Theme.Light);
                ElementKit.Settle();

                Assert.AreNotEqual(Colors.White, ((SolidColorBrush)Brush("Brush_List_Overlay_Hover")).Color.ToString(), "the Light hover fill is not the Dark one");
            }
            finally
            {
                window.Close();
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    private static string? FocusVisualStyleOf(XElement template)
    {
        // The template is Setter.Value of the Template setter, which is a child of the Style.
        XElement? style = template.Ancestors().FirstOrDefault(static element => element.Name.LocalName == "Style");
        XElement? setter = style?.Elements().FirstOrDefault(static element => element.Name.LocalName == "Setter" && (string?)element.Attribute("Property") == "FocusVisualStyle");
        string? value = (string?)setter?.Attribute("Value");

        if (value is null)
            return null;

        Match match = FocusStyleReference().Match(value);

        return match.Success ? match.Groups["name"].Value : null;
    }

    private static (Button Button, ControlChrome Chrome) BuildButton()
    {
        var button = new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle) };
        var size = new Size(80, 30);

        button.Measure(size);
        button.Arrange(new Rect(size));
        button.UpdateLayout();
        ElementKit.Settle();

        return (button, ElementKit.FindRequired<ControlChrome>(button));
    }

    private static Brush Brush(string key)
        => (Brush)Application.Current.Resources[key];

    private static void AssertColor(Brush expected, Brush? actual, string message)
        => Assert.AreEqual(((SolidColorBrush)expected).Color, ((SolidColorBrush?)actual)?.Color, message);
}
