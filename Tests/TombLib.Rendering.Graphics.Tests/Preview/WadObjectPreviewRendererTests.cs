using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Rendering.Graphics.Tests.Preview;

[TestClass]
public sealed class WadObjectPreviewRendererTests
{
    private static WadMesh CreateRedVertexMesh()
    {
        var white = ImageC.CreateNew(4, 4);
        white.ToByteArray().AsSpan().Fill(byte.MaxValue);
        var mesh = new WadMesh
        {
            LightingType = WadMeshLightingType.VertexColors,
            VertexPositions = [new(-1, -1, 0.5f), new(1, -1, 0.5f), new(0, 1, 0.5f)],
            VertexColors = [Vector3.UnitX, Vector3.UnitX, Vector3.UnitX]
        };
        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index1 = 1,
            Index2 = 2,
            Texture = new TextureArea
            {
                DoubleSided = true,
                Texture = new WadTexture(white),
                TexCoord1 = Vector2.UnitX,
                TexCoord2 = Vector2.UnitY
            }
        });

        return mesh;
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ObjectPreviewsShowTheUntintedTextureForStaticsAndMoveables()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var mesh = CreateRedVertexMesh();
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var moveable = new WadMoveable(new WadMoveableId(1));
        moveable.Bones.Add(new WadBone { Mesh = mesh });
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 65, 65);

            uint Center(IWadObject model)
            {
                var pixels = surface.Draw(Vector4.Zero, commands => renderer.Render(commands, model, Matrix4x4.Identity));
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
            }

            Assert.AreEqual(0xFFFFFFFFu, Center(item));
            Assert.AreEqual(0xFFFFFFFFu, Center(moveable));
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void EditorLightingSwitchesBetweenClassicLuminanceTenColorsAndUnlitAnimation()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var mesh = CreateRedVertexMesh();
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 65, 65);

            uint Center(bool skin = false)
            {
                var pixels = surface.Draw(Vector4.Zero, commands =>
                {
                    if (skin)
                    {
                        renderer.RenderSkin(commands, mesh, Matrix4x4.Identity, [Matrix4x4.Identity]);
                        return;
                    }

                    renderer.BeginMeshBatch();
                    renderer.QueueLitMesh(mesh, Matrix4x4.Identity);
                    renderer.FlushMeshBatch(commands, Matrix4x4.Identity);
                });
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
            }

            Assert.AreEqual(0xFFFF0000u, Center());
            renderer.UseVertexLuminance = true;
            Assert.AreEqual(0xFF363636u, Center());
            renderer.UseVertexLuminance = false;
            Assert.AreEqual(0xFFFF0000u, Center());
            Assert.AreEqual(0xFFFFFFFFu, Center(skin: true));
            mesh.LightingType = WadMeshLightingType.Normals;
            Assert.AreEqual(0xFFFFFFFFu, Center());
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void WideSpriteRetainsItsAspectAndSamplesBothEndsOfTheOriginal()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var image = ImageC.CreateNew(4096, 256);
        var source = MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan());

        for (int y = 0; y < image.Height; y++)
        {
            var row = source.Slice(y * image.Width, image.Width);
            row[..2048].Fill(0xFFFF0000u);
            row[2048..].Fill(0xFF00FF00u);
        }

        var sprite = new WadTexture(image);
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 257, 65);
            var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderSprite(commands, sprite, 257, 65));
            uint Pixel(int x, int y) => BitConverter.ToUInt32(pixels, (y * 257 + x) * 4);

            Assert.AreEqual(0xFFFF0000u, Pixel(24, 32));
            Assert.AreEqual(0xFF00FF00u, Pixel(232, 32));
            Assert.AreEqual(0u, Pixel(128, 20));
            Assert.AreEqual(4096, sprite.Image.Width);
            Assert.AreEqual(256, sprite.Image.Height);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ExpandingTheAtlasPreservesCachedSpritesAcrossLayers()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        static WadTexture Sprite(uint color)
        {
            // Each square takes more than half the layer along both axes.
            var image = ImageC.CreateNew(1100, 1100);
            MemoryMarshal.Cast<byte, uint>(image.ToByteArray().AsSpan()).Fill(color);
            return new WadTexture(image);
        }

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 65, 65);
            var red = Sprite(0xFFFF0000);
            var green = Sprite(0xFF00FF00);
            var blue = Sprite(0xFF0000FF);

            uint Center(WadTexture sprite)
            {
                var pixels = surface.Draw(Vector4.Zero, commands => renderer.RenderSprite(commands, sprite, 65, 65));
                return BitConverter.ToUInt32(pixels, (32 * 65 + 32) * 4);
            }

            Assert.AreEqual(0xFFFF0000u, Center(red));
            Assert.AreEqual(0xFF00FF00u, Center(green));
            Assert.AreEqual(0xFF0000FFu, Center(blue));
            Assert.AreEqual(0xFFFF0000u, Center(red));
            Assert.AreEqual(0xFF00FF00u, Center(green));
            renderer.InvalidateAll();
            Assert.AreEqual(0xFF0000FFu, Center(blue));
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void EngineMoveablesProduceVisiblePixelsWithoutAWindow()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Wads", "TombEngine.wad2");
        var wad = Wad2Loader.LoadFromFile(path, withSounds: false);
        Assert.IsTrue(wad.Moveables.Count > 0);
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var renderer = new WadObjectPreviewRenderer(device);
            using var surface = new OffscreenSurface(device, 128, 128);
            var pixels = new byte[128 * 128 * 4];

            foreach (var item in wad.Moveables.Values)
            {
                var camera = renderer.CreateCamera(item, 50.0f);
                Assert.IsNotNull(camera, $"Missing bounds for moveable {item.Id.TypeId}.");
                var projection = camera.GetViewProjectionMatrix(128, 128);
                surface.Draw(Vector4.Zero, commands => renderer.Render(commands, item, projection), pixels);
                Assert.IsTrue(pixels.AsSpan().ContainsAnyExcept((byte)0), $"Empty preview for moveable {item.Id.TypeId}.");
            }
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }
}
