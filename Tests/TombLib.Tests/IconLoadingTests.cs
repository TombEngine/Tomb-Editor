using System.Drawing.Imaging;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using TombLib.Icons;
using Color = System.Windows.Media.Color;

namespace TombLib.Test;

[TestClass]
public class IconLoadingTests
{
    [TestMethod]
    public void VectorLoadingPreservesSquareViewportAndPadding()
    {
        var image = IconSources.Load("Misc/minus_math");

        Assert.AreEqual(16.0, image.Width);
        Assert.AreEqual(16.0, image.Height);
        Assert.IsTrue(image.IsFrozen);
        Assert.AreSame(image, IconSources.Load("Misc/minus_math"));
    }

    [TestMethod]
    public void ThemedIconsAreNeverInvertedAndKeepTheDefaultColorWithoutAnApplication()
    {
        IconSources.InvertColors = true;

        try
        {
            var image = IconSources.Load("General/severity-error");

            Assert.AreEqual(Color.FromRgb(0xFF, 0x6B, 0x6B), FindFill(image.Drawing));
        }
        finally
        {
            IconSources.InvertColors = false;
        }
    }

    [TestMethod]
    public void TheInversionForLightPalettes_TurnsGrayColorsOnly_AndLeavesAColorWithAHueAlone()
    {
        var whiteOnDark = ColorsOf(IconSources.Load("Misc/file").Drawing);
        var blueOnDark = ColorsOf(IconSources.Load("General/NodeAction").Drawing);

        IconSources.InvertColors = true;

        try
        {
            var whiteOnLight = ColorsOf(IconSources.Load("Misc/file").Drawing);
            var blueOnLight = ColorsOf(IconSources.Load("General/NodeAction").Drawing);

            CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0xFF, 0xFF, 0xFF) }, whiteOnDark.ToArray(), "the glyph is white");
            CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0x00, 0x00, 0x00) }, whiteOnLight.ToArray(), "white turns black on a light palette");
            CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0xBD, 0xD3, 0xFF) }, blueOnDark.ToArray(), "a light blue");

            Color light = blueOnLight.Single();

            Assert.IsTrue(light.B > light.R && light.B > light.G, "the blue stays blue (it used to turn brown): " + light);
            Assert.IsTrue(light.R < 0x40 && light.G < 0x60, "and is dark enough to be seen on white: " + light);

            var strong = ColorsOf(IconSources.Load("Misc/Array").Drawing);

            CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0x40, 0x90, 0xC0) }, strong.ToArray(), "a color that is not light is left as it is");
        }
        finally
        {
            IconSources.InvertColors = false;
        }
    }

    [TestMethod]
    public void ALiveImage_IsTheSameImageForTheSameIcon_AndHoldsTheDrawingOfTheLoad() => RunOnOwnThread(() =>
    {
        var live = IconSources.LoadLive("General/undo");

        Assert.AreSame(live, IconSources.LoadLive("General/undo"));
        Assert.AreSame(live, IconSources.LoadLive(@"General\undo"));
        Assert.IsFalse(live.IsFrozen, "its drawing is replaced when the theme changes");
        Assert.AreSame(IconSources.Load("General/undo").Drawing, live.Drawing);
        Assert.AreEqual(16.0, live.Width);
    });

    [TestMethod]
    public void EveryEmbeddedVectorLoadsWithMatchingBitmapBuckets()
    {
        const string prefix = "TombLib.Icons.Svg.";
        var resources = typeof(IconSources).Assembly.GetManifestResourceNames().Where(name => name.StartsWith(prefix, StringComparison.Ordinal));
        int count = 0;

        foreach (var resource in resources)
        {
            var id = IconId.Parse(resource[prefix.Length..^4].Replace('.', '/'));
            var image = IconSources.Load(id);

            Assert.IsTrue(image.IsFrozen, id.Path);

            // Icons are 16 by 16 unless the SVG declares the size of the legacy bitmap it reproduces (24 pixel transport icons, 75 by 21 charts, 48 pixel TombIDE icons).
            var viewBox = XDocument.Load(typeof(IconSources).Assembly.GetManifestResourceStream(resource)!).Root?.Attribute("viewBox")?.Value?.Split(' ');
            var expectedWidth = viewBox is { Length: 4 } ? double.Parse(viewBox[2], CultureInfo.InvariantCulture) : 16.0;
            var expectedHeight = viewBox is { Length: 4 } ? double.Parse(viewBox[3], CultureInfo.InvariantCulture) : 16.0;
            Assert.AreEqual(expectedWidth, image.Width, 0.001, id.Path);
            Assert.AreEqual(expectedHeight, image.Height, 0.001, id.Path);

            for (int bucket = 1; bucket <= 4; bucket++)
            {
                var bitmap = IconBitmaps.LoadBucket(id, bucket);
                Assert.AreEqual(16 * bucket, bitmap.Width, id.Path);
                Assert.AreEqual(16 * bucket, bitmap.Height, id.Path);
            }

            count++;
        }

        Assert.IsTrue(count > 0);
    }

    private static void RunOnOwnThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
            throw failure;
    }

    [TestMethod]
    public void TheSidebarModeIcons_AreFilledGlyphsOfOneColor_WithRealHoles() => RunOnOwnThread(() =>
    {
        string[] ids = ["Misc/ide-levels", "Misc/ide-script", "Misc/ide-vscode", "Misc/ide-plugins", "Misc/ide-game"];
        bool inverted = IconSources.InvertColors;

        try
        {
            IconSources.InvertColors = false;

            foreach (string id in ids)
            {
                Assert.IsFalse(HasPen(IconSources.Load(id).Drawing), id + " is drawn with fills, not strokes");
                CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0xFF, 0xFF, 0xFF) }, ColorsOf(IconSources.Load(id).Drawing).ToArray(), id + " has one color");
            }

            // The knocked-out parts are holes of the shape, not strokes in another color: the surface shows through them.
            byte[] levels = Alpha("Misc/ide-levels");
            byte[] script = Alpha("Misc/ide-script");
            byte[] vscode = Alpha("Misc/ide-vscode");
            byte[] plugins = Alpha("Misc/ide-plugins");
            byte[] game = Alpha("Misc/ide-game");

            Assert.IsTrue(At(levels, 5, 4) > 200 && At(levels, 15, 2.8) > 200, "a disc and the long line of its row");
            Assert.AreEqual(0, At(levels, 8.9, 4), "the gap between a disc and its lines");
            Assert.IsTrue(At(script, 6, 19) > 200, "the page");
            Assert.AreEqual(0, At(script, 16.0, 5.5), "the flap of the dog-ear");
            Assert.AreEqual(0, At(script, 12.0, 14.45), "the slash of the code glyph");
            Assert.AreEqual(0, At(script, 7.6, 14.45), "the left bracket of the code glyph");
            Assert.IsTrue(At(vscode, 20, 12) > 200 && At(vscode, 3.65, 15.45) > 200, "the pillar and the dot");
            Assert.AreEqual(0, At(vscode, 16.75, 7), "the gap between the wedge and the pillar");
            Assert.IsTrue(At(plugins, 12, 6) > 200 && At(plugins, 12, 16) > 200, "the header and the body");
            Assert.AreEqual(0, At(plugins, 12, 9.8), "the gap between the header and the body");
            Assert.AreEqual(0, At(plugins, 12, 2), "the space between the two prongs");
            Assert.IsTrue(At(game, 3, 5) > 200 && At(game, 12, 19.5) > 200 && At(game, 3, 15) > 200, "the slab of the picture and its frame");
            Assert.AreEqual(0, At(game, 8, 8.5), "the sun");
            Assert.AreEqual(0, At(game, 16.5, 15), "the mountains");

            // The inversion for a light palette turns the one color black.
            IconSources.InvertColors = true;

            foreach (string id in ids)
                CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0x00, 0x00, 0x00) }, ColorsOf(IconSources.Load(id).Drawing).ToArray(), id + " turns black on a light palette");
        }
        finally
        {
            IconSources.InvertColors = inverted;
        }
    });

    // The restore-defaults glyph reads as a stronger form of Reset (General/undo): a circular arrow that runs counterclockwise, with a clear head at its end (F76).
    [TestMethod]
    public void TheResetAllIcon_IsACounterclockwiseArrow_WhoseHeadPointsAlongTheArc() => RunOnOwnThread(() =>
    {
        string[] paths = ReadPaths("TombLib.Icons.Svg.Misc.general-reset.svg");

        Assert.AreEqual(2, paths.Length, "An arc and its head, with no clock hands.");

        PathFigure arcFigure = PathGeometry.CreateFromGeometry(Geometry.Parse(paths[0])).Figures.Single();
        ArcSegment arc = arcFigure.Segments.OfType<ArcSegment>().Single();
        Point start = arcFigure.StartPoint;
        Point[] head = PointsOf(PathGeometry.CreateFromGeometry(Geometry.Parse(paths[1])).Figures.Single());

        Assert.AreEqual(SweepDirection.Counterclockwise, arc.SweepDirection, "The arc runs counterclockwise on the screen.");
        Assert.IsTrue(arc.IsLargeArc, "Most of a circle.");
        Assert.AreEqual(3, head.Length, "The head is a chevron: two arms and a tip.");

        Point tip = head[1];

        Assert.AreEqual(0.0, (tip - arc.Point).Length, 0.01, "The head sits at the end of the arc.");

        // The head points where the arc is going: the counterclockwise tangent of the circle at the end of the arc.
        Point center = ArcCenter(start, arc);
        double angle = Math.Atan2(arc.Point.Y - center.Y, arc.Point.X - center.X);
        var tangent = new Vector(Math.Sin(angle), -Math.Cos(angle));
        Vector pointing = tip - new Point((head[0].X + head[2].X) / 2, (head[0].Y + head[2].Y) / 2);

        pointing.Normalize();

        Assert.IsTrue(pointing * tangent > 0.9, $"The head points along the motion of the arc, not against it or across it: {pointing * tangent:0.00}.");
        Assert.IsTrue(Math.Abs((head[0] - tip).Length - (head[2] - tip).Length) < 0.01, "The two arms have one length.");
        Assert.IsTrue((head[0] - tip).Length >= 1.9, "The arms are long enough to read at 16 pixels.");

        // The arrow does not close the circle: the arc starts well away from the head.
        Assert.IsTrue(head.All(point => (point - start).Length >= 4.0), "A visible gap between the head and the start of the arc.");

        // Every coordinate and the radius are on the half-pixel grid of a 16 pixel icon.
        double[] coordinates =
        [
            start.X, start.Y, arc.Point.X, arc.Point.Y, arc.Size.Width, arc.Size.Height,
            .. head.SelectMany(static point => new[] { point.X, point.Y })
        ];

        foreach (double value in coordinates)
            Assert.AreEqual(0.0, value * 2 - Math.Round(value * 2), 0.0001, "on the half-pixel grid: " + value);
    });

    // The checked-in bitmaps of the icon are the rendering of its vector, so the keys table and the options window show the new arrow at every scale.
    [TestMethod]
    public void TheBucketsOfTheResetAllIcon_AreTheRenderingOfItsVector() => RunOnOwnThread(() =>
    {
        bool inverted = IconSources.InvertColors;

        try
        {
            IconSources.InvertColors = false;

            var id = IconId.Parse("Misc/general-reset");

            for (int bucket = 1; bucket <= 4; bucket++)
            {
                int size = 16 * bucket;
                var visual = new DrawingVisual();

                using (DrawingContext context = visual.RenderOpen())
                    context.DrawImage(IconSources.Load(id), new Rect(0, 0, size, size));

                var rendering = new RenderTargetBitmap(size, size, 96.0, 96.0, PixelFormats.Pbgra32);
                byte[] pixels = new byte[size * size * 4];

                rendering.Render(visual);
                rendering.CopyPixels(pixels, size * 4, 0);

                var checkedIn = IconBitmaps.LoadBucket(id, bucket);
                double difference = 0;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                        difference += Math.Abs(pixels[(y * size + x) * 4 + 3] - checkedIn.GetPixel(x, y).A);
                }

                Assert.IsTrue(difference / (size * size) < 4.0, $"@{bucket}x differs from the vector by {difference / (size * size):0.0} of 255 on average.");
            }
        }
        finally
        {
            IconSources.InvertColors = inverted;
        }
    });

    // The glyphs that the menus of the studio got in F99: the thumbtack of Pin Tab, its filled twin for Unpin Tab, two crossed-out marks for Close All and the Forward of the shell.
    private static readonly string[] s_menuIcons = ["General/pin", "General/pinned", "General/close-all", "Actions/forward"];

    // Like their neighbors they are white lines, so the library turns them black on a light palette (and the high contrast palettes use the same two states) and nothing else needs to change.
    [TestMethod]
    public void TheMenuIconsOfTheStudio_AreWhiteGlyphs_ThatTurnBlackOnALightPalette() => RunOnOwnThread(() =>
    {
        bool inverted = IconSources.InvertColors;

        try
        {
            foreach (string id in s_menuIcons)
            {
                IconSources.InvertColors = false;

                CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0xFF, 0xFF, 0xFF) }, ColorsOf(IconSources.Load(id).Drawing).ToArray(), id + " is white on a dark palette");

                IconSources.InvertColors = true;

                CollectionAssert.AreEquivalent(new[] { Color.FromRgb(0x00, 0x00, 0x00) }, ColorsOf(IconSources.Load(id).Drawing).ToArray(), id + " is black on a light palette");
            }
        }
        finally
        {
            IconSources.InvertColors = inverted;
        }
    });

    [TestMethod]
    public void TheMenuIconsOfTheStudio_AreDrawnOnTheGridOfTheirNeighbors()
    {
        foreach (string id in s_menuIcons)
        {
            XElement root = ReadSvg($"TombLib.Icons.Svg.{id.Replace('/', '.')}.svg");

            Assert.AreEqual("0 0 16 16", root.Attribute("viewBox")?.Value, id);
            Assert.AreEqual("none", root.Attribute("fill")?.Value, id + " is a line drawing.");
            Assert.AreEqual("#FFFFFF", root.Attribute("stroke")?.Value, id);
            Assert.AreEqual("round", root.Attribute("stroke-linecap")?.Value, id);
            Assert.AreEqual("round", root.Attribute("stroke-linejoin")?.Value, id);
        }
    }

    // Forward is the Back of the title bar mirrored, so the two buttons and the two entries of the Command Center agree.
    [TestMethod]
    public void TheForwardIcon_IsTheBackIconMirrored()
    {
        XElement back = ReadSvg("TombLib.Icons.Svg.Actions.back.svg");
        XElement forward = ReadSvg("TombLib.Icons.Svg.Actions.forward.svg");

        Assert.AreEqual(Circle(back), Circle(forward), "The ring is the same.");

        double[] backPoints = Polyline(back);
        double[] forwardPoints = Polyline(forward);

        Assert.AreEqual(backPoints.Length, forwardPoints.Length);

        for (int i = 0; i < backPoints.Length; i += 2)
        {
            Assert.AreEqual(16.0 - backPoints[i], forwardPoints[i], 0.0001, "x is mirrored about the middle of the icon.");
            Assert.AreEqual(backPoints[i + 1], forwardPoints[i + 1], 0.0001, "y is the same.");
        }

        static string Circle(XElement root)
            => string.Join(",", root.Descendants().Single(static element => element.Name.LocalName == "circle").Attributes().Select(static attribute => attribute.Name.LocalName + "=" + attribute.Value));

        static double[] Polyline(XElement root)
            => [.. root.Descendants().Single(static element => element.Name.LocalName == "polyline").Attribute("points")!.Value.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(static value => double.Parse(value, CultureInfo.InvariantCulture))];
    }

    // The thumbtack of Unpin Tab is the one of Pin Tab with its body filled, as Visual Studio Code draws pinned and unpinned.
    [TestMethod]
    public void ThePinnedIcon_IsThePinWithAFilledBody()
    {
        string[] pin = ReadPaths("TombLib.Icons.Svg.General.pin.svg");
        string[] pinned = ReadPaths("TombLib.Icons.Svg.General.pinned.svg");

        CollectionAssert.AreEqual(pin, pinned, "One silhouette.");
        Assert.AreEqual(3, pin.Length, "A cap, a body and a needle.");

        XElement[] pinParts = [.. ReadSvg("TombLib.Icons.Svg.General.pin.svg").Descendants().Where(static element => element.Name.LocalName == "path")];
        XElement[] pinnedParts = [.. ReadSvg("TombLib.Icons.Svg.General.pinned.svg").Descendants().Where(static element => element.Name.LocalName == "path")];

        Assert.IsTrue(pinParts.All(static part => part.Attribute("fill") is null), "The pin is an outline.");
        Assert.AreEqual(1, pinnedParts.Count(static part => part.Attribute("fill")?.Value == "#FFFFFF"), "Only the body of the pinned one is filled.");
    }

    // The checked-in bitmaps are the rendering of the vector, so the places that read a bitmap (the WinForms tools) show the same glyph.
    [TestMethod]
    public void TheBucketsOfTheMenuIcons_AreTheRenderingOfTheirVectors() => RunOnOwnThread(() =>
    {
        bool inverted = IconSources.InvertColors;

        try
        {
            IconSources.InvertColors = false;

            foreach (string path in s_menuIcons)
            {
                var id = IconId.Parse(path);

                for (int bucket = 1; bucket <= 4; bucket++)
                {
                    int size = 16 * bucket;
                    var visual = new DrawingVisual();

                    using (DrawingContext context = visual.RenderOpen())
                        context.DrawImage(IconSources.Load(id), new Rect(0, 0, size, size));

                    var rendering = new RenderTargetBitmap(size, size, 96.0, 96.0, PixelFormats.Pbgra32);
                    byte[] pixels = new byte[size * size * 4];

                    rendering.Render(visual);
                    rendering.CopyPixels(pixels, size * 4, 0);

                    var checkedIn = IconBitmaps.LoadBucket(id, bucket);
                    double difference = 0;

                    for (int y = 0; y < size; y++)
                    {
                        for (int x = 0; x < size; x++)
                            difference += Math.Abs(pixels[(y * size + x) * 4 + 3] - checkedIn.GetPixel(x, y).A);
                    }

                    Assert.IsTrue(difference / (size * size) < 4.0, $"{path} @{bucket}x differs from the vector by {difference / (size * size):0.0} of 255 on average.");
                }
            }
        }
        finally
        {
            IconSources.InvertColors = inverted;
        }
    });

    private static XElement ReadSvg(string resource)
    {
        using Stream stream = typeof(IconSources).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException(resource);

        return XDocument.Load(stream).Root ?? throw new InvalidOperationException(resource);
    }

    private static string[] ReadPaths(string resource)
    {
        using Stream stream = typeof(IconSources).Assembly.GetManifestResourceStream(resource) ?? throw new InvalidOperationException(resource);

        return [.. XDocument.Load(stream).Descendants().Where(static element => element.Name.LocalName == "path").Select(static element => element.Attribute("d")?.Value ?? string.Empty)];
    }

    private static Point[] PointsOf(PathFigure figure)
    {
        var points = new List<Point> { figure.StartPoint };

        foreach (PathSegment segment in figure.Segments)
        {
            switch (segment)
            {
                case LineSegment line:
                    points.Add(line.Point);
                    break;

                case PolyLineSegment poly:
                    points.AddRange(poly.Points);
                    break;
            }
        }

        return [.. points];
    }

    // The center of the circle of an arc: of the two circles through its ends, the one on which the arc has the size and the direction that the segment says.
    private static Point ArcCenter(Point start, ArcSegment arc)
    {
        double radius = arc.Size.Width;
        Vector chord = arc.Point - start;
        Point middle = start + chord / 2;
        double offset = Math.Sqrt(Math.Max(0, radius * radius - chord.LengthSquared / 4));
        var normal = new Vector(-chord.Y, chord.X);

        normal.Normalize();

        foreach (double side in new[] { 1.0, -1.0 })
        {
            Point center = middle + normal * offset * side;
            double from = Math.Atan2(start.Y - center.Y, start.X - center.X);
            double to = Math.Atan2(arc.Point.Y - center.Y, arc.Point.X - center.X);

            // The screen has y down, so an increasing angle is clockwise.
            double sweep = arc.SweepDirection == SweepDirection.Clockwise ? to - from : from - to;

            sweep = ((sweep % (2 * Math.PI)) + (2 * Math.PI)) % (2 * Math.PI);

            if ((sweep > Math.PI) == arc.IsLargeArc)
                return center;
        }

        throw new InvalidOperationException("No circle fits the arc.");
    }

    private static bool HasPen(Drawing drawing)
        => drawing switch
        {
            GeometryDrawing geometry => geometry.Pen is { Brush: not null, Thickness: > 0 },
            DrawingGroup group => group.Children.Any(HasPen),
            _ => false
        };

    private static byte[] Alpha(string id)
    {
        var visual = new DrawingVisual();

        using (DrawingContext context = visual.RenderOpen())
            context.DrawImage(IconSources.Load(id), new Rect(0, 0, 24, 24));

        var bitmap = new RenderTargetBitmap(240, 240, 960.0, 960.0, PixelFormats.Pbgra32);
        byte[] pixels = new byte[240 * 240 * 4];

        bitmap.Render(visual);
        bitmap.CopyPixels(pixels, 240 * 4, 0);

        return pixels;
    }

    // The coverage at a point of the 24 by 24 drawing, from a render at ten times the size.
    private static int At(byte[] pixels, double x, double y)
        => pixels[((int)(y * 10) * 240 + (int)(x * 10)) * 4 + 3];

    private static HashSet<Color> ColorsOf(Drawing drawing)
    {
        var colors = new HashSet<Color>();

        void Walk(Drawing part)
        {
            switch (part)
            {
                case GeometryDrawing geometry:
                    if (geometry.Brush is SolidColorBrush { Color.A: > 0 } fill)
                        colors.Add(Color.FromRgb(fill.Color.R, fill.Color.G, fill.Color.B));

                    if (geometry.Pen?.Brush is SolidColorBrush { Color.A: > 0 } stroke)
                        colors.Add(Color.FromRgb(stroke.Color.R, stroke.Color.G, stroke.Color.B));

                    break;

                case DrawingGroup group:
                    foreach (var child in group.Children)
                        Walk(child);

                    break;
            }
        }

        Walk(drawing);

        return colors;
    }

    private static Color? FindFill(Drawing drawing)
    {
        switch (drawing)
        {
            case GeometryDrawing { Brush: SolidColorBrush { Color.A: > 0 } brush }:
                return brush.Color;

            case DrawingGroup group:
                return group.Children.Select(FindFill).FirstOrDefault(static color => color is not null);

            default:
                return null;
        }
    }

    [DataTestMethod]
    [DataRow("Actions/Play", "Actions", "Play")]
    [DataRow("Actions/Playback/Play", "Actions/Playback", "Play")]
    [DataRow(@"Actions\Playback\Play", "Actions/Playback", "Play")]
    public void ParsePreservesCategorySubdirectoriesAndCase(string path, string category, string name)
    {
        var id = IconId.Parse(path);

        Assert.AreEqual(category, id.Category);
        Assert.AreEqual(name, id.Name);
        Assert.AreEqual($"{category}/{name}", id.Path);
        Assert.AreEqual(id.Path, id.ToString());
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("Play")]
    [DataRow("/Actions/Play")]
    [DataRow("Actions/Play/")]
    [DataRow("Actions//Play")]
    [DataRow("Actions/../Play")]
    [DataRow("Actions/./Play")]
    [DataRow("Actions/ /Play")]
    [DataRow("C:/Actions/Play")]
    [DataRow("Actions/Pl?ay")]
    public void ParseRejectsInvalidRelativePaths(string path)
    {
        Assert.ThrowsException<ArgumentException>(() => IconId.Parse(path));
    }

    [TestMethod]
    public void LoadersRejectDefaultIdentifiersBeforeResourceLookup()
    {
        Assert.ThrowsException<ArgumentException>(() => IconBitmaps.Load(default(IconId)));
        Assert.ThrowsException<ArgumentException>(() => IconSources.Load(default(IconId)));
    }

    [TestMethod]
    public void NestedMissingResourcesUseManifestSeparators()
    {
        var id = IconId.Parse("Missing/Nested/Icon");
        var bitmapError = Assert.ThrowsException<FileNotFoundException>(() => IconBitmaps.Load(id));
        var vectorError = Assert.ThrowsException<FileNotFoundException>(() => IconSources.Load(id));

        StringAssert.Contains(bitmapError.Message, "TombLib.Icons.Png._1x.Missing.Nested.Icon.png");
        StringAssert.Contains(vectorError.Message, "TombLib.Icons.Svg.Missing.Nested.Icon.svg");
    }

    [TestMethod]
    public void BitmapRemainsReadableAndSaveableAfterResourceStreamCloses()
    {
        var bitmap = IconBitmaps.Load("General/folder");
        var pixel = bitmap.GetPixel(0, 0);
        using var output = new MemoryStream();
        bitmap.Save(output, ImageFormat.Png);
        output.Position = 0;
        using var copy = new System.Drawing.Bitmap(output);

        Assert.AreEqual(bitmap.Size, copy.Size);
        Assert.AreEqual(pixel, copy.GetPixel(0, 0));
        Assert.AreEqual(IconId.Parse("General/folder"), bitmap.Tag);
        Assert.AreSame(bitmap, IconBitmaps.Load(@"General\folder"));
    }

    [DataTestMethod]
    [DataRow(1, 16)]
    [DataRow(2, 32)]
    [DataRow(3, 48)]
    [DataRow(4, 64)]
    public void BitmapBucketsKeepTheirExpectedDimensions(int bucket, int size)
    {
        var bitmap = IconBitmaps.LoadBucket(IconId.Parse("General/folder"), bucket);

        Assert.AreEqual(size, bitmap.Width);
        Assert.AreEqual(size, bitmap.Height);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(5)]
    public void BitmapRejectsInvalidBuckets(int bucket)
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => IconBitmaps.LoadBucket(IconId.Parse("General/folder"), bucket));
    }
}
