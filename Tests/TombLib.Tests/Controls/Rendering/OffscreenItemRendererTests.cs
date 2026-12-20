using System.Numerics;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;

namespace TombLib.Test.Controls.Rendering;

[TestClass]
public class OffscreenItemRendererTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void BatchPreservesIndividualCamerasOrderingAndIndependentPixels()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        static WadStatic CreateItem(uint id, float offset)
        {
            var mesh = new WadMesh();
            mesh.VertexPositions.AddRange([new(offset - 200, -200, 0), new(offset + 200, -200, 0), new(offset, 200, 0)]);
            mesh.Polys.Add(new WadPolygon
            {
                Shape = WadPolygonShape.Triangle,
                Index1 = 1,
                Index2 = 2,
                Texture = new TextureArea
                {
                    Texture = new WadTexture(ImageC.Red),
                    DoubleSided = true,
                    TexCoord1 = Vector2.UnitX,
                    TexCoord2 = Vector2.UnitY
                }
            });
            return new WadStatic(new WadStaticId(id)) { Mesh = mesh };
        }

        var sprite = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sprite.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red) });
        IWadObject[] items = [CreateItem(1, 0), sprite, new WadStatic(new WadStaticId(2)) { Mesh = new WadMesh() }, CreateItem(3, 5000)];
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new OffscreenItemRenderer(device);
            var background = new Vector4(0, 0, 1, 1);
            var reference = items.Select(item => renderer.RenderThumbnail(item, background, 64)).ToArray();
            Assert.IsTrue(reference[0].GetPixel(32, 32).R > 0);
            var images = renderer.RenderThumbnails(items, background, 64);
            renderer.RenderThumbnails(items, Vector4.One, 64);

            for (int i = 0; i < items.Length; i++)
                CollectionAssert.AreEqual(reference[i].ToByteArray(), images[i].ToByteArray());
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SpriteThumbnailKeepsAspectAndOwnsItsPixelsAcrossResizeAndCacheReset()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        var source = ImageC.CreateNew(8, 4);

        for (int y = 0; y < source.Height; y++)
        {
            for (int x = 0; x < source.Width; x++)
                source.SetPixel(x, y, 255, 0, 0);
        }

        var green = ImageC.CreateNew(1, 1);
        green.SetPixel(0, 0, 0, 255, 0);
        var sequence = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(source) });
        sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(green) });

        using var device = new VkDevice(WindowSystem.Headless);
        Assert.IsTrue(device.ValidationEnabled);

        using (var renderer = new OffscreenItemRenderer(device))
        {
            var blue = new Vector4(0.0f, 0.0f, 1.0f, 1.0f);
            var original = renderer.RenderThumbnail(sequence, blue, 64);
            Assert.AreEqual(ImageC.Red.GetPixel(0, 0), original.GetPixel(8, 32));
            Assert.AreEqual(255, (int)original.GetPixel(32, 8).B);

            renderer.GarbageCollect();
            sequence.Sprites.RemoveAt(0);
            var resized = renderer.RenderThumbnail(sequence, blue, 32);
            Assert.AreEqual(green.GetPixel(0, 0), resized.GetPixel(16, 16));
            Assert.AreEqual(ImageC.Red.GetPixel(0, 0), original.GetPixel(32, 32));
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
