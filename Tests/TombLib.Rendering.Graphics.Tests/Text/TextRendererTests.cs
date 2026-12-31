using System.Diagnostics;
using System.Numerics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using static TestSupport.RenderingTestDevice;

namespace TombLib.Rendering.Graphics.Tests.Text;

[TestClass]
[TestCategory("PreviewRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public class TextRendererTests
{
    [TestMethod]
    public void WhiteTextHasOppositeSubpixelCoverageOnVerticalEdges()
    {
        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 128, 48);
        using var renderer = new TextRenderer(device);
        TextLabel[] labels = [TextLabel.Screen("HIM", new Vector2(8, 8), Vector4.One, false, Vector2.Zero)];
        var pixels = surface.Draw(Vector4.Zero, commands =>
        {
            renderer.Prepare(labels, new OverlayFont("Segoe UI", 24, false));
            renderer.Render(commands, labels, Matrix4x4.Identity, surface.Width, surface.Height);
        });

        bool firstStronger = false;
        bool lastStronger = false;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            firstStronger |= pixels[i] > pixels[i + 2];
            lastStronger |= pixels[i] < pixels[i + 2];
        }

        Assert.IsTrue(firstStronger && lastStronger, "Both edges of a stem should show subpixel coverage.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(16, false)]
    [DataRow(16, true)]
    [DataRow(23, false)]
    public void HorizontalEdgesOfHintedGlyphsLandOnPixelRows(int size, bool bold)
    {
        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 64, 64);
        using var renderer = new TextRenderer(device);
        TextLabel[] labels = [TextLabel.Screen("H", new Vector2(8.4f, 8.6f), Vector4.One, false, Vector2.Zero)];
        var pixels = surface.Draw(Vector4.Zero, commands =>
        {
            renderer.Prepare(labels, new OverlayFont("Segoe UI", size, bold));
            renderer.Render(commands, labels, Matrix4x4.Identity, surface.Width, surface.Height);
        });

        // The stems of an H run from its baseline to its cap height. A baseline between two
        // pixel rows would leave faint rows above and below them.
        int stride = surface.Width * 4;
        var rowPeaks = Enumerable.Range(0, surface.Height)
            .Select(y => Enumerable.Range(0, surface.Width).Max(x => pixels[y * stride + x * 4 + 1]))
            .Where(peak => peak > 0).ToArray();
        Assert.IsTrue(rowPeaks.Length > size / 2);
        Assert.IsTrue(rowPeaks.Min() >= rowPeaks.Max() * 3 / 4, $"Row peaks: {string.Join(", ", rowPeaks)}");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(16)]
    [DataRow(24)]
    [DataRow(32)]
    public void MultilineLabelsFitTheConfiguredCellHeight(int size)
    {
        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 256, size * 3);
        using var renderer = new TextRenderer(device);
        var font = new OverlayFont("Segoe UI", size, true);
        const string line = "\u00C9tage Agyp";
        TextLabel[] labels = [TextLabel.Screen(line + "\n" + line, Vector2.Zero, Vector4.One, false, Vector2.Zero)];
        var pixels = surface.Draw(Vector4.Zero, commands =>
        {
            renderer.Prepare(labels, font);
            renderer.Render(commands, labels, Matrix4x4.Identity, surface.Width, surface.Height);
        });

        int stride = surface.Width * 4;
        var rows = Enumerable.Range(0, surface.Height)
            .Where(y => pixels.AsSpan(y * stride, stride).IndexOfAnyExcept((byte)0) >= 0).ToArray();
        Assert.IsTrue(rows.Length > size);
        Assert.IsTrue(rows[^1] < size * 2, $"Ink reaches row {rows[^1]} for two {size}-pixel lines.");
        Assert.IsTrue(rows.Zip(rows.Skip(1), (a, b) => b - a).Max() >= 2, "Adjacent labels must have a clear row between them.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [DataRow(200, 100, false)]
    [DataRow(-30, -20, false)]
    [DataRow(200, 100, true)]
    [DataRow(-30, -20, true)]
    public void ALabelThatStaysInViewIsMovedInsideAsAWhole(int x, int y, bool isInWorld)
    {
        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 256, 128);
        using var renderer = new TextRenderer(device);

        int CountPixels(Vector2 place, bool staysInView)
        {
            var view = Matrix4x4.CreateOrthographicOffCenter(0.0f, surface.Width, surface.Height, 0.0f, -1.0f, 1.0f);
            TextLabel label = isInWorld
                ? TextLabel.World("Local offset", new Vector3(place, 0.0f), Vector4.One, true, Vector2.Zero, staysInView: staysInView)
                : TextLabel.Screen("Local offset", place, Vector4.One, true, Vector2.Zero, staysInView);

            byte[] pixels = surface.Draw(Vector4.Zero, commands =>
            {
                renderer.Render(commands, renderer.PrepareVisible([label], view, surface.Width, surface.Height), view, surface.Width, surface.Height);
            });

            return Enumerable.Range(0, pixels.Length / 4).Count(index => pixels[(index * 4) + 3] > 0);
        }

        int whole = CountPixels(new Vector2(20.0f), false);

        Assert.IsTrue(whole > 0);
        Assert.IsTrue(CountPixels(new Vector2(x, y), false) < whole, "The edge cuts off this place.");
        Assert.AreEqual(whole, CountPixels(new Vector2(x, y), true));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void LineEndingsKeepBlankLinesAndTabsAlignedAcrossPlatforms()
    {
        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 256, 128);
        using var renderer = new TextRenderer(device);

        byte[] Draw(string separator)
        {
            var text = string.Join(separator, "Room 1", "", "Mesh\t2", "");
            TextLabel[] labels = [TextLabel.Screen(text, new Vector2(128, 64), Vector4.One, true, new Vector2(0.5f))];

            return surface.Draw(Vector4.Zero, commands =>
            {
                renderer.Prepare(labels);
                renderer.Render(commands, labels, Matrix4x4.Identity, surface.Width, surface.Height);
            });
        }

        var reference = Draw("\n");
        Assert.IsTrue(reference.Any(value => value != 0));
        CollectionAssert.AreEqual(reference, Draw("\r\n"));
        CollectionAssert.AreEqual(reference, Draw("\r"));
        CollectionAssert.AreEqual(reference, Draw("\u2028"));
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void FontChangesRebuildGlyphsAndRestoreTheOriginalLayout()
    {
        var device = CreateDevice();

        using (device)
        {
            using var surface = new OffscreenSurface(device, 512, 128);
            using var renderer = new TextRenderer(device);
            TextLabel[] labels = [TextLabel.Screen("Room 42", Vector2.Zero, Vector4.One, false, Vector2.Zero)];

            byte[] Draw(OverlayFont font) => surface.Draw(Vector4.Zero, commands =>
            {
                renderer.Prepare(labels, font);
                renderer.Render(commands, labels, Matrix4x4.Identity, surface.Width, surface.Height);
            });

            var regular = new OverlayFont(null, 16.0f, false);
            var original = Draw(regular);
            var large = Draw(regular with { PixelSize = 32.0f });
            Assert.IsTrue(original.Any(value => value != 0));
            Assert.IsTrue(large.Count(value => value != 0) > original.Count(value => value != 0) * 2);
            CollectionAssert.AreEqual(original, Draw(regular with { Family = "Missing test font" }));
            CollectionAssert.AreEqual(original, Draw(regular));

            var largeFont = new OverlayFont(null, 128.0f, true);
            var single = TextLabel.Screen("M", Vector2.Zero, Vector4.One, false, Vector2.Zero);
            labels = [single];
            var originalGlyph = Draw(largeFont);
            var repeated = TextLabel.Screen(new string('M', 1024), Vector2.Zero, Vector4.One, false, Vector2.Zero);
            labels = [repeated];
            var originalRepeated = Draw(largeFont);

            var alphabet = string.Concat(Enumerable.Range(33, 700).Select(value => (char)value));
            labels = [TextLabel.Screen("M" + alphabet, Vector2.Zero, Vector4.One, false, Vector2.Zero)];
            var crowded = Draw(largeFont);
            Assert.IsTrue(crowded.Any(value => value != 0));
            CollectionAssert.AreEqual(crowded, Draw(largeFont));

            labels = [repeated];
            CollectionAssert.AreEqual(originalRepeated, Draw(largeFont));
            labels = [single];
            CollectionAssert.AreEqual(originalGlyph, Draw(largeFont));
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void HiddenWorldLabelsDoNotReduceVisibleTextResolution()
    {
        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 256, 128);
        using var renderer = new TextRenderer(device);
        var font = new OverlayFont(null, 128.0f, true);

        byte[] Draw(params TextLabel[] labels) => surface.Draw(Vector4.Zero, commands =>
        {
            var visible = renderer.PrepareVisible(labels, Matrix4x4.Identity, surface.Width, surface.Height, font);
            renderer.Render(commands, visible, Matrix4x4.Identity, surface.Width, surface.Height);
        });

        var reference = Draw(TextLabel.Screen("M", new Vector2(8, 0), Vector4.One, true, Vector2.Zero));
        var alphabet = string.Concat(Enumerable.Range(33, 700).Select(value => (char)value));
        var actual = Draw(
            TextLabel.World(alphabet, -Vector3.UnitZ, Vector4.One, false, Vector2.Zero),
            TextLabel.World("M", new Vector3(-1.25f, 1.0f, 0.5f), Vector4.One, true, Vector2.Zero, new Vector2(40, 0)),
            TextLabel.World(alphabet, Vector3.UnitZ * 2.0f, Vector4.One, false, Vector2.Zero));

        Assert.IsTrue(reference.Any(value => value != 0));
        CollectionAssert.AreEqual(reference, actual);
        AssertNoValidationErrors(device);
    }

    // An editor can show a text at every object of a large level. A frame may take 16 ms; the ceiling leaves room for a build without optimizations on a busy machine.
    [TestMethod]
    public void ThousandsOfLabelsTakeAFrameLittleTimeAndNoMemory()
    {
        const int Count = 5000;
        const int WarmUp = 5;
        const int Frames = 10;

        using var device = CreateDevice();
        using var surface = new OffscreenSurface(device, 256, 256);
        using var renderer = new TextRenderer(device);
        TextLabel[] labels = [.. Enumerable.Range(0, Count).Select(static number =>
            TextLabel.World("door " + number, new Vector3(number % 100 / 50.0f - 1.0f, number / 100 / 25.0f - 1.0f, 0.5f), Vector4.One, true, Vector2.Zero, new Vector2(10.0f)))];

        List<double> times = [];
        long bytes = 0;

        // The buffers grow and the glyphs are drawn in the first frames.
        for (int frame = -WarmUp; frame < Frames; frame++)
        {
            surface.Draw(Vector4.Zero, commands =>
            {
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                var visible = renderer.PrepareVisible(labels, Matrix4x4.Identity, surface.Width, surface.Height);

                renderer.Render(commands, visible, Matrix4x4.Identity, surface.Width, surface.Height);

                if (frame < 0)
                    return;

                times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                bytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
            });
        }

        double time = times.Order().ElementAt(Frames / 2);

        Console.WriteLine($"{Count} labels: {time:F2} ms and {bytes / Frames} bytes for a frame");
        Assert.IsTrue(time < 50.0, $"The labels of a frame take {time:F2} ms.");
        Assert.IsTrue(bytes / Frames < 1024, $"The labels of a frame take {bytes / Frames} bytes.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    public void AddingGlyphsDuringRecordingPreservesEarlierLabels()
    {
        var device = CreateDevice();

        using (device)
        {
            using var surface = new OffscreenSurface(device, 256, 64);
            using var renderer = new TextRenderer(device);
            var first = TextLabel.Screen("Room 1", new Vector2(4, 4), Vector4.One, false, Vector2.Zero);
            var second = TextLabel.Screen("Mesh 234", new Vector2(132, 4), Vector4.One, false, Vector2.Zero);

            byte[] Draw(params TextLabel[] labels) => surface.Draw(Vector4.Zero, commands =>
            {
                renderer.Prepare(labels);
                renderer.Render(commands, labels, Matrix4x4.Identity, surface.Width, surface.Height);
            });

            var original = Draw(first);
            var both = Draw(first, second);
            Assert.IsTrue(original.Any(value => value != 0), "Expected visible glyphs on the transparent surface.");
            Assert.IsFalse(original.SequenceEqual(both), "The second label must change the rendered image.");

            for (int row = 0; row < surface.Height; row++)
            {
                int offset = row * surface.Width * 4;
                Assert.IsTrue(original.AsSpan(offset, 128 * 4).SequenceEqual(both.AsSpan(offset, 128 * 4)));
            }

            CollectionAssert.AreEqual(original, Draw(first));
        }

        AssertNoValidationErrors(device);
    }
}
