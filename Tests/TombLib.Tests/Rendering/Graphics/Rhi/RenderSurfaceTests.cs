using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using TombLib.Rendering.Graphics.Backends.Dx11;
using TombLib.Rendering.Graphics.Backends.OpenGL;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Test.Rendering.Graphics.Rhi;

[TestClass]
public class RenderSurfaceTests
{
    [TestMethod]
    [TestCategory("Vulkan")]
    public void InterruptedDrawDoesNotBlockAnotherSurfaceOrReuseItsAcquireSemaphore()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        StaTest.Run(() =>
        {
            using var first = CreateWindow();
            using var second = CreateWindow();
            using var process = Process.GetCurrentProcess();
            var module = process.MainModule ?? throw new InvalidOperationException("Missing executable module.");
            var device = new VkDevice(WindowSystem.Win32);
            int draws = 0;

            using (device)
            {
                Assert.IsTrue(device.ValidationEnabled);
                using var a = CreateSurface(device, first.Handle, module.BaseAddress, device.SampleCount);
                using var b = CreateSurface(device, second.Handle, module.BaseAddress, 1);
                using var renderer = new WadObjectPreviewRenderer(device);
                var sprite = new WadTexture(ImageC.Red);

                void Draw(ICommandList commands)
                {
                    renderer.RenderSprite(commands, sprite, 160, 120);
                    draws++;
                }

                for (int i = 0; i < 4; i++)
                {
                    Assert.ThrowsException<OperationCanceledException>(() =>
                        a.Draw(Vector4.Zero, _ => throw new OperationCanceledException()));

                    b.Draw(Vector4.One, Draw);

                    int beforeResize = device.SwapchainCreationCount;

                    if (i % 2 == 0)
                    {
                        int width = 160 + i + 1;
                        Assert.IsTrue(MoveWindow(first.Handle, -10000, -10000, width, 120, false));
                        a.Resize(width, 120);
                    }

                    a.Draw(Vector4.One, Draw);

                    if (i % 2 == 0)
                        Assert.IsTrue(device.SwapchainCreationCount > beforeResize);

                    int creations = device.SwapchainCreationCount;
                    b.Resize(0, 0);
                    b.Draw(Vector4.Zero, _ => Assert.Fail("A minimized viewport must skip drawing."));
                    b.Resize(160, 120);
                    b.Draw(Vector4.One, Draw);
                    Assert.AreEqual(creations, device.SwapchainCreationCount);
                }
            }

            Assert.AreEqual(12, draws);
            Assert.AreEqual(0, device.ValidationErrorCount);
        });
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void OffscreenReadbackPreservesColorChannelsAndClearsPreviousGeometry()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var surface = new OffscreenSurface(device, 65, 33);
            using var triangles = new TrianglePrimitiveRenderer(device);
            const uint Red = 0xFF0000FF;
            var blue = new Vector4(0.0f, 0.0f, 1.0f, 1.0f);
            var pixels = surface.Draw(blue, commands =>
            {
                triangles.Begin();
                triangles.AddTriangle(new(-0.9f, -0.9f, 0.5f), new(0.9f, -0.9f, 0.5f), new(0.0f, 0.9f, 0.5f), Red, Red, Red);
                triangles.Flush(commands, Matrix4x4.Identity);
            });

            int center = (16 * surface.Width + 32) * 4;
            Assert.AreEqual(0xFFFF0000u, BitConverter.ToUInt32(pixels, center));
            Assert.AreEqual(0xFF0000FFu, BitConverter.ToUInt32(pixels, 0));
            var cleared = surface.Draw(blue, _ => { });
            Assert.AreEqual(0xFF0000FFu, BitConverter.ToUInt32(cleared, center));
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void SharedPipelineResolvesOnlyMultisampledEdges()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run with TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host.");

        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            VerifyEdges(device);
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void DesktopBackendResolvesOnlyMultisampledEdges(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using IRhiDevice device = backend == RhiBackendKind.DirectX11 ? new Dx11Device() : new GLDevice();
        Assert.IsTrue(device.SampleCount > 1);
        VerifyEdges(device);
    }

    private static void VerifyEdges(IRhiDevice device)
    {
        using var single = new OffscreenSurface(device, 64, 64, antialias: false);
        using var smooth = new OffscreenSurface(device, 64, 64, antialias: true);
        using var triangles = new TrianglePrimitiveRenderer(device);

        void Draw(ICommandList commands)
        {
            triangles.Begin();
            const uint white = 0xFFFFFFFF;
            triangles.AddTriangle(new(-1, -1, 0.5f), new(1, -1, 0.5f), new(-1, 1, 0.5f), white, white, white);
            triangles.Flush(commands, Matrix4x4.Identity);
        }

        var sharp = single.Draw(Vector4.Zero, Draw);
        var resolved = smooth.Draw(Vector4.Zero, Draw);
        Assert.IsTrue(sharp.Contains((byte)255));
        Assert.IsFalse(sharp.Any(value => value is > 0 and < 255));
        Assert.AreEqual(device.SampleCount > 1, resolved.Any(value => value is > 0 and < 255));
        CollectionAssert.AreEqual(sharp, single.Draw(Vector4.Zero, Draw));
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void WadPreviewSwitchesBetweenOpaqueAndTranslucentFacesWithoutRebuildingTheObject()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Set TOMBEDITOR_VK_VALIDATION=1 on a Vulkan host with the validation layer installed.");

        var image = ImageC.CreateNew(4, 4);

        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 4; x++)
                image.SetPixel(x, y, 255, 0, 0, 64);
        }

        var mesh = new WadMesh();
        mesh.VertexPositions.AddRange([new(-0.9f, -0.9f, 0.5f), new(0.9f, -0.9f, 0.5f), new(0.0f, 0.9f, 0.5f)]);
        mesh.Polys.Add(new WadPolygon
        {
            Shape = WadPolygonShape.Triangle,
            Index1 = 1,
            Index2 = 2,
            Texture = new TextureArea
            {
                Texture = new WadTexture(image),
                DoubleSided = true,
                TexCoord1 = new Vector2(4, 0),
                TexCoord2 = new Vector2(0, 4)
            }
        });
        var item = new WadStatic(new WadStaticId(1)) { Mesh = mesh };
        var device = new VkDevice(WindowSystem.Headless);

        using (device)
        {
            Assert.IsTrue(device.ValidationEnabled);
            using var surface = new OffscreenSurface(device, 33, 33);
            using var preview = new WadObjectPreviewRenderer(device);
            var background = new Vector4(0.0f, 0.0f, 1.0f, 1.0f);

            uint CenterPixel(bool transparent)
            {
                preview.AlphaTest = transparent;
                var pixels = surface.Draw(background, commands => preview.Render(commands, item, Matrix4x4.Identity));
                return BitConverter.ToUInt32(pixels, (16 * surface.Width + 16) * 4) & 0xFFFFFF;
            }

            Assert.AreEqual(0xFF0000u, CenterPixel(false));
            Assert.AreEqual(0x4000BFu, CenterPixel(true));
            Assert.AreEqual(0xFF0000u, CenterPixel(false));
        }

        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void DesktopViewportsCanReopenAndShareTexturesWithThumbnails(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        StaTest.Run(() =>
        {
            using var first = CreateWindow();
            using var second = CreateWindow();
            using var process = Process.GetCurrentProcess();
            var module = process.MainModule ?? throw new InvalidOperationException("Missing executable module.");
            using IRhiDevice device = backend == RhiBackendKind.DirectX11 ? new Dx11Device() : new GLDevice();
            using var renderer = new WadObjectPreviewRenderer(device);
            using var preview = new OffscreenSurface(device, 160, 120);
            using var persistent = CreateSurface(device, first.Handle, module.BaseAddress, 1);
            var sprite = new WadTexture(ImageC.Red);

            void Draw(ICommandList commands) => renderer.RenderSprite(commands, sprite, 160, 120);

            for (int i = 0; i < 2; i++)
            {
                using (var other = CreateSurface(device, second.Handle, module.BaseAddress, device.SampleCount))
                {
                    Assert.IsTrue(other.Draw(Vector4.Zero, Draw));
                    other.Resize(0, 0);
                    Assert.IsFalse(other.Draw(Vector4.Zero, _ => Assert.Fail("A minimized viewport must skip drawing.")));
                    Assert.IsTrue(persistent.Draw(Vector4.Zero, Draw));

                    other.Resize(192, 128);
                    Assert.IsTrue(other.Draw(Vector4.Zero, Draw));
                }

                persistent.Draw(Vector4.Zero, Draw);
                var pixels = preview.Draw(Vector4.Zero, Draw);
                Assert.AreEqual(0xFFFF0000u, BitConverter.ToUInt32(pixels, (60 * 160 + 80) * 4));
            }
        });
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void ThumbnailBatchReadsEveryRowOfEachResolvedFrame(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using IRhiDevice device = backend == RhiBackendKind.DirectX11 ? new Dx11Device() : new GLDevice();
        using var surface = new OffscreenSurface(device, 65, 33);
        using var triangles = new TrianglePrimitiveRenderer(device);

        void Draw(ICommandList commands, int index)
        {
            triangles.Begin();
            uint color = index == 0 ? 0xFF0000FFu : 0xFF00FF00u;
            triangles.AddTriangle(new(-1, -1, 0.5f), new(1, -1, 0.5f), new(0, 1, 0.5f), color, color, color);
            triangles.Flush(commands, Matrix4x4.Identity);
        }

        var first = surface.Draw(Vector4.Zero, commands => Draw(commands, 0));
        var second = surface.Draw(Vector4.Zero, commands => Draw(commands, 1));
        CollectionAssert.AreNotEqual(first, second);

        var frames = new byte[first.Length + second.Length];
        surface.DrawBatch(Vector4.Zero, 2, Draw, frames);
        CollectionAssert.AreEqual(first, frames[..first.Length]);
        CollectionAssert.AreEqual(second, frames[first.Length..]);
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    [DataRow(RhiBackendKind.Vulkan)]
    public void InvalidThumbnailRequestsLeaveAnActiveFrameIntact(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using var device = CreateHeadlessDevice(backend);
        using var viewport = new OffscreenSurface(device, 32, 32);
        using var thumbnail = new OffscreenSurface(device, 16, 16);
        var buffer = new byte[16 * 16 * 4 - 1];
        var pixels = viewport.Draw(Vector4.One, _ =>
        {
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                thumbnail.Draw(Vector4.Zero, commands => Assert.Fail(), buffer));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                thumbnail.DrawBatch(Vector4.Zero, 0, (_, _) => Assert.Fail(), buffer));
            Assert.ThrowsException<ArgumentOutOfRangeException>(() =>
                thumbnail.DrawBatch(Vector4.Zero, 2, (_, _) => Assert.Fail(), buffer));
        });

        Assert.IsFalse(pixels.AsSpan().ContainsAnyExcept(byte.MaxValue));
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    [DataRow(RhiBackendKind.Vulkan)]
    public void InvalidBufferWritesLeaveTheNextUploadUsable(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using var device = CreateHeadlessDevice(backend);
        var desc = new BufferDesc(16, BufferUsage.DynamicVertex, BufferBindFlags.Vertex);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => device.CreateBuffer(desc, new byte[17]));

        var buffer = device.CreateBuffer(desc, new byte[4]);

        try
        {
            using var surface = new OffscreenSurface(device, 16, 16);
            surface.Draw(Vector4.Zero, commands =>
            {
                byte[] data = [1, 2, 3, 4];
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => commands.UpdateBuffer(buffer, -1, data));
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => commands.UpdateBuffer(buffer, 13, data));
                Assert.ThrowsException<ArgumentOutOfRangeException>(() => commands.UpdateBuffer(buffer, int.MaxValue, data));
                commands.UpdateBuffer(buffer, 12, data);
            });
        }
        finally
        {
            device.Destroy(buffer);
        }
    }

    private static IRhiDevice CreateHeadlessDevice(RhiBackendKind backend) => backend switch
    {
        RhiBackendKind.DirectX11 => new Dx11Device(),
        RhiBackendKind.OpenGL => new GLDevice(),
        RhiBackendKind.Vulkan => new VkDevice(WindowSystem.Headless),
        _ => throw new ArgumentOutOfRangeException(nameof(backend))
    };

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    [DataRow(RhiBackendKind.Vulkan)]
    public void InvalidTextureRequestsAreRejectedBeforeNativeAllocationOrUpload(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using var device = CreateHeadlessDevice(backend);
        var limits = device.Capabilities;

        TextureDesc ArrayTexture(int width, int layers, int mips = 1) => new(TextureKind.Texture2DArray,
            width, 2, Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource, arrayLayers: layers, mipLevels: mips);

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => device.CreateTexture(ArrayTexture(limits.MaxTextureSize + 1, 1), []));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => device.CreateTexture(ArrayTexture(2, limits.MaxTextureArrayLayers + 1), []));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => device.CreateTexture(ArrayTexture(2, 0), []));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => device.CreateTexture(ArrayTexture(2, 1, 3), []));
        Assert.ThrowsException<ArgumentException>(() => device.CreateTexture(ArrayTexture(2, 1), new byte[15]));

        if (device.SampleCount > 1)
        {
            var target = new TextureDesc(TextureKind.Texture2D, 2, 2, Format.B8G8R8A8_UNorm,
                TextureBindFlags.RenderTarget, samples: device.SampleCount);
            var pixels = new byte[16];
            Assert.ThrowsException<NotSupportedException>(() => device.CreateTexture(target, pixels));
            var texture = device.CreateTexture(target, []);

            try
            {
                Assert.ThrowsException<NotSupportedException>(() => device.UpdateTexture(texture, 0, 0, 0, 2, 2, 8, pixels));
            }
            finally
            {
                device.Destroy(texture);
            }
        }

        if (device is VkDevice vulkan)
            Assert.AreEqual(0, vulkan.ValidationErrorCount);
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    [DataRow(RhiBackendKind.Vulkan)]
    public void TextureUploadSkipsBytePaddingBetweenRows(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using var device = CreateHeadlessDevice(backend);
        var texture = device.CreateTexture(new TextureDesc(TextureKind.Texture2DArray, 1, 3,
            Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource, arrayLayers: 2), []);

        try
        {
            byte[] padded = [1, 2, 3, 4, 99, 5, 6, 7, 8, 99, 9, 10, 11, 12];
            Assert.ThrowsException<ArgumentException>(() => device.UpdateTexture(texture, 1, 0, 0, 1, 3, 5, padded.AsSpan(0, 13)));
            device.UpdateTexture(texture, 1, 0, 0, 1, 3, 5, padded);
            var result = new byte[12];
            device.ReadTextureLayer(texture, 1, result);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, result);
        }
        finally
        {
            device.Destroy(texture);
        }
    }

    [TestMethod]
    [TestCategory("Graphics")]
    [DataRow(RhiBackendKind.DirectX11)]
    [DataRow(RhiBackendKind.OpenGL)]
    public void ClearingNewAtlasLayersPreservesInitialPixels(RhiBackendKind backend)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Run on a desktop with graphics drivers enabled.");

        using IRhiDevice device = backend == RhiBackendKind.DirectX11 ? new Dx11Device() : new GLDevice();
        const int width = 17;
        const int height = 11;
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)173);
        var texture = device.CreateTexture(new TextureDesc(TextureKind.Texture2DArray, width, height,
            Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource, arrayLayers: 3), pixels);

        try
        {
            for (int layer = 1; layer < 3; layer++)
                device.UpdateTexture(texture, layer, 0, 0, width, height, width * 4, pixels);

            device.ClearTexture(texture, 1);
            var result = new byte[pixels.Length];
            device.ReadTextureLayer(texture, 0, result);
            CollectionAssert.AreEqual(pixels, result);

            for (int layer = 1; layer < 3; layer++)
            {
                device.ReadTextureLayer(texture, layer, result);
                Assert.IsFalse(result.AsSpan().ContainsAnyExcept((byte)0));
            }
        }
        finally
        {
            device.Destroy(texture);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool MoveWindow(nint window, int x, int y, int width, int height, bool repaint);

    private static HwndSource CreateWindow() => new(new HwndSourceParameters("Graphics surface test")
    {
        PositionX = -10000,
        PositionY = -10000,
        Width = 160,
        Height = 120,
        WindowStyle = unchecked((int)0x80000000)
    });

    private static RenderSurface CreateSurface(IRhiDevice device, IntPtr window, IntPtr module, int samples)
        => new(device, new SwapchainDesc(window, module, 160, 120, Format.B8G8R8A8_UNorm, Format.D24_UNorm_S8_UInt, samples));
}
