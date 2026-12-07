using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Media;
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
