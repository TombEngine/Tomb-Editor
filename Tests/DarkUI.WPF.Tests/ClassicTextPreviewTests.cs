using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// A small sample of the Classic theme (menu bar, an open menu, labels, a text box, a button and a list) at 96 dpi and 100% scale, drawn with
/// <see cref="RenderTargetBitmap"/> from a window that is never on screen, so no screen capture is involved. It is the generator of the before and
/// after previews of the theme-level text rendering: set <c>DARKUI_TEXT_PREVIEW_PATH</c> to a file name and run this class to write the sample there.
/// </summary>
[TestClass]
public class ClassicTextPreviewTests
{
    /// <summary>The environment variable that names the PNG file to write; without it the test only draws.</summary>
    public const string PathVariable = "DARKUI_TEXT_PREVIEW_PATH";

    [TestMethod]
    public void TheClassicSample_DrawsWithTextAndCanBeWrittenAsAPreview()
    {
        var bitmap = DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(Theme.WinRoomEdit);

                return DrawSample();
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });

        Assert.IsTrue(bitmap.PixelWidth > 300 && bitmap.PixelHeight > 150, $"{bitmap.PixelWidth}x{bitmap.PixelHeight}");
        Assert.AreEqual(96.0, bitmap.DpiX, 0.001);

        string? path = Environment.GetEnvironmentVariable(PathVariable);

        if (string.IsNullOrEmpty(path))
            return;

        RepoPaths.CreateDirectoryFor(path);
        ImageFiles.SavePng(bitmap, path);
    }

    /// <summary>Draws the sample on the applied theme: the controls on the left, the open File menu on the right.</summary>
    internal static BitmapSource DrawSample()
    {
        var file = new MenuItem { Header = "_File" };

        file.Items.Add(new MenuItem { Header = "_Open level..." });
        file.Items.Add(new MenuItem { Header = "_Save" });
        file.Items.Add(new MenuItem { Header = "E_xit" });

        var menu = new Menu { Items = { file, new MenuItem { Header = "_Edit" }, new MenuItem { Header = "_View" } } };
        var list = new ListBox { Height = 84, ItemsSource = new[] { "Room 1: Entrance", "Room 2: Pool", "Room 3: Library", "Room 4: Tomb" }, SelectedIndex = 1 };

        var content = new StackPanel { Width = 300, Margin = new Thickness(0, 0, 0, 8) };

        content.Children.Add(menu);

        var form = new StackPanel { Margin = new Thickness(8, 8, 8, 0) };

        form.Children.Add(new TextBlock { Text = "Level properties", FontWeight = FontWeights.Bold });
        form.Children.Add(new Label { Content = "Name:", Padding = new Thickness(0, 4, 0, 2) });
        form.Children.Add(new TextBox { Text = "Temple of Karnak 1024", Margin = new Thickness(0, 0, 0, 6) });
        form.Children.Add(new Label { Content = "Rooms:", Padding = new Thickness(0, 0, 0, 2) });
        form.Children.Add(list);
        form.Children.Add(new Button { Content = "Apply", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) });
        content.Children.Add(form);

        var surface = new Border { Child = content };

        surface.SetResourceReference(Border.BackgroundProperty, "Brush_Surface");

        var window = new Window
        {
            Style = (Style)Application.Current.FindResource("CustomWindowStyle"),
            Content = surface,
            Width = 340,
            Height = 360,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        try
        {
            window.Show();
            file.IsSubmenuOpen = true;
            window.UpdateLayout();
            ElementKit.Settle();

            var popup = ElementKit.Descendants(file).OfType<Popup>().First();
            var popupChild = (FrameworkElement)popup.Child;

            int sampleWidth = (int)Math.Ceiling(surface.ActualWidth);
            int sampleHeight = (int)Math.Ceiling(surface.ActualHeight);
            int popupWidth = (int)Math.Ceiling(popupChild.ActualWidth);
            int popupHeight = (int)Math.Ceiling(popupChild.ActualHeight);

            // The window is drawn as a whole and the sample is cut out of it: the text rendering of a theme is set on the root, and WPF applies
            // what a root sets to what is drawn from that root, so drawing the surface alone would draw it with the defaults.
            var windowImage = new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth), (int)Math.Ceiling(window.ActualHeight), 96.0, 96.0, PixelFormats.Pbgra32);

            windowImage.Render(window);

            var origin = surface.TranslatePoint(new Point(0, 0), window);
            var sample = new CroppedBitmap(windowImage, new Int32Rect((int)Math.Round(origin.X), (int)Math.Round(origin.Y), sampleWidth, sampleHeight));

            // A popup is a root of its own: its content is drawn from the popup child.
            var menuImage = new RenderTargetBitmap(popupWidth, popupHeight, 96.0, 96.0, PixelFormats.Pbgra32);

            menuImage.Render(popupChild);

            // The menu goes beside the sample at the height of the bar, on the surface colour.
            var composite = new DrawingVisual();

            using (DrawingContext context = composite.RenderOpen())
            {
                context.DrawRectangle((Brush)Application.Current.FindResource("Brush_Surface"), null, new Rect(0, 0, sampleWidth + popupWidth, sampleHeight));
                context.DrawImage(sample, new Rect(0, 0, sampleWidth, sampleHeight));
                context.DrawImage(menuImage, new Rect(sampleWidth, 0, popupWidth, popupHeight));
            }

            var result = new RenderTargetBitmap(sampleWidth + popupWidth, sampleHeight, 96.0, 96.0, PixelFormats.Pbgra32);

            result.Render(composite);
            result.Freeze();

            return result;
        }
        finally
        {
            window.Close();
        }
    }
}
