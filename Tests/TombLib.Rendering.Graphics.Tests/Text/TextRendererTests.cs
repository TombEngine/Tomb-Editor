using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;

namespace TombLib.Rendering.Graphics.Tests.Text;

[TestClass]
public class TextRendererTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    [DataRow(16)]
    [DataRow(24)]
    [DataRow(32)]
    public void MultilineLabelsFitTheConfiguredCellHeight(int size)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        using var device = new VkDevice(WindowSystem.Headless);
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
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void FontChangesRebuildGlyphsAndRestoreTheOriginalLayout()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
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
            var alphabet = string.Concat(Enumerable.Range(33, 180).Select(value => (char)value));
            labels = [TextLabel.Screen("M" + alphabet, Vector2.Zero, Vector4.One, false, Vector2.Zero)];
            var crowded = Draw(largeFont);
            Assert.IsTrue(crowded.Any(value => value != 0));
            CollectionAssert.AreEqual(crowded, Draw(largeFont));

            labels = [TextLabel.Screen("M", Vector2.Zero, Vector4.One, false, Vector2.Zero)];
            var firstGlyph = Draw(largeFont);

            for (int row = 0; row < surface.Height; row++)
            {
                int offset = row * surface.Width * 4;
                Assert.IsTrue(crowded.AsSpan(offset, 48 * 4).SequenceEqual(firstGlyph.AsSpan(offset, 48 * 4)));
            }
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void AddingGlyphsDuringRecordingPreservesEarlierLabels()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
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

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
