using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The placeholder of a search box and of a text box with <see cref="WatermarkService"/> starts where the typed text starts, so the caret of an empty box is on the first letter of the placeholder.
/// The test draws the box with the placeholder and with the same word typed, and finds the first drawn column and the horizontal center of the glyphs in each picture.
/// </summary>
[TestClass]
public class PlaceholderAlignmentTests
{
    private const string Word = "Search";
    private const double Tolerance = 0.5;

    // The weight of the glyphs of the placeholder (a text block) and of the typed text (the text view) differ by up to a third of a pixel at their edges, and the whole word is in the frame now that
    // the box does not clip it, so the center of the ink may differ by more than the first column may.
    private const double CenterTolerance = 0.75;

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    public void SearchBox_PlaceholderAndTypedTextStartAtTheSameX(Theme theme)
        => DarkUiTestHost.WithTheme(theme, () => AssertAligned(CreateSearchBox(), (box, text) => box.Text = text, box => box.Watermark = null, "SearchBox"));

    [TestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Light)]
    public void TextBoxWithWatermarkService_PlaceholderAndTypedTextStartAtTheSameX(Theme theme)
        => DarkUiTestHost.WithTheme(theme, () => AssertAligned(CreateTextBox(), (box, text) => box.Text = text, box => box.ClearValue(WatermarkService.WatermarkProperty), "TextBox"));

    [TestMethod]
    public void TextBoxWithPadding_PlaceholderAndTypedTextStartAtTheSameX()
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            TextBox box = CreateTextBox();

            box.Padding = new Thickness(7, 3, 0, 3);

            AssertAligned(box, (target, text) => target.Text = text, target => target.ClearValue(WatermarkService.WatermarkProperty), "TextBox with padding");
        });

    private static SearchBox CreateSearchBox()
        => new() { Watermark = Word };

    private static TextBox CreateTextBox()
    {
        var box = new TextBox();

        WatermarkService.SetWatermark(box, Word);

        return box;
    }

    private static void AssertAligned<T>(T box, Action<T, string> setText, Action<T> clearPlaceholder, string name)
        where T : FrameworkElement
    {
        var surface = new Border { Width = 220, Height = 40, Padding = new Thickness(8), Child = box };
        var decorator = new AdornerDecorator { Child = surface };
        var window = new Window
        {
            Content = decorator,
            Width = 260,
            Height = 120,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -10000,
            Top = -10000,
            ShowInTaskbar = false,
            ShowActivated = false
        };

        try
        {
            window.Show();
            Update(window);

            BitmapSource placeholder = Draw(decorator);
            Rect bounds = box.TransformToAncestor(decorator).TransformBounds(new Rect(box.RenderSize));

            setText(box, Word);
            Update(window);

            BitmapSource typed = Draw(decorator);

            setText(box, string.Empty);
            clearPlaceholder(box);
            Update(window);

            BitmapSource blank = Draw(decorator);

            // The icon of a search box is at the left of the text, so the search starts after it; the clear button is at the right.
            double from = box is SearchBox ? bounds.Left + 22 : bounds.Left + 2;
            double to = bounds.Left + 110;

            (double placeholderLeft, double placeholderCenter) = Measure(placeholder, blank, from, to, bounds);
            (double typedLeft, double typedCenter) = Measure(typed, blank, from, to, bounds);

            string report = $"{name}: placeholder first column {placeholderLeft}, centre {placeholderCenter:0.00}; typed first column {typedLeft}, centre {typedCenter:0.00}.";

            Console.WriteLine(report);
            Assert.AreEqual(typedLeft, placeholderLeft, Tolerance, report);
            Assert.AreEqual(typedCenter, placeholderCenter, CenterTolerance, report);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Update(Window window)
    {
        window.UpdateLayout();
        ElementKit.Settle();
        window.UpdateLayout();
    }

    private static BitmapSource Draw(FrameworkElement element)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96.0, 96.0, PixelFormats.Pbgra32);

        bitmap.Render(element);

        return bitmap;
    }

    // The first column that differs from the blank box, and the center of the difference, in the columns between from and to and the rows inside the frame.
    private static (double FirstColumn, double Center) Measure(BitmapSource picture, BitmapSource blank, double from, double to, Rect bounds)
    {
        byte[] drawn = ImageFiles.ReadPixels(picture);
        byte[] background = ImageFiles.ReadPixels(blank);
        int width = picture.PixelWidth;
        double first = double.NaN;
        double sum = 0.0;
        double weight = 0.0;

        for (int y = (int)bounds.Top + 3; y < (int)bounds.Bottom - 3; y++)
        {
            for (int x = (int)from; x < (int)to; x++)
            {
                int index = ((y * width) + x) * 4;
                int difference = 0;

                for (int channel = 0; channel < 3; channel++)
                    difference = Math.Max(difference, Math.Abs(drawn[index + channel] - background[index + channel]));

                if (difference < 12)
                    continue;

                if (double.IsNaN(first) || x < first)
                    first = x;

                sum += (x + 0.5) * difference;
                weight += difference;
            }
        }

        Assert.IsFalse(double.IsNaN(first), "Nothing was drawn.");

        return (first, sum / weight);
    }
}
