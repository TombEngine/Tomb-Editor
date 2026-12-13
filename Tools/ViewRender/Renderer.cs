using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using TombLib.WPF.Dialogs;

namespace ViewRender;

/// <summary>One picture of a view and what the layout said about it.</summary>
/// <param name="Png">The PNG file.</param>
/// <param name="Pixels">The pixels, 32-bit premultiplied BGRA.</param>
/// <param name="Width">The width of the picture in pixels (device independent pixels at 96 dpi).</param>
/// <param name="Height">The height of the picture in pixels.</param>
/// <param name="Desired">The size that the view asks for when nothing limits it.</param>
/// <param name="Settled"><see langword="false"/> when two pictures in a row never matched: the view changes by itself, and the picture is one frame of it.</param>
/// <param name="Frozen">How many running animations were stopped before the picture.</param>
internal sealed record Picture(byte[] Png, byte[] Pixels, int Width, int Height, Size Desired, bool Settled, int Frozen);

/// <summary>Lays a view out off-screen and draws it with <see cref="RenderTargetBitmap"/>: the software rasterizer, at 96 dpi, so the same build draws the same bytes.</summary>
internal static class Renderer
{
    private const double LargestSide = 3000.0;

    private const int MaxSettlingPasses = 6;

    /// <summary>Lays a view out and draws it.</summary>
    /// <param name="root">The view, which has no parent. It is not shown, so no real input can reach it.</param>
    /// <param name="entry">The entry of the view.</param>
    /// <param name="options">The options of the run.</param>
    /// <returns>The picture.</returns>
    public static Picture Capture(FrameworkElement root, ViewEntry entry, RenderOptions options)
    {
        // The view is its own root here; the DPI of a root is the one thing the host window would otherwise decide.
        VisualTreeHelper.SetRootDpi(root, new DpiScale(1.0, 1.0));

        root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        RenderHost.Settle();

        Size desired = root.DesiredSize;
        Size size = ChooseSize(root, entry, desired, options);

        Lay(root, size);
        RenderHost.Settle();

        // The icons of programs are read on the pool after the first layout; the picture waits for them.
        PoolWork.Wait(root);

        // Controls that size their parts in a later pass (star columns of a data grid, templates that apply on the dispatcher) have finished; the layout runs once more.
        Lay(root, size);

        int width = (int)size.Width;
        int height = (int)size.Height;
        byte[] pixels = Draw(root, width, height, out BitmapSource bitmap);

        // An animation that repeats (a spinner, a blinking caret) is stopped at its base value, so it cannot make the picture depend on the time of the frame.
        int frozen = FreezeAnimations(root);

        if (frozen > 0)
        {
            Lay(root, size);
            pixels = Draw(root, width, height, out bitmap);
        }

        // A view that has a timer or a delayed binding still changes after the first layout. As a fallback the picture is taken again, with the dispatcher running in between,
        // until two pictures in a row are the same; a view that never settles is reported as unsettled, with the picture of the last try.
        bool settled = false;

        for (int attempt = 0; attempt < MaxSettlingPasses; attempt++)
        {
            Thread.Sleep(20);
            RenderHost.Settle();
            Lay(root, size);

            byte[] again = Draw(root, width, height, out BitmapSource next);

            if (again.AsSpan().SequenceEqual(pixels))
            {
                settled = true;

                break;
            }

            pixels = again;
            bitmap = next;
        }

        return new Picture(Encode(bitmap), pixels, width, height, desired, settled, frozen);
    }

    // Walks the visual tree and removes every animation of an element and of the objects it holds (brushes, transforms, pens, gradient stops, and what they hold): the property keeps its
    // base value. What this does not reach (an animation that a template starts again, a timer) is caught by the re-take, which reports the picture as unsettled.
    private static int FreezeAnimations(DependencyObject root)
    {
        int frozen = 0;
        var seen = new HashSet<DependencyObject>(ReferenceEqualityComparer.Instance);
        var pending = new Stack<DependencyObject>();

        pending.Push(root);

        while (pending.Count > 0)
        {
            DependencyObject node = pending.Pop();

            frozen += FreezeValues(node, seen);

            if (node is Visual or Visual3D)
            {
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                    pending.Push(VisualTreeHelper.GetChild(node, i));
            }
        }

        return frozen;
    }

    private static int FreezeValues(DependencyObject node, HashSet<DependencyObject> seen)
    {
        if (!seen.Add(node))
            return 0;

        int frozen = 0;
        var animated = new List<DependencyProperty>();
        var held = new List<DependencyObject>();
        LocalValueEnumerator values = node.GetLocalValueEnumerator();

        while (values.MoveNext())
        {
            DependencyProperty property = values.Current.Property;

            if (DependencyPropertyHelper.GetValueSource(node, property).IsAnimated)
                animated.Add(property);
            else if (values.Current.Value is Freezable { IsFrozen: false } inner)
                held.Add(inner);
        }

        if (node is IAnimatable animatable && node is not Freezable { IsFrozen: true })
        {
            foreach (DependencyProperty property in animated)
            {
                animatable.BeginAnimation(property, null);
                frozen++;
            }
        }

        foreach (DependencyObject inner in held)
            frozen += FreezeValues(inner, seen);

        return frozen;
    }

    private static byte[] Draw(FrameworkElement root, int width, int height, out BitmapSource picture)
    {
        var bitmap = new RenderTargetBitmap(width, height, 96.0, 96.0, PixelFormats.Pbgra32);
        var backdrop = new DrawingVisual();

        // The host window behind a view is the background of DarkUI, so that the pale ink of a view can be seen.
        using (DrawingContext context = backdrop.RenderOpen())
            context.DrawRectangle(Application.Current.TryFindResource("Brush_Background") as Brush ?? Brushes.Black, null, new Rect(0.0, 0.0, width, height));

        bitmap.Render(backdrop);
        bitmap.Render(root);

        var pixels = new byte[width * height * 4];

        bitmap.CopyPixels(pixels, width * 4, 0);
        picture = bitmap;

        return pixels;
    }

    /// <summary>Lays out an element in a size, as the host of the application does.</summary>
    /// <param name="root">The element.</param>
    /// <param name="size">The size.</param>
    public static void Lay(FrameworkElement root, Size size)
    {
        root.Measure(size);
        root.Arrange(new Rect(size));
        root.UpdateLayout();
    }

    private static Size ChooseSize(FrameworkElement root, ViewEntry entry, Size desired, RenderOptions options)
    {
        double width;
        double height;

        switch (root)
        {
            case Window window:
                // A window sizes to its content on the axes that say so, and has the size that it states on the others.
                bool toWidth = window.SizeToContent is SizeToContent.Width or SizeToContent.WidthAndHeight;
                bool toHeight = window.SizeToContent is SizeToContent.Height or SizeToContent.WidthAndHeight;

                width = toWidth ? desired.Width : StatedOr(window.Width, options.FixedSize.Width);
                height = toHeight ? desired.Height : StatedOr(window.Height, options.FixedSize.Height);

                break;

            case DialogView dialog:
                // The window of the dialog service sizes itself to the view, unless the view states its size, and never goes below the options of the dialog.
                (double minWidth, double minHeight) = ViewCatalog.GetDialogMinimum(entry.Type) ?? (0.0, 0.0);

                width = Math.Max(StatedOr(dialog.WindowWidth, desired.Width), minWidth);
                height = Math.Max(StatedOr(dialog.WindowHeight, desired.Height), minHeight);

                break;

            default:
                // A view that states its size has it; the others (a docked panel, a control) have the size of the run.
                width = StatedOr(root.Width, options.FixedSize.Width);
                height = StatedOr(root.Height, options.FixedSize.Height);

                break;
        }

        return new Size(Clamp(width), Clamp(height));
    }

    private static double StatedOr(double stated, double fallback)
        => double.IsNaN(stated) ? fallback : stated;

    private static double Clamp(double value)
        => double.IsFinite(value) ? Math.Clamp(Math.Ceiling(value), 1.0, LargestSide) : 1.0;

    private static byte[] Encode(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        using var stream = new MemoryStream();

        encoder.Save(stream);

        return stream.ToArray();
    }
}
