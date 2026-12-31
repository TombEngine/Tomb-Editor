using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The text of a search box and of a text box (the placeholder and the typed text) is drawn whole and on one baseline: the pictures of the box with the placeholder and with the same text typed have the same ink
/// bounds, the ink is as tall as the same text drawn free (no descender or ascender is clipped by the frame or the padding), and it sits at the height of the text of a plain text box, so a search box and a text box
/// side by side have their text on one line. The test measures the real pixels at 100 and 125 percent.
/// </summary>
[TestClass]
public class TextInkBoundsTests
{
    private const string Sample = "Search the problems";
    private const string Tall = "Agfy|(pq)";
    private const double Width = 240.0;
    private const double Height = 24.0;
    private const int InkThreshold = 40;

    [TestMethod]
    [DataRow(Theme.Dark, 1.0)]
    [DataRow(Theme.Dark, 1.25)]
    [DataRow(Theme.Light, 1.0)]
    [DataRow(Theme.Light, 1.25)]
    public void SearchBox_PlaceholderAndTypedTextShareOneBaselineAndAreNotClipped(Theme theme, double scale)
        => DarkUiTestHost.WithTheme(theme, () => AssertWhole(() => new SearchBox { Watermark = Sample }, (box, text) => box.Text = text, scale, leftOfInk: 24.0, rightOfInk: 200.0, "SearchBox"));

    [TestMethod]
    [DataRow(Theme.Dark, 1.0)]
    [DataRow(Theme.Dark, 1.25)]
    [DataRow(Theme.Light, 1.0)]
    [DataRow(Theme.Light, 1.25)]
    public void SearchBox_TallLettersAreNotClipped(Theme theme, double scale)
        => DarkUiTestHost.WithTheme(theme, () => AssertTallLettersAreWhole(() => new SearchBox { Watermark = Sample }, (box, text) => box.Text = text, scale, leftOfInk: 24.0, rightOfInk: 200.0, "SearchBox"));

    [TestMethod]
    [DataRow(Theme.Dark, 1.0)]
    [DataRow(Theme.Dark, 1.25)]
    public void TextBox_TallLettersAreNotClipped(Theme theme, double scale)
        => DarkUiTestHost.WithTheme(theme, () => AssertTallLettersAreWhole(() => new TextBox(), (box, text) => box.Text = text, scale, leftOfInk: 2.0, rightOfInk: 200.0, "TextBox"));

    private static void AssertWhole<T>(Func<T> create, Action<T, string> setText, double scale, double leftOfInk, double rightOfInk, string name)
        where T : TextBoxBase
    {
        T box = create();

        (InkBounds placeholder, InkBounds typed, InkBounds free) = Measure(box, setText, Sample, scale, leftOfInk, rightOfInk);

        string report = $"{name} at {scale:P0}: placeholder {placeholder}, typed {typed}, free {free}, frame {Height * scale} px.";

        Console.WriteLine(report);

        Assert.AreEqual(typed.Top, placeholder.Top, 1, "The placeholder and the typed text start at one height. " + report);
        Assert.AreEqual(typed.Bottom, placeholder.Bottom, 1, "The placeholder and the typed text share one baseline and one descender depth. " + report);
        AssertWholeInFrame(typed, free, scale, Sample, report);
        AssertWholeInFrame(placeholder, free, scale, Sample, report);
    }

    private static void AssertTallLettersAreWhole<T>(Func<T> create, Action<T, string> setText, double scale, double leftOfInk, double rightOfInk, string name)
        where T : TextBoxBase
    {
        T box = create();

        (_, InkBounds typed, InkBounds free) = Measure(box, setText, Tall, scale, leftOfInk, rightOfInk);

        string report = $"{name} at {scale:P0}: typed {typed}, free {free}, frame {Height * scale} px.";

        Console.WriteLine(report);
        AssertWholeInFrame(typed, free, scale, Tall, report);
    }

    // The ink is as tall as the same text drawn free, inside the frame (one device pixel of border at the top and the bottom), and at the height of the text of a plain text box, one device pixel apart at most.
    private static void AssertWholeInFrame(InkBounds ink, InkBounds free, double scale, string text, string report)
    {
        Assert.IsTrue(ink.Height >= free.Height - 1, "A letter is clipped: the ink is shorter than the same text drawn free. " + report);
        Assert.IsTrue(ink.Top >= Math.Ceiling(scale), "The ink touches the top frame. " + report);
        Assert.IsTrue(ink.Bottom <= (Height * scale) - Math.Ceiling(scale) - 1, "The ink touches the bottom frame. " + report);

        InkBounds plain = PlainTextBoxInk(text, scale);

        Assert.AreEqual(plain.Top, ink.Top, 1, "The text is not on the line of the text of a plain text box (" + plain + "). " + report);
        Assert.AreEqual(plain.Bottom, ink.Bottom, 1, "The text is not on the line of the text of a plain text box (" + plain + "). " + report);
    }

    private static InkBounds PlainTextBoxInk(string text, double scale)
    {
        var box = new TextBox();
        BitmapSource empty = Draw(box, scale);

        box.Text = text;

        BitmapSource typed = Draw(box, scale);

        return InkOf(typed, empty, scale, 2.0, 200.0);
    }

    private static (InkBounds Placeholder, InkBounds Typed, InkBounds Free) Measure<T>(T box, Action<T, string> setText, string text, double scale, double leftOfInk, double rightOfInk)
        where T : TextBoxBase
    {
        // The empty box has neither the placeholder nor text: what the other pictures are measured against.
        string? watermark = (box as SearchBox)?.Watermark;

        if (box is SearchBox bare)
            bare.Watermark = null;

        BitmapSource empty = Draw(box, scale);

        if (box is SearchBox restored)
            restored.Watermark = watermark;

        BitmapSource placeholder = Draw(box, scale);

        setText(box, text);

        BitmapSource typed = Draw(box, scale);

        setText(box, string.Empty);

        // The same text drawn free, in the font of the box: the height that the ink has to have.
        var reference = new TextBlock { Text = text, FontFamily = box.FontFamily, FontSize = box.FontSize, Foreground = Brushes.White };
        BitmapSource free = DrawFree(reference, scale);

        InkBounds placeholderInk = watermark is null ? default : InkOf(placeholder, empty, scale, leftOfInk, rightOfInk);

        return (placeholderInk, InkOf(typed, empty, scale, leftOfInk, rightOfInk), FreeInk(free));
    }

    private static BitmapSource Draw(TextBoxBase box, double scale)
    {
        // The box sits on a host of its own size, as in a layout; the host keeps the scale of this picture only.
        var host = new Border { Width = Width, Height = Height, Child = box, SnapsToDevicePixels = true, UseLayoutRounding = true };
        var size = new Size(Width, Height);

        VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
        host.Measure(size);
        host.Arrange(new Rect(size));
        host.UpdateLayout();
        ElementKit.Settle();
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)Math.Round(Width * scale), (int)Math.Round(Height * scale), 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);

        bitmap.Render(host);

        host.Child = null;

        return bitmap;
    }

    private static BitmapSource DrawFree(FrameworkElement element, double scale)
    {
        var host = new Border { Child = element, Padding = new Thickness(4), SnapsToDevicePixels = true, UseLayoutRounding = true, Background = Brushes.Black };

        VisualTreeHelper.SetRootDpi(host, new DpiScale(scale, scale));
        host.Measure(new Size(400, 100));
        host.Arrange(new Rect(host.DesiredSize));
        host.UpdateLayout();

        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(host.ActualWidth * scale), (int)Math.Ceiling(host.ActualHeight * scale), 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);

        bitmap.Render(host);

        host.Child = null;

        return bitmap;
    }

    // The ink of a free text: the rows with a pixel that is not the black background.
    private static InkBounds FreeInk(BitmapSource picture)
    {
        byte[] pixels = ImageFiles.ReadPixels(picture);
        int width = picture.PixelWidth;
        int top = int.MaxValue;
        int bottom = -1;

        for (int y = 0; y < picture.PixelHeight; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = ((y * width) + x) * 4;

                if (Math.Max(pixels[index], Math.Max(pixels[index + 1], pixels[index + 2])) < InkThreshold)
                    continue;

                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        }

        return new InkBounds(top, bottom, 0, 0);
    }

    // The ink of a box: the pixels that differ from the picture of the empty box, between the icon and the clear button.
    private static InkBounds InkOf(BitmapSource picture, BitmapSource empty, double scale, double leftOfInk, double rightOfInk)
    {
        byte[] drawn = ImageFiles.ReadPixels(picture);
        byte[] background = ImageFiles.ReadPixels(empty);
        int width = picture.PixelWidth;
        int top = int.MaxValue;
        int bottom = -1;
        int left = int.MaxValue;
        int right = -1;

        for (int y = 0; y < picture.PixelHeight; y++)
        {
            for (int x = (int)(leftOfInk * scale); x < (int)(rightOfInk * scale); x++)
            {
                int index = ((y * width) + x) * 4;
                int difference = 0;

                for (int channel = 0; channel < 3; channel++)
                    difference = Math.Max(difference, Math.Abs(drawn[index + channel] - background[index + channel]));

                if (difference < InkThreshold)
                    continue;

                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
                left = Math.Min(left, x);
                right = Math.Max(right, x);
            }
        }

        Assert.IsTrue(bottom >= 0, "Nothing was drawn.");

        return new InkBounds(top, bottom, left, right);
    }

    private readonly record struct InkBounds(int Top, int Bottom, int Left, int Right)
    {
        public int Height => Bottom - Top + 1;
    }
}
