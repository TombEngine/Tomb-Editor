using System.Drawing.Imaging;
using System.Globalization;
using System.Windows;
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
