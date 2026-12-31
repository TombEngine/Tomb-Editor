using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The caption buttons of <c>CustomWindowStyle</c>: Minimize, Maximize and Close are one button with one template, so that the
/// bevel and the border of a theme (Classic has them) are the same on all three. Close differs only by its red hover and press. The restore
/// glyph draws the visible edges of the window behind and no fill, so that it looks right on any face.
/// </summary>
[TestClass]
public class WindowCaptionButtonTests
{
    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.WinRoomEdit)]
    public void TheCloseButton_HasTheChromeOfTheMinimizeButton(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            using var host = new CaptionHost();

            Button minimize = host.Button("btnMinimize");
            Button close = host.Button("btnClose");

            ControlChrome minimizeChrome = ElementKit.FindRequired<ControlChrome>(minimize);
            ControlChrome closeChrome = ElementKit.FindRequired<ControlChrome>(close);

            Assert.AreSame(minimize.Template, close.Template, "One template draws all the caption buttons.");
            Assert.AreEqual(minimizeChrome.BorderThickness, closeChrome.BorderThickness, "The border thickness.");
            Assert.AreEqual(minimizeChrome.BevelStyle, closeChrome.BevelStyle, "The bevel style.");
            Assert.AreEqual(ElementKit.ColorOf(minimizeChrome.LightEdgeBrush), ElementKit.ColorOf(closeChrome.LightEdgeBrush), "The light bevel edge.");
            Assert.AreEqual(ElementKit.ColorOf(minimizeChrome.DarkEdgeBrush), ElementKit.ColorOf(closeChrome.DarkEdgeBrush), "The dark bevel edge.");
            Assert.AreEqual(ElementKit.ColorOf(minimizeChrome.BorderBrush), ElementKit.ColorOf(closeChrome.BorderBrush), "The border brush.");
        });
    }

    [TestMethod]
    public void TheClassicCloseButton_DrawsTheBevel()
    {
        DarkUiTestHost.WithTheme(Theme.WinRoomEdit, () =>
        {
            using var host = new CaptionHost();

            ControlChrome chrome = ElementKit.FindRequired<ControlChrome>(host.Button("btnClose"));

            Assert.AreNotEqual(BevelStyle.None, chrome.BevelStyle);
            Assert.IsTrue(ElementKit.ColorOf(chrome.LightEdgeBrush).A > 0, "The light edge draws.");
            Assert.IsTrue(ElementKit.ColorOf(chrome.DarkEdgeBrush).A > 0, "The dark edge draws.");
            Assert.AreEqual(new Thickness(1), chrome.BorderThickness);
        });
    }

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.WinRoomEdit)]
    public void TheCloseButton_IsRedOnHoverAndDarkRedWhenPressed(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            using var hovered = new CaptionHost();
            Button hoveredButton = hovered.Button("btnClose");

            ElementKit.ForceState(hoveredButton, PrimitiveState.Hover);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromRgb(0xF0, 0x14, 0x28), ElementKit.ColorOf(ElementKit.FindRequired<ControlChrome>(hoveredButton).OverlayBrush), "Hover.");

            using var pressed = new CaptionHost();
            Button pressedButton = pressed.Button("btnClose");

            ElementKit.ForceState(pressedButton, PrimitiveState.Pressed);
            ElementKit.Settle();

            Assert.AreEqual(Color.FromRgb(0x94, 0x0A, 0x14), ElementKit.ColorOf(ElementKit.FindRequired<ControlChrome>(pressedButton).OverlayBrush), "Pressed.");
        });
    }

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.WinRoomEdit)]
    public void TheRestoreGlyph_HasNoFill_AndIsDrawnWithTheGlyphBrush(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            using var host = new CaptionHost();

            var glyph = host.Part<Control>("iconRestore");

            glyph.Visibility = Visibility.Visible;
            ElementKit.Settle();
            host.Window.UpdateLayout();

            var shapes = ElementKit.Descendants(glyph).OfType<Shape>().ToList();
            Color glyphColor = ElementKit.ColorOf(ElementKit.FindRequired<Rectangle>(host.Part<Control>("iconMaximize")).Stroke);

            Assert.IsTrue(shapes.Count >= 2, "The front window and the visible edges of the back one.");

            foreach (Shape shape in shapes)
            {
                Assert.IsTrue(shape.Fill is null || ElementKit.ColorOf(shape.Fill).A == 0, shape.GetType().Name + " has a fill; it would show on a face that is not the surface.");
                Assert.IsNotNull(shape.Stroke, shape.GetType().Name + " has no stroke.");
                Assert.AreEqual(glyphColor, ElementKit.ColorOf(shape.Stroke), shape.GetType().Name + " is not drawn with the glyph brush.");
            }
        });
    }

    [TestMethod]
    [DataRow(Theme.Dark, "Normal")]
    [DataRow(Theme.Dark, "Hover")]
    [DataRow(Theme.Light, "Pressed")]
    [DataRow(Theme.WinRoomEdit, "Normal")]
    [DataRow(Theme.WinRoomEdit, "Hover")]
    [DataRow(Theme.WinRoomEdit, "Pressed")]
    public void TheRestoreGlyph_ShowsTheFaceInsideTheFrontWindow(Theme theme, string stateName)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            using var host = new CaptionHost();

            Button button = host.Button("btnRestore");

            host.Part<UIElement>("iconMaximize").Visibility = Visibility.Collapsed;
            host.Part<UIElement>("iconRestore").Visibility = Visibility.Visible;

            ElementKit.ForceState(button, Enum.Parse<PrimitiveState>(stateName));
            ElementKit.Settle();
            host.Window.UpdateLayout();

            var glyph = host.Part<FrameworkElement>("iconRestore");
            Point origin = glyph.TranslatePoint(new Point(0.0, 0.0), button);
            BitmapSource image = host.Render(button);
            int stride = image.PixelWidth * 4;
            byte[] pixels = ImageFiles.ReadPixels(image);

            Color PixelAt(double x, double y)
            {
                int offset = ((int)Math.Round(origin.Y + y) * stride) + ((int)Math.Round(origin.X + x) * 4);

                return Color.FromRgb(pixels[offset + 2], pixels[offset + 1], pixels[offset]);
            }

            // The corner of the glyph box that no edge touches, and the middle of the front window.
            Assert.AreEqual(PixelAt(0.0, 0.0), PixelAt(5.0, 7.0), "The inside of the front window is the face of the button.");
        });
    }

    [TestMethod]
    public void TheTitleBar_DrawsTheTitleBarPair_NotTheFrameOfTheWindowAndTheTextColor_ActiveAndInactive()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                // The bar, the frame and the text of the window are four unrelated colors, as in a high contrast theme.
                ThemeDefinition definition = ThemeResolver.Resolve(
                    "Probe",
                    VsCodeThemeKind.Dark,
                    new Dictionary<string, Color>
                    {
                        ["titleBar.activeBackground"] = Color.FromRgb(0x10, 0x20, 0x30),
                        ["titleBar.activeForeground"] = Color.FromRgb(0xFF, 0xE9, 0xA0),
                        ["titleBar.inactiveBackground"] = Color.FromRgb(0x30, 0x20, 0x10),
                        ["titleBar.inactiveForeground"] = Color.FromRgb(0xA0, 0xE9, 0xFF),
                        ["window.activeBorder"] = Color.FromRgb(0xCC, 0x22, 0x22),
                        ["foreground"] = Color.FromRgb(0x22, 0xCC, 0x22)
                    },
                    new Dictionary<string, Color>());

                ThemeManager.Apply(definition);

                Color Token(string name) => definition.Colors[name];

                Assert.AreNotEqual(Token("Color_TitleBar_Background"), Token("Color_Window_Frame"), "The probe draws the bar and the frame in two colors.");
                Assert.AreNotEqual(Token("Color_TitleBar_Foreground"), Token("Color_Text"), "The probe draws the bar text and the window text in two colors.");

                using var host = new CaptionHost();

                // An unshown-activation window is inactive.
                AssertBar(host, Token("Color_TitleBar_Background_Inactive"), Token("Color_TitleBar_Foreground_Inactive"), "inactive");

                ElementKit.SetReadOnly(host.Window, typeof(Window), "IsActivePropertyKey", true);
                ElementKit.Settle();

                AssertBar(host, Token("Color_TitleBar_Background"), Token("Color_TitleBar_Foreground"), "active");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    [DataRow("Hover")]
    [DataRow("Pressed")]
    public void TheCloseGlyph_IsWhiteOnTheRedHoverAndPress_WhateverTheTitleBarForeground(string stateName)
    {
        DarkUiTestHost.WithTheme(Theme.Light, () =>
        {
            using var host = new CaptionHost();
            Button close = host.Button("btnClose");

            ElementKit.ForceState(close, Enum.Parse<PrimitiveState>(stateName));
            ElementKit.Settle();

            Assert.AreEqual(Colors.White, ElementKit.ColorOf(close.Foreground), "The foreground of the button.");

            foreach (Line line in ElementKit.Descendants(close).OfType<Line>())
                Assert.AreEqual(Colors.White, ElementKit.ColorOf(line.Stroke), "The glyph.");
        });
    }

    [TestMethod]
    public void TheCaptionButtons_HaveNoRestingOutlineInAHighContrastTheme_AndKeepTheHoverOutlineAndTheRedOfClose()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeDefinition definition = ThemeResolver.Resolve(
                    "Probe",
                    VsCodeThemeKind.HighContrastLight,
                    new Dictionary<string, Color>
                    {
                        ["contrastBorder"] = Color.FromRgb(0x0F, 0x4A, 0x85),
                        ["contrastActiveBorder"] = Color.FromRgb(0xB5, 0x20, 0x0D)
                    },
                    new Dictionary<string, Color>());

                ThemeManager.Apply(definition);

                Assert.IsTrue(definition.Colors["Color_Outline"].A > 0, "The probe theme outlines its buttons.");
                Assert.IsTrue(definition.Colors["Color_Outline_Hover"].A > 0, "The probe theme outlines a hovered button.");

                using var host = new CaptionHost();

                host.Window.Content = new Button { Content = "Plain" };
                host.Window.UpdateLayout();

                Assert.IsTrue(ElementKit.ColorOf(ElementKit.FindRequired<ControlChrome>(host.Window.Content as Button ?? throw new AssertFailedException("The plain button.")).OutlineBrush).A > 0, "A plain button has its outline at rest.");

                foreach (string name in new[] { "btnMinimize", "btnRestore", "btnClose" })
                {
                    Assert.AreEqual(0, ElementKit.ColorOf(ElementKit.FindRequired<ControlChrome>(host.Button(name)).OutlineBrush).A, name + " rests without an outline.");
                }

                foreach (string name in new[] { "btnMinimize", "btnRestore", "btnClose" })
                {
                    using var hovered = new CaptionHost();
                    Button button = hovered.Button(name);

                    ElementKit.ForceState(button, PrimitiveState.Hover);
                    ElementKit.Settle();

                    ControlChrome chrome = ElementKit.FindRequired<ControlChrome>(button);

                    Assert.AreEqual(definition.Colors["Color_Outline_Hover"], ElementKit.ColorOf(chrome.OutlineBrush), name + " keeps the hover outline.");

                    if (name == "btnClose")
                        Assert.AreEqual(Color.FromRgb(0xF0, 0x14, 0x28), ElementKit.ColorOf(chrome.OverlayBrush), "Close stays red.");
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheTitleBarBorder_IsTheContrastBorderOfAHighContrastTheme_AndNothingInTheOthers_AndTakesNoRoom()
    {
        DarkUiTestHost.Run(() =>
        {
            try
            {
                Color blue = Color.FromRgb(0x0F, 0x4A, 0x85);

                ThemeDefinition dark = ThemeResolver.Resolve("Probe", VsCodeThemeKind.Dark, new Dictionary<string, Color> { ["contrastBorder"] = blue }, new Dictionary<string, Color>());
                ThemeDefinition contrast = ThemeResolver.Resolve("Probe", VsCodeThemeKind.HighContrastLight, new Dictionary<string, Color> { ["contrastBorder"] = blue }, new Dictionary<string, Color>());

                Assert.AreEqual(0, dark.Colors["Color_TitleBar_Border"].A, "VS Code draws no title bar border in a dark theme.");
                Assert.AreEqual(blue, contrast.Colors["Color_TitleBar_Border"], "A high contrast theme draws it in the contrast border.");

                ThemeManager.Apply(dark);

                using var plain = new CaptionHost();
                double barHeight = plain.Part<FrameworkElement>("titleBar").ActualHeight;

                ThemeManager.Apply(contrast);

                using var host = new CaptionHost();
                var line = host.Part<Border>("titleBarBorder");

                Assert.AreEqual(blue, ElementKit.ColorOf(line.Background));
                Assert.AreEqual(1.0, line.ActualHeight);
                Assert.AreEqual(VerticalAlignment.Bottom, line.VerticalAlignment);
                Assert.AreEqual(barHeight, host.Part<FrameworkElement>("titleBar").ActualHeight, "The line takes no room.");
                Assert.AreEqual(host.Part<FrameworkElement>("titleBar").ActualHeight, line.TranslatePoint(new Point(0.0, 1.0), host.Part<FrameworkElement>("titleBar")).Y, 0.5, "The line is inside the bottom of the bar.");
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheCaptionButtons_HaveNamesForAScreenReader()
    {
        DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            using var host = new CaptionHost();

            Assert.AreEqual("Minimize", AutomationProperties.GetName(host.Button("btnMinimize")));
            Assert.AreEqual("Maximize", AutomationProperties.GetName(host.Button("btnRestore")));
            Assert.AreEqual("Close", AutomationProperties.GetName(host.Button("btnClose")));
        });
    }

    private static void AssertBar(CaptionHost host, Color background, Color foreground, string state)
    {
        Assert.AreEqual(background, ElementKit.ColorOf(host.Part<Grid>("titleBar").Background), state + ": the bar.");
        Assert.AreEqual(foreground, ElementKit.ColorOf(host.Part<TextBlock>("titleText").Foreground), state + ": the title.");

        var shapes = new List<Shape>();

        shapes.AddRange(ElementKit.Descendants(host.Button("btnMinimize")).OfType<Shape>());

        foreach (string name in new[] { "iconMaximize", "iconRestore" })
        {
            var icon = host.Part<Control>(name);

            icon.Visibility = Visibility.Visible;
            host.Window.UpdateLayout();
            ElementKit.Settle();
            shapes.AddRange(ElementKit.Descendants(icon).OfType<Shape>());
        }

        shapes.AddRange(ElementKit.Descendants(host.Button("btnClose")).OfType<Shape>());

        Assert.IsTrue(shapes.Count >= 6, "The glyphs of the three buttons.");

        foreach (Shape shape in shapes)
            Assert.AreEqual(foreground, ElementKit.ColorOf(shape.Stroke), state + ": " + shape.GetType().Name + " of a caption glyph.");
    }

    /// <summary>Draws the title bar of a window in every theme, state and window state to the folder named by DARKUI_RENDER_DIR. It does nothing when the variable is not set.</summary>
    [TestMethod]
    public void TheTitleBar_RendersToTheFolderOfTheRenderVariable()
    {
        string? folder = Environment.GetEnvironmentVariable("DARKUI_RENDER_DIR");

        if (string.IsNullOrEmpty(folder))
            return;

        foreach (Theme theme in new[] { Theme.WinRoomEdit, Theme.Dark, Theme.Light, Theme.Black })
        {
            DarkUiTestHost.WithTheme(theme, () =>
            {
                const double scale = 3.0;
                string[] states = ["Normal", "Hover", "Pressed"];
                var cells = new List<BitmapSource>();

                foreach (string stateName in states)
                {
                    foreach (bool maximized in new[] { false, true })
                    {
                        using var host = new CaptionHost();

                        host.Part<UIElement>("iconMaximize").Visibility = maximized ? Visibility.Collapsed : Visibility.Visible;
                        host.Part<UIElement>("iconRestore").Visibility = maximized ? Visibility.Visible : Visibility.Collapsed;

                        foreach (string name in new[] { "btnMinimize", "btnRestore", "btnClose" })
                            ElementKit.ForceState(host.Button(name), Enum.Parse<PrimitiveState>(stateName));

                        ElementKit.Settle();
                        host.Window.UpdateLayout();
                        cells.Add(host.Render(host.Part<FrameworkElement>("titleBar")));
                    }
                }

                var sheet = new DrawingVisual();
                int cellWidth = cells[0].PixelWidth;
                int cellHeight = cells[0].PixelHeight;

                using (DrawingContext context = sheet.RenderOpen())
                {
                    context.DrawRectangle(Brushes.Magenta, null, new Rect(0.0, 0.0, 2 * cellWidth * scale + 12.0, 3 * cellHeight * scale + 16.0));

                    for (int i = 0; i < cells.Count; i++)
                    {
                        var target = new Rect(4.0 + (i % 2 * (cellWidth * scale + 4.0)), 4.0 + (i / 2 * (cellHeight * scale + 4.0)), cellWidth * scale, cellHeight * scale);

                        RenderOptions.SetBitmapScalingMode(sheet, BitmapScalingMode.NearestNeighbor);
                        context.DrawImage(cells[i], target);
                    }
                }

                var result = new RenderTargetBitmap((int)Math.Ceiling(2 * cellWidth * scale + 12.0), (int)Math.Ceiling(3 * cellHeight * scale + 16.0), 96.0, 96.0, PixelFormats.Pbgra32);

                result.Render(sheet);
                ImageFiles.SavePng(result, System.IO.Path.Combine(folder, "captionbuttons-" + theme + ".png"));
            });
        }
    }

    private sealed class CaptionHost : IDisposable
    {
        public CaptionHost()
        {
            Window = new Window
            {
                Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
                Content = new Border(),
                Width = 300,
                Height = 120,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            Window.Show();
            Window.UpdateLayout();
            ElementKit.Settle();
        }

        public Window Window { get; }

        public Button Button(string name)
            => Part<Button>(name);

        public T Part<T>(string name)
            where T : class
            => Window.Template.FindName(name, Window) as T ?? throw new AssertFailedException("No " + name + " in the template of the window.");

        public BitmapSource Render(FrameworkElement element)
        {
            // The window is drawn as a whole and the element is cut out of it, as the text rendering of a theme is set on the root.
            var image = new RenderTargetBitmap((int)Math.Ceiling(Window.ActualWidth), (int)Math.Ceiling(Window.ActualHeight), 96.0, 96.0, PixelFormats.Pbgra32);

            image.Render(Window);

            Point origin = element.TranslatePoint(new Point(0.0, 0.0), Window);
            var cut = new CroppedBitmap(image, new Int32Rect((int)Math.Round(origin.X), (int)Math.Round(origin.Y), (int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight)));

            cut.Freeze();

            return cut;
        }

        public void Dispose()
            => Window.Close();
    }
}
