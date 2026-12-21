using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Backends.Dx11;
using TombLib.Rendering.Graphics.Backends.OpenGL;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;

namespace TombLib.Test.Controls.Rendering;

[TestClass]
public class OffscreenItemRendererTests
{
    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.Vulkan)]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void BatchPreservesIndividualCamerasOrderingAndIndependentPixels(RhiBackendKind backend)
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

        var wide = ImageC.CreateNew(8, 4);

        for (int y = 0; y < wide.Height; y++)
        {
            for (int x = 0; x < wide.Width; x++)
                wide.SetPixel(x, y, 0, 255, 0);
        }

        var second = new WadSpriteSequence(new WadSpriteSequenceId(2));
        second.Sprites.Add(new WadSprite { Texture = new WadTexture(wide) });
        var sprite = new WadSpriteSequence(new WadSpriteSequenceId(1));
        sprite.Sprites.Add(new WadSprite { Texture = new WadTexture(ImageC.Red) });
        IWadObject[] items =
        [
            CreateItem(1, 0), sprite, new WadStatic(new WadStaticId(2)) { Mesh = new WadMesh() },
            CreateItem(3, 5000), new WadSpriteSequence(new WadSpriteSequenceId(3)), second
        ];

        var device = CreateDevice(backend);
        using (device)
        {
            using var renderer = new OffscreenItemRenderer(device);
            var background = new Vector4(0, 0, 1, 1);
            var reference = items.Select(item => renderer.RenderThumbnail(item, background, 64)).ToArray();
            Assert.IsTrue(reference[0].GetPixel(32, 32).R > 0);
            var images = renderer.RenderThumbnails(items, background, 64);
            renderer.RenderThumbnails(items, Vector4.One, 64);

            for (int i = 0; i < items.Length; i++)
                CollectionAssert.AreEqual(reference[i].ToByteArray(), images[i].ToByteArray());
        }

        if (device is VkDevice vulkan)
        {
            Assert.IsTrue(vulkan.ValidationEnabled);
            Assert.AreEqual(0, vulkan.ValidationErrorCount);
        }
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.Vulkan)]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void FullAtlasPreservesEarlierThumbnailsAndMakesRoomForNewSprites(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        var sprites = new List<IWadObject>();

        for (int i = 0; i <= WadObjectPreviewRenderer.MaxLayers; i++)
        {
            var image = ImageC.CreateNew(1100, 1100);
            MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan()).Fill(0xFF000010u + (uint)i);
            var sequence = new WadSpriteSequence(new WadSpriteSequenceId((uint)i));
            sequence.Sprites.Add(new WadSprite { Texture = new WadTexture(image) });
            sprites.Add(sequence);
        }

        using var device = CreateDevice(backend);
        using var renderer = new OffscreenItemRenderer(device);
        var images = renderer.RenderThumbnails(sprites, Vector4.Zero, 32);

        for (int i = 0; i < sprites.Count; i++)
            Assert.AreEqual(0xFF000010u + (uint)i, BitConverter.ToUInt32(images[i].ToByteArray(), (16 * 32 + 16) * 4));

        for (int i = 0; i < sprites.Count; i++)
        {
            var single = renderer.RenderThumbnail(sprites[i], Vector4.Zero, 32);
            CollectionAssert.AreEqual(images[i].ToByteArray(), single.ToByteArray());
        }

        if (device is VkDevice vulkan)
            Assert.AreEqual(0, vulkan.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.Vulkan)]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void SingleMeshLargerThanAtlasKeepsItsLastMaterial(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires a graphics host.");

        var mesh = new WadMesh();
        mesh.VertexPositions.AddRange([new(-200, -200, 0), new(200, -200, 0), new(0, 200, 0)]);

        for (int i = 0; i <= WadObjectPreviewRenderer.MaxLayers; i++)
        {
            // Reserve a layer per material, with only the final triangle covering the center.
            var image = ImageC.CreateNew(1100, 1100);
            MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan()).Fill(0xFF00FF00u + (uint)i);
            mesh.Polys.Add(new WadPolygon
            {
                Shape = WadPolygonShape.Triangle,
                Index1 = 1,
                Index2 = i == WadObjectPreviewRenderer.MaxLayers ? 2 : 1,
                Texture = new TextureArea
                {
                    Texture = new WadTexture(image),
                    DoubleSided = true,
                    TexCoord1 = new Vector2(1100, 0),
                    TexCoord2 = new Vector2(0, 1100)
                }
            });
        }

        using var device = CreateDevice(backend);
        using var renderer = new OffscreenItemRenderer(device);
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var center = renderer.RenderThumbnail(item, Vector4.Zero, 64).GetPixel(32, 32);
        Assert.IsTrue(center.G > 0);
        Assert.AreEqual(0, center.R);

        if (device is VkDevice vulkan)
            Assert.AreEqual(0, vulkan.ValidationErrorCount);
    }

    private static IRhiDevice CreateDevice(RhiBackendKind backend) => backend switch
    {
        RhiBackendKind.DirectX11 => new Dx11Device(),
        RhiBackendKind.OpenGL => new GLDevice(),
        _ => new VkDevice(WindowSystem.Headless)
    };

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
