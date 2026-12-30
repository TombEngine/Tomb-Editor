using System.Globalization;
using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TestSupport;
using TombEditor.Features.FlybyTimeline;
using TombEditor.Features.FlybyTimeline.UI;
using TombEditor.Features.FlybyTimeline.ViewModel;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.FlybyTimeline;

/// <summary>The time that the timeline shows above a camera while it is dragged.</summary>
[TestClass]
[DoNotParallelize]
public sealed class FlybyDragTimeTests
{
    // Set to a file name, this keeps a picture of the timeline during a drag.
    private const string PictureVariable = "FLYBY_DRAG_PICTURE";

    private const double Width = 900.0;
    private const double Height = 110.0;

    // The line at the pointer covers this many pixels at most.
    private const int PointerLine = 3;

    [TestMethod]
    public void ADraggedCameraShowsItsOwnTime() => OnATimeline(static (timeline, control) =>
    {
        Point from = CenterOf(timeline, control, 1);

        Assert.IsNull(control.DragTime);

        WindowMouse.Press(control, from);
        Assert.IsNull(control.DragTime, "A press alone moves nothing.");

        var seen = new HashSet<string>();

        for (int step = 1; step <= 4; step++)
        {
            var to = new Point(from.X + (step * 20.0), from.Y);

            WindowMouse.Move(control, to);
            ShownView.Pump();

            Assert.AreEqual(TimeOf(timeline, 1), control.DragTime);
            seen.Add(control.DragTime!);
        }

        // Windows can drop a reported move while the machine is busy, so not every step has to give a new time.
        Assert.IsTrue(seen.Count > 1, "The label follows the camera.");
        KeepPicture((FrameworkElement)Window.GetWindow(control).Content);

        WindowMouse.Release(control, new Point(from.X + 80.0, from.Y));
        Assert.IsNull(control.DragTime);
    });

    [TestMethod]
    public void TheLabelStandsOnTheRulerAboveTheCamera() => OnATimeline(static (timeline, control) =>
    {
        Point from = PlaceOf(timeline, control, 1, 7.0);

        Assert.IsNull(FindLabel(control));

        WindowMouse.Press(control, from);
        WindowMouse.Move(control, new Point(from.X + 60.0, from.Y));
        ShownView.Pump();

        int middle = (int)CenterOf(timeline, control, 1).X;
        (int left, int right, int bottom) = FindLabel(control) ?? throw new AssertFailedException("There is no label.");

        Assert.IsTrue(left < middle && middle < right, $"The label goes from {left} to {right}, and the camera stands at {middle}.");
        Assert.IsTrue(bottom < FlybyConstants.TimelineRulerHeight, $"The label ends at {bottom}.");

        WindowMouse.Release(control, new Point(from.X + 60.0, from.Y));
        ShownView.Pump();
        Assert.IsNull(FindLabel(control));
    });

    [TestMethod]
    public void TheLabelGoesWhenAnotherWindowTakesTheMouse() => OnATimeline(static (timeline, control) =>
    {
        Point from = PlaceOf(timeline, control, 1, -7.0);

        WindowMouse.Press(control, from);
        WindowMouse.Move(control, new Point(from.X + 60.0, from.Y));
        Assert.IsNotNull(control.DragTime);

        Mouse.Capture(null);
        ShownView.Pump();

        Assert.IsNull(control.DragTime);
        Assert.IsNull(FindLabel(control));
        WindowMouse.Release(control, from);
    });

    [TestMethod]
    public void ALostDragLeavesNoLabelForTheNextGesture() => OnATimeline(static (timeline, control) =>
    {
        Point from = PlaceOf(timeline, control, 1, 4.0);

        WindowMouse.Press(control, from);
        WindowMouse.Move(control, new Point(from.X + 60.0, from.Y));
        Assert.IsNotNull(control.DragTime);

        Mouse.Capture(null);

        // The ruler: the time of the playhead is dragged now, no camera.
        var ruler = new Point(from.X + 150.0, FlybyConstants.TimelineRulerHeight / 2.0);

        WindowMouse.Press(control, ruler);
        WindowMouse.Move(control, new Point(ruler.X + 20.0, ruler.Y));

        Assert.IsTrue(control.IsMouseCaptured);
        Assert.IsNull(control.DragTime);
        WindowMouse.Release(control, ruler);
    });

    private static void OnATimeline(Action<FlybyTimelineViewModel, FlybyTimelineControl> check) => StaUiThread.Run(() =>
    {
        using var services = new DialogServiceScope();
        using Workspace workspace = Workspace.Create();

        FlybyTestFactory.CreateLinearSequence(workspace.Room, 0,
            new Vector3(1024.0f), new Vector3(9000.0f, 1024.0f, 1024.0f), new Vector3(15000.0f, 1024.0f, 1024.0f), new Vector3(24000.0f, 1024.0f, 1024.0f));

        FlybyTimelineViewModel timeline = workspace.MakeFlybyTimeline();
        var view = new FlybyTimelineView();

        view.Attach(timeline);

        try
        {
            using var shown = new ShownView(view, null, Width, Height);

            check(timeline, view.timelineControl);
        }
        finally
        {
            view.Cleanup();
        }
    });

    private static string TimeOf(FlybyTimelineViewModel timeline, int camera)
        => timeline.BuildTimelineRenderState().Markers[camera].TimeSeconds.ToString("0.00", CultureInfo.InvariantCulture);

    // Every test presses at another height: two presses at the same place in a row would be a double click.
    private static Point PlaceOf(FlybyTimelineViewModel timeline, FlybyTimelineControl control, int camera, double below)
    {
        Point center = CenterOf(timeline, control, camera);

        return new Point(center.X, center.Y + below);
    }

    // The place of a camera on screen. The line at the pointer can lie over its marker, wherever the pointer of the machine happens to be, so one pixel of the marker is enough.
    private static Point CenterOf(FlybyTimelineViewModel timeline, FlybyTimelineControl control, int camera)
    {
        double row = MiddleOfTrack(control);
        float center = control.TimeToPixel(timeline.BuildTimelineRenderState().Markers[camera].TimeSeconds, (float)control.ActualWidth);
        FlybyTimelinePalette palette = FlybyTimelinePalette.Create();
        Color[] markers = [ColorOf(palette.Marker), ColorOf(palette.MarkerSelected)];
        (int width, _, Func<int, int, Color> pixel) = Draw(control);

        Assert.IsTrue(Enumerable.Range((int)center - PointerLine, (PointerLine * 2) + 1).Any(x => x >= 0 && x < width && markers.Contains(pixel(x, (int)row))), $"Camera {camera} has a marker at {center}.");

        return new Point(center, row);
    }

    private static double MiddleOfTrack(FlybyTimelineControl control)
        => FlybyConstants.TimelineRulerHeight + ((control.ActualHeight - FlybyConstants.TimelineRulerHeight) / 2.0);

    // Where the label is: its color appears nowhere else on the ruler or the track.
    private static (int Left, int Right, int Bottom)? FindLabel(FlybyTimelineControl control)
    {
        Color label = ColorOf(FlybyTimelinePalette.Create().DragLabel);
        (int width, int height, Func<int, int, Color> pixel) = Draw(control);
        (int Left, int Right, int Bottom)? found = null;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (pixel(x, y) == label)
                    found = found is { } old ? (Math.Min(old.Left, x), Math.Max(old.Right, x), y) : (x, x, y);
            }
        }

        return found;
    }

    private static (int Width, int Height, Func<int, int, Color> Pixel) Draw(FlybyTimelineControl control)
    {
        BitmapSource bitmap = Picture(control, 1.0);
        int stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];

        bitmap.CopyPixels(pixels, stride, 0);

        return (bitmap.PixelWidth, bitmap.PixelHeight, (x, y) =>
        {
            int at = (y * stride) + (x * 4);

            return Color.FromRgb(pixels[at + 2], pixels[at + 1], pixels[at]);
        });
    }

    private static RenderTargetBitmap Picture(FrameworkElement element, double scale)
    {
        var picture = new DrawingVisual();

        using (DrawingContext context = picture.RenderOpen())
            context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None }, null, new Rect(0.0, 0.0, element.ActualWidth, element.ActualHeight));

        var bitmap = new RenderTargetBitmap((int)(element.ActualWidth * scale), (int)(element.ActualHeight * scale), 96.0 * scale, 96.0 * scale, PixelFormats.Pbgra32);

        bitmap.Render(picture);

        return bitmap;
    }

    private static void KeepPicture(FrameworkElement element)
    {
        if (Environment.GetEnvironmentVariable(PictureVariable) is not { Length: > 0 } file)
            return;

        var encoder = new PngBitmapEncoder();

        encoder.Frames.Add(BitmapFrame.Create(Picture(element, 2.0)));

        using FileStream stream = File.Create(file);

        encoder.Save(stream);
    }

    private static Color ColorOf(Brush brush)
        => ((SolidColorBrush)brush).Color;
}
