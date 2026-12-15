using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DarkUI.WPF.Tests.Infrastructure;

internal enum PixelMode
{
    /// <summary>The content of the pixel golden: text-free, so the pixels do not depend on the text rendering of the machine.</summary>
    TextFree,

    /// <summary>The content of the A/B gallery: the text "Ag" wherever a primitive takes text. Only ever compared with another render from the same machine.</summary>
    WithText
}

/// <summary>
/// Draws every primitive of the <see cref="PrimitiveCatalog"/> in each of its states, offscreen, into one image per theme: a row for each
/// primitive, and a column for the normal state and for each forced state. Drawn text-free it is the pixel golden; drawn with text it is the
/// gallery of the Dark A/B render.
/// </summary>
internal sealed class PixelSheet
{
    /// <summary>The width of one column. It is wider than every cell, so a cell never touches the next one.</summary>
    public const int ColumnWidth = 128;

    private readonly List<(Primitive Primitive, int Top, int Height)> _rows = [];

    private PixelSheet(BitmapSource image, IReadOnlyList<(Primitive Primitive, int Top, int Height)> rows)
    {
        Image = image;
        _rows.AddRange(rows);
    }

    public BitmapSource Image { get; }

    /// <summary>The primitives that the sheet draws, with the state of each column.</summary>
    public static IEnumerable<Primitive> Drawn
        => PrimitiveCatalog.All.Where(static primitive => primitive.DrawsPixels);

    /// <summary>Names the primitive and the state that a pixel of the sheet belongs to, for the failure message.</summary>
    public string Describe(int x, int y)
    {
        foreach ((Primitive primitive, int top, int height) in _rows)
        {
            if (y < top || y >= top + height)
                continue;

            int column = x / ColumnWidth;

            return column == 0
                ? $"{primitive.Name}/Normal"
                : column - 1 < primitive.States.Length ? $"{primitive.Name}/{primitive.States[column - 1]}" : $"{primitive.Name}/(empty column {column})";
        }

        return $"(below the last row, y {y})";
    }

    /// <summary>
    /// Draws the sheet on the palette that is applied now. Run it on the dispatcher thread of <see cref="DarkUiTestHost"/>.
    /// </summary>
    public static PixelSheet Draw(PixelMode mode = PixelMode.TextFree)
    {
        Primitive[] primitives = [.. Drawn];
        int columns = 1 + primitives.Max(static primitive => primitive.States.Length);
        int width = columns * ColumnWidth;
        int height = primitives.Sum(static primitive => (int)primitive.Cell.Height);
        int stride = width * 4;

        var pixels = new byte[stride * height];
        Color background = ((SolidColorBrush)Application.Current.FindResource("Brush_Background")).Color;

        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = background.B;
            pixels[i + 1] = background.G;
            pixels[i + 2] = background.R;
            pixels[i + 3] = 255;
        }

        var rows = new List<(Primitive, int, int)>();
        int top = 0;

        foreach (Primitive primitive in primitives)
        {
            int cellHeight = (int)primitive.Cell.Height;
            PrimitiveState[] states = [PrimitiveState.Normal, .. primitive.States];

            for (int column = 0; column < states.Length; column++)
                Blit(pixels, stride, DrawCell(primitive, states[column], mode), column * ColumnWidth, top);

            rows.Add((primitive, top, cellHeight));
            top += cellHeight;
        }

        var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);

        image.Freeze();

        return new PixelSheet(image, rows);
    }

    /// <summary>Draws one primitive in one state on the surface of the theme, at 96 dpi.</summary>
    public static BitmapSource DrawCell(Primitive primitive, PrimitiveState state, PixelMode mode = PixelMode.TextFree)
    {
        FrameworkElement element = primitive.Build(ContentOf(primitive, mode));

        if (primitive.IsDetached)
            return DrawDetachedCell(primitive, element, state);

        var surface = new Border { Width = primitive.Cell.Width, Height = primitive.Cell.Height, Padding = new Thickness(8), Child = element };

        surface.SetResourceReference(Border.BackgroundProperty, "Brush_Background");

        Layout(surface);

        if (primitive.HidesTemplateText && mode == PixelMode.TextFree)
        {
            foreach (TextBlock text in ElementKit.Descendants(element).OfType<TextBlock>())
                text.Visibility = Visibility.Hidden;
        }

        if (state != PrimitiveState.Normal)
        {
            ElementKit.ForceState(primitive.StateTarget?.Invoke(element, state) ?? element, state);
            Layout(surface);
        }

        var bitmap = new RenderTargetBitmap((int)primitive.Cell.Width, (int)primitive.Cell.Height, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(surface);

        return bitmap;
    }

    private static ContentKind ContentOf(Primitive primitive, PixelMode mode)
    {
        if (mode == PixelMode.TextFree)
            return primitive.PixelContent;

        if (primitive.Contents.Contains(ContentKind.IconAndText))
            return ContentKind.IconAndText;

        return primitive.Contents.Contains(ContentKind.Text) ? ContentKind.Text : primitive.PixelContent;
    }

    // A context menu and a tool tip refuse a parent, so they are laid out alone and drawn through a brush over the surface.
    private static BitmapSource DrawDetachedCell(Primitive primitive, FrameworkElement element, PrimitiveState state)
    {
        var inner = new Size(primitive.Cell.Width - 16, primitive.Cell.Height - 16);

        LayoutAlone(element, inner);

        if (state != PrimitiveState.Normal)
        {
            ElementKit.ForceState(primitive.StateTarget?.Invoke(element, state) ?? element, state);
            LayoutAlone(element, inner);
        }

        var background = (Brush)Application.Current.FindResource("Brush_Background");
        var visual = new DrawingVisual();

        using (DrawingContext context = visual.RenderOpen())
        {
            context.DrawRectangle(background, null, new Rect(primitive.Cell));
            context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(8, 8, element.ActualWidth, element.ActualHeight));
        }

        var bitmap = new RenderTargetBitmap((int)primitive.Cell.Width, (int)primitive.Cell.Height, 96, 96, PixelFormats.Pbgra32);

        bitmap.Render(visual);

        return bitmap;
    }

    private static void LayoutAlone(FrameworkElement element, Size size)
    {
        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();

        ElementKit.Settle();

        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
    }

    private static void Layout(FrameworkElement surface)
    {
        var size = new Size(surface.Width, surface.Height);

        surface.Measure(size);
        surface.Arrange(new Rect(size));
        surface.UpdateLayout();
        surface.Measure(size);
        surface.Arrange(new Rect(size));
        surface.UpdateLayout();

        ElementKit.Settle();

        surface.Measure(size);
        surface.Arrange(new Rect(size));
        surface.UpdateLayout();
    }

    private static void Blit(byte[] sheet, int sheetStride, BitmapSource cell, int left, int top)
    {
        int stride = cell.PixelWidth * 4;
        var pixels = new byte[stride * cell.PixelHeight];

        new FormatConvertedBitmap(cell, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, stride, 0);

        for (int y = 0; y < cell.PixelHeight; y++)
            Buffer.BlockCopy(pixels, y * stride, sheet, ((top + y) * sheetStride) + (left * 4), stride);
    }
}
