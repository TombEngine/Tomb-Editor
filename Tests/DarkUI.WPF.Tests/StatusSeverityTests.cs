using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Xml.Linq;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;

namespace DarkUI.WPF.Tests;

/// <summary>
/// <c>Status.Severity</c> and the <c>Brush_Status_*</c> brushes (R8 plan, C1): each template that reads the property draws the face and the frame of
/// the severity, the frame wins over the keyboard focus, a selected row keeps its selection colour, and a failed validation reports an error.
/// </summary>
[TestClass]
public class StatusSeverityTests
{
    private static readonly StatusSeverity[] s_severities = [StatusSeverity.Information, StatusSeverity.Success, StatusSeverity.Warning, StatusSeverity.Error];

    private sealed record Subject(string Name, Func<FrameworkElement> Create, Func<FrameworkElement, ControlChrome> Face, Func<FrameworkElement, ControlChrome> Frame);

    // The inputs and the button: the face and the frame belong to one chrome, except for the numeric box (the face is its text box, the frame its own chrome).
    private static readonly Subject[] s_inputs =
    [
        new("TextBox", static () => new TextBox(), Chrome, Chrome),
        new("Button", static () => new Button { Content = ElementKit.CreateContent(ContentKind.Rectangle) }, Chrome, Chrome),
        new("ComboBox", static () => new ComboBox(), Chrome, Chrome),
        new("SearchableComboBox", static () => new SearchableComboBox(), Chrome, Chrome),
        new("AutoCompleteBox", static () => new AutoCompleteBox(), static box => Chrome(ElementKit.FindRequiredPart(box, "PART_InputTextBox")), static box => Chrome(ElementKit.FindRequiredPart(box, "PART_InputTextBox"))),
        new("NumericUpDown", static () => new NumericUpDown { Value = 5, Minimum = 0, Maximum = 10, FormatString = " " }, static box => Chrome(ElementKit.FindRequiredPart(box, "PART_TextBox")), Chrome)
    ];

    [TestMethod]
    public void EveryInput_DrawsTheFaceAndTheFrameOfEachSeverity_OnEveryTheme()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                foreach (Subject subject in s_inputs)
                {
                    FrameworkElement element = Realize(subject.Create());
                    Color normalFace = ElementKit.ColorOf(subject.Face(element).Background);
                    Color normalFrame = ElementKit.ColorOf(subject.Frame(element).BorderBrush);

                    foreach (StatusSeverity severity in s_severities)
                    {
                        Status.SetSeverity(element, severity);
                        Settle(element);

                        Assert.AreEqual(BrushColor(severity, "Background"), ElementKit.ColorOf(subject.Face(element).Background), $"{theme} {subject.Name} {severity} face");
                        Assert.AreEqual(BrushColor(severity, "Border"), ElementKit.ColorOf(subject.Frame(element).BorderBrush), $"{theme} {subject.Name} {severity} frame");
                    }

                    Status.SetSeverity(element, StatusSeverity.None);
                    Settle(element);

                    Assert.AreEqual(normalFace, ElementKit.ColorOf(subject.Face(element).Background), $"{theme} {subject.Name} none face");
                    Assert.AreEqual(normalFrame, ElementKit.ColorOf(subject.Frame(element).BorderBrush), $"{theme} {subject.Name} none frame");
                }
            });
        }
    }

    [TestMethod]
    public void TheNumericBoxSpinners_TakeTheFrameOfTheSeverity()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var box = (NumericUpDown)Realize(new NumericUpDown { Value = 5, Minimum = 0, Maximum = 10, FormatString = " " });

            Status.SetSeverity(box, StatusSeverity.Warning);
            Settle(box);

            foreach (string part in new[] { "PART_IncreaseButton", "PART_DecreaseButton" })
                Assert.AreEqual(BrushColor(StatusSeverity.Warning, "Border"), ElementKit.ColorOf(Chrome(ElementKit.FindRequiredPart(box, part)).BorderBrush), part);
        });
    }

    [TestMethod]
    public void TheStatusFrame_WinsOverTheKeyboardFocus_OnAButtonAndAnInput()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            foreach (Subject subject in s_inputs.Where(static subject => subject.Name is "Button" or "TextBox" or "ComboBox"))
            {
                FrameworkElement element = Realize(subject.Create());

                Status.SetSeverity(element, StatusSeverity.Error);
                ElementKit.ForceState(element, PrimitiveState.Focused);
                Settle(element);

                Assert.AreEqual(BrushColor(StatusSeverity.Error, "Border"), ElementKit.ColorOf(subject.Frame(element).BorderBrush), subject.Name);
            }
        });
    }

    [TestMethod]
    public void AButtonWithAStatus_ShowsItOverTheDefaultFace_WithTheButtonText_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color buttonText = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Button_Text"));

                foreach (StatusSeverity severity in s_severities)
                {
                    var button = (Button)Realize(new Button { IsDefault = true, Content = "Ag" });

                    Status.SetSeverity(button, severity);
                    Settle(button);

                    Color face = ElementKit.ColorOf(Chrome(button).Background);
                    Color text = ElementKit.ColorOf(ElementKit.FindRequired<TextBlock>(button).Foreground);

                    Assert.AreEqual(BrushColor(severity, "Background"), face, $"{theme} {severity} face");
                    Assert.AreEqual(buttonText, text, $"{theme} {severity}: the text of a default button on a status face is the button text, not the default text");

                    double ratio = WcagContrast.Ratio(text, face);

                    if (ratio < 4.5)
                        low.Add($"{theme} {severity}: {ratio.ToString("0.00", CultureInfo.InvariantCulture)}");
                }
            });
        }

        Assert.AreEqual(0, low.Count, "The text of a default button with a status must reach 4.5:1: " + string.Join(", ", low));
    }

    [TestMethod]
    public void AListItemWithAStatus_ShowsItsFace_UntilItIsSelected()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var list = new ListBox { Width = 120, Height = 60 };
            var first = new ListBoxItem { Content = ElementKit.CreateContent(ContentKind.Rectangle) };
            var second = new ListBoxItem { Content = ElementKit.CreateContent(ContentKind.Rectangle) };

            list.Items.Add(first);
            list.Items.Add(second);
            Realize(list);

            Status.SetSeverity(second, StatusSeverity.Error);
            Settle(list);

            Assert.AreEqual(BrushColor(StatusSeverity.Error, "Background"), ElementKit.ColorOf(Chrome(second).Background), "unselected");

            ElementKit.ForceSelectionActive(list);
            second.IsSelected = true;
            Settle(list);

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection")), ElementKit.ColorOf(Chrome(second).Background), "selected");
        });
    }

    [TestMethod]
    public void ADataGridRowWithAStatus_ShowsItsFace_UntilItIsSelected()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, IsReadOnly = true, RowHeight = 14, Width = 160, Height = 100 };

            grid.Columns.Add(new DataGridTextColumn { Binding = new Binding("."), Width = 50 });
            grid.ItemsSource = new[] { "a", "b", "c" };
            Realize(grid);

            DataGridRow row = ElementKit.Descendants(grid).OfType<DataGridRow>().ElementAt(1);

            Status.SetSeverity(row, StatusSeverity.Warning);
            Settle(grid);

            Assert.AreEqual(BrushColor(StatusSeverity.Warning, "Background"), ElementKit.ColorOf(Chrome(row).Background), "unselected");

            ElementKit.ForceSelectionActive(grid);
            row.IsSelected = true;
            Settle(grid);

            Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Selection")), ElementKit.ColorOf(Chrome(row).Background), "selected");
        });
    }

    [TestMethod]
    public void AFailedValidation_SetsTheErrorSeverity_AndTheMessageAsTheToolTip()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var box = new TextBox { DataContext = new Model() };
            var binding = new Binding(nameof(Model.Name)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged };

            binding.ValidationRules.Add(new NoXRule());
            box.SetBinding(TextBox.TextProperty, binding);
            Realize(box);

            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(box));

            box.Text = "x";
            Settle(box);

            Assert.IsTrue(Validation.GetHasError(box));
            Assert.AreEqual(StatusSeverity.Error, Status.GetSeverity(box));
            Assert.AreEqual("No x.", box.ToolTip);
            Assert.AreEqual(BrushColor(StatusSeverity.Error, "Background"), ElementKit.ColorOf(Chrome(box).Background));

            box.Text = "y";
            Settle(box);

            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(box));
        });
    }

    [TestMethod]
    public void AnAutoCompleteBox_ReportsAFailedValidationLikeAnyInput()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var box = new AutoCompleteBox { DataContext = new Model() };
            var binding = new Binding(nameof(Model.Name)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged };

            binding.ValidationRules.Add(new NoXRule());
            box.SetBinding(AutoCompleteBox.TextProperty, binding);
            Realize(box);

            box.Text = "x";
            Settle(box);

            Assert.IsTrue(Validation.GetHasError(box));
            Assert.AreEqual(StatusSeverity.Error, Status.GetSeverity(box));
            Assert.AreEqual("No x.", box.ToolTip);
            Assert.AreEqual(BrushColor(StatusSeverity.Error, "Background"), ElementKit.ColorOf(Chrome(ElementKit.FindRequiredPart(box, "PART_InputTextBox")).Background));
            Assert.AreNotSame(Validation.GetErrorTemplate(new Border()), Validation.GetErrorTemplate(box), "no red adorner of WPF");

            box.Text = "y";
            Settle(box);

            Assert.AreEqual(StatusSeverity.None, Status.GetSeverity(box));
        });
    }

    [TestMethod]
    public void TheErrorToolTip_ReadsTheCurrentError_SoClearingAnErrorLogsNoBindingError()
    {
        // (Validation.Errors)[0] throws ArgumentOutOfRangeException in the binding while the errors are cleared; the current item of the collection view does not.
        foreach (string file in new[] { "TextBox", "ComboBox", "NumericUpDown", "SearchableComboBox", "AutoCompleteBox" })
        {
            SourceFile source = SourceScanner.Files.Single(candidate => candidate.RelativePath == $"DarkUI/DarkUI.WPF/Styles/{file}.xaml");

            Assert.IsTrue(source.Code.Contains("(Validation.Errors)/ErrorContent", StringComparison.Ordinal), file);
            Assert.IsFalse(source.Code.Contains("(Validation.Errors)[0]", StringComparison.Ordinal), file);
        }
    }

    [TestMethod]
    public void TheInputs_HaveNoErrorAdorner()
    {
        // The template of the style holds the placeholder and nothing else: the XAML says so, and the element does not keep the template of WPF.
        string[] files = ["TextBox", "ComboBox", "NumericUpDown", "SearchableComboBox", "AutoCompleteBox"];

        foreach (string file in files)
        {
            SourceFile source = SourceScanner.Files.Single(candidate => candidate.RelativePath == $"DarkUI/DarkUI.WPF/Styles/{file}.xaml");
            var setter = XDocument.Parse(source.Code).Descendants()
                .Single(static element => element.Name.LocalName == "Setter" && (string?)element.Attribute("Property") == "Validation.ErrorTemplate");
            XElement[] content = [.. setter.Descendants().Where(static element => element.Name.LocalName == "ControlTemplate").Elements()];

            Assert.AreEqual(1, content.Length, file);
            Assert.AreEqual("AdornedElementPlaceholder", content[0].Name.LocalName, file);
        }

        DarkUiTestHost.Run(() =>
        {
            ControlTemplate wpfDefault = Validation.GetErrorTemplate(new Border());

            foreach (FrameworkElement element in new FrameworkElement[] { new TextBox(), new ComboBox(), new NumericUpDown(), new SearchableComboBox(), new AutoCompleteBox() })
            {
                Realize(element);

                Assert.AreNotSame(wpfDefault, Validation.GetErrorTemplate(element), element.GetType().Name);
            }
        });
    }

    [TestMethod]
    public void TheInfoBarGlyph_TakesTheTextColourOfItsSeverity_AndNoneIsInformation()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                var expected = new Dictionary<StatusSeverity, string>
                {
                    [StatusSeverity.None] = "Brush_Text_Info",
                    [StatusSeverity.Information] = "Brush_Text_Info",
                    [StatusSeverity.Success] = "Brush_Status_Success_Border",
                    [StatusSeverity.Warning] = "Brush_Text_Warning",
                    [StatusSeverity.Error] = "Brush_Text_Error"
                };

                foreach ((StatusSeverity severity, string key) in expected)
                {
                    var bar = (InfoBar)Realize(new InfoBar { Severity = severity, Message = "m" }, 300, 80);
                    var mark = ElementKit.FindRequiredPart<System.Windows.Shapes.Path>(bar, "GlyphMark");
                    var ring = ElementKit.FindRequiredPart<System.Windows.Shapes.Ellipse>(bar, "GlyphRing");
                    Color colour = ElementKit.ColorOf((Brush)Application.Current.FindResource(key));

                    Assert.AreEqual(colour, ElementKit.ColorOf(mark.Stroke), $"{theme} {severity} mark");
                    Assert.AreEqual(colour, ElementKit.ColorOf(ring.Stroke), $"{theme} {severity} ring");
                }
            });
        }
    }

    [TestMethod]
    public void TheInfoBarGlyph_ReachesThreeToOne_OverTheSurfaceAndOverItsFace_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                (StatusSeverity Severity, string Glyph)[] glyphs =
                [
                    (StatusSeverity.Information, "Brush_Text_Info"),
                    (StatusSeverity.Success, "Brush_Status_Success_Border"),
                    (StatusSeverity.Warning, "Brush_Text_Warning"),
                    (StatusSeverity.Error, "Brush_Text_Error")
                ];

                Color surface = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Surface"));

                foreach ((StatusSeverity severity, string key) in glyphs)
                {
                    Color glyph = ElementKit.ColorOf((Brush)Application.Current.FindResource(key));

                    foreach ((string name, Color ground) in new[] { ("surface", surface), ("face", BrushColor(severity, "Background")) })
                    {
                        double ratio = WcagContrast.Ratio(glyph, ground);

                        if (ratio < 3.0)
                            low.Add($"{theme} {severity} on the {name}: {ratio.ToString("0.00", CultureInfo.InvariantCulture)}");
                    }
                }
            });
        }

        Assert.AreEqual(0, low.Count, "A glyph needs 3:1 over its ground: " + string.Join(", ", low));
    }

    [TestMethod]
    public void TheInfoBarBand_HasNoFrame_AHairlineUnderIt_AndTheFaceOfItsSeverity()
    {
        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                foreach (StatusSeverity severity in new[] { StatusSeverity.None, StatusSeverity.Information, StatusSeverity.Success, StatusSeverity.Warning, StatusSeverity.Error })
                {
                    var bar = (InfoBar)Realize(new InfoBar { Style = ElementKit.FindStyle("InfoBarBand"), Severity = severity, Message = "m" }, 300, 80);
                    var frame = ElementKit.FindRequiredPart<Border>(bar, "Frame");
                    StatusSeverity shown = severity == StatusSeverity.None ? StatusSeverity.Information : severity;

                    Assert.AreEqual(new Thickness(0, 0, 0, 1), frame.BorderThickness, $"{theme} {severity} thickness");
                    Assert.AreEqual(new Thickness(6, 4, 6, 4), frame.Padding, $"{theme} {severity} padding");
                    Assert.AreEqual(ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Border_Subtle")), ElementKit.ColorOf(frame.BorderBrush), $"{theme} {severity} hairline");
                    Assert.AreEqual(BrushColor(shown, "Background"), ElementKit.ColorOf(frame.Background), $"{theme} {severity} face");
                }
            });
        }
    }

    [TestMethod]
    public void TheTextColour_OnEveryStatusFace_ReachesFourPointFiveToOne_OnEveryTheme()
    {
        var low = new List<string>();

        foreach (Theme theme in DarkUiTestHost.Themes)
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                Color text = ElementKit.ColorOf((Brush)Application.Current.FindResource("Brush_Text"));

                foreach (StatusSeverity severity in s_severities)
                {
                    double ratio = WcagContrast.Ratio(text, BrushColor(severity, "Background"));

                    if (ratio < 4.5)
                        low.Add($"{theme} {severity}: {ratio.ToString("0.00", CultureInfo.InvariantCulture)}");
                }
            });
        }

        Assert.AreEqual(0, low.Count, "Color_Text on a status background must reach 4.5:1: " + string.Join(", ", low));
    }

    [TestMethod]
    public void TheDarkSeeds_AreTheValuesOfTheBrushesThatLevelSettingsHadAsLiterals()
    {
        var dark = ThemeDefinition.FromBuiltIn(Theme.Dark);

        Assert.AreEqual(Color.FromRgb(0x6C, 0x21, 0x21), dark.Colors["Color_Status_Error_Background"]);
        Assert.AreEqual(Color.FromRgb(0x35, 0x6B, 0x35), dark.Colors["Color_Status_Success_Background"]);
    }

    private static Color BrushColor(StatusSeverity severity, string part)
    {
        string name = severity switch
        {
            StatusSeverity.Information => "Info",
            StatusSeverity.Success => "Success",
            StatusSeverity.Warning => "Warning",
            StatusSeverity.Error => "Error",
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null)
        };

        return ElementKit.ColorOf((Brush)Application.Current.FindResource($"Brush_Status_{name}_{part}"));
    }

    private static ControlChrome Chrome(FrameworkElement element)
        => ElementKit.FindRequiredPart<ControlChrome>(element, "Chrome");

    private static FrameworkElement Realize(FrameworkElement element, double width = 160, double height = 60)
    {
        if (element.Width is double.NaN && element is not ToggleButton)
            element.MinWidth = 100;

        var surface = new Border { Width = width, Height = height, Child = element };

        surface.Measure(new Size(width, height));
        surface.Arrange(new Rect(0, 0, width, height));
        surface.UpdateLayout();
        ElementKit.Settle();

        return element;
    }

    private static void Settle(FrameworkElement element)
    {
        (element.Parent as FrameworkElement ?? element).UpdateLayout();
        ElementKit.Settle();
        (element.Parent as FrameworkElement ?? element).UpdateLayout();
    }

    private sealed class Model
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class NoXRule : ValidationRule
    {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo)
            => string.Equals(value as string, "x", StringComparison.Ordinal) ? new ValidationResult(false, "No x.") : ValidationResult.ValidResult;
    }
}
