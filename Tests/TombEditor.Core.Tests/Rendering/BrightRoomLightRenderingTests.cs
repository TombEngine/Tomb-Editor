using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>Room light above 1.0 on a floor in the lighting view, compared with the numbers that the formula of each engine gives.</summary>
[TestClass]
public sealed class BrightRoomLightRenderingTests
{
    private const int ImageSize = 65;

    // The formulas of the engines, for a texel and a light of one channel, both from 0 to 1 and more.
    private static float Expected(TRVersion.Game version, float texel, float light) => version switch
    {
        TRVersion.Game.TR2 => texel * MathF.Min(light, 1.0f),
        TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2X => texel * MathF.Min(light, 1.5f),
        TRVersion.Game.TR4 or TRVersion.Game.TRNG or TRVersion.Game.TR5 => (texel * MathF.Min(light, 1.0f)) + (MathF.Max(light - 1.0f, 0.0f) * 64.0f / 255.0f),
        _ => texel * light
    };

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR1X)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR2X)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFloorIsAsBrightAsInTheGame(TRVersion.Game version)
    {
        // The light words of 5 bits, and the steps in which the shader draws them.
        const float Tolerance = 5.0f;

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        foreach (byte texel in new byte[] { 0, 64, 128 })
        {
            Level level = CreateFloor(version, texel, texel, BlendMode.Normal, doubleSided: false);

            foreach (float light in new[] { 0.5f, 1.0f, 1.25f, 1.5f, 1.875f })
            {
                float brightness = Draw(level, surface, renderer, [new(light), new(light), new(light)]).Middle;

                Assert.AreEqual(MathF.Min(Expected(version, texel / 255.0f, light), 1.0f) * 255.0f, brightness, Tolerance, $"Texel {texel}, light {light}");
            }

            // From a bright corner to dark ones, each engine blends the corners and not the finished colors.
            float faded = Draw(level, surface, renderer, [new(1.75f), new(0.25f), new(0.25f)]).Middle;
            float[] corners = [Expected(version, texel / 255.0f, 1.75f), Expected(version, texel / 255.0f, 0.25f)];

            Assert.IsTrue(faded >= corners.Min() * 255.0f - Tolerance && faded <= corners.Max() * 255.0f + Tolerance, $"Texel {texel}, from bright to dark: {faded}");
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheHolesOfATextureStayHoles(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        // The left half of the texture is gray, and the right half is a hole.
        Level level = CreateFloor(version, 128, null, BlendMode.AlphaTest, doubleSided: true);
        (float left, float right) = Draw(level, surface, renderer, [new(1.5f), new(1.5f), new(1.5f)]).Halves;

        Assert.AreEqual(0.0f, MathF.Min(left, right), "The background shows through the hole.");
        Assert.AreEqual(Expected(version, 128.0f / 255.0f, 1.5f) * 255.0f, MathF.Max(left, right), 5.0f);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void ASelectionAndAHighlightAreDrawnOnce()
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Level level = CreateFloor(TRVersion.Game.TombEngine, 64, 64, BlendMode.Normal, doubleSided: false);
        Vector3[] light = [new(1.5f), new(1.5f), new(1.5f)];

        // The highlight adds a fifth of white.
        float highlighted = Draw(level, surface, renderer, light, highlight: new RectangleInt2(3, 3, 3, 3)).Middle;

        Assert.AreEqual((64.0f * 1.5f) + (0.2f * 255.0f), highlighted, 5.0f);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4, 1.0f)]
    [DataRow(TRVersion.Game.TR4, 1.875f)]
    [DataRow(TRVersion.Game.TombEngine, 1.0f)]
    [DataRow(TRVersion.Game.TombEngine, 1.875f)]
    public void ASelectionShowsOnAWhiteFace(TRVersion.Game version, float light)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Level level = CreateFloor(version, 255, 255, BlendMode.Normal, doubleSided: false);
        var sector = new RectangleInt2(3, 3, 3, 3);

        // The selection is red, and the brightness is the one of the blue channel.
        Assert.AreEqual(255.0f, Draw(level, surface, renderer, [new(light), new(light), new(light)]).Middle);
        Assert.AreEqual(0.9f * 255.0f, Draw(level, surface, renderer, [new(light), new(light), new(light)], selection: sector).Middle, 1.0f);
        Assert.AreEqual(0.9f * 255.0f, Draw(level, surface, renderer, [new(light), new(light), new(light)], sector, sector).Middle, 1.0f);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ASelectionLeavesTheBrightLightOfADarkFace(TRVersion.Game version)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);

        Level level = CreateFloor(version, 64, 64, BlendMode.Normal, doubleSided: false);
        Vector3[] light = [new(1.5f), new(1.5f), new(1.5f)];

        // The selection is red, and the brightness is the one of the blue channel.
        Assert.AreEqual(Draw(level, surface, renderer, light).Middle, Draw(level, surface, renderer, light, selection: new RectangleInt2(3, 3, 3, 3)).Middle, 1.0f);
        AssertNoValidationErrors(device);
    }

    private static (float Middle, (float Left, float Right) Halves) Draw(Level level, OffscreenSurface surface, LevelRenderer renderer, Vector3[] light, RectangleInt2? highlight = null, RectangleInt2? selection = null)
    {
        Room room = level.Rooms[0];

        for (int i = 0; i < room.Drawn.Colors.Count; i++)
            room.Drawn.ColorSpan[i] = light[i % 3];

        renderer.InvalidateRoomLighting(room);

        Vector3 target = room.WorldPos + new Vector3(3.5f * Level.SectorSizeUnit, 0, 3.5f * Level.SectorSizeUnit);
        var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
        Matrix4x4 projection = Matrix4x4.CreateLookAtLeftHanded(target + (Vector3.UnitY * 512.0f), target, Vector3.UnitZ)
            * Matrix4x4.CreateOrthographicLeftHanded(1024, 1024, 1, 1024);
        var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, room,
            selection ?? new RectangleInt2(-1, -1, -1, -1), highlight ?? new RectangleInt2(-1, -1, -1, -1), default, new SectorColoringInfo(new ColorScheme { ColorSelection = new Vector4(1.0f, 0.0f, 0.0f, 1.0f) }), false, false, false, false,
            false, false, false, false, false, false, false, EditorMode.Lighting, 1.5f / 1024.0f);

        byte[] picture = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [room]));

        // Beside the middle, where the two triangles of the floor meet.
        return (Pixel(ImageSize / 2, (ImageSize / 2) + 4), (Pixel(8, 24), Pixel(ImageSize - 8, 40)));

        float Pixel(int x, int y)
            => picture[((y * ImageSize) + x) * 4];
    }

    // A level with one textured floor sector, whose texture has a gray of its own on each half; null is a hole.
    private static Level CreateFloor(TRVersion.Game version, byte left, byte? right, BlendMode blendMode, bool doubleSided)
    {
        ImageC image = ImageC.CreateNew(64, 64);

        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                byte gray = x < 32 ? left : right ?? 0;
                image.SetPixel(x, y, gray, gray, gray, (byte)(x < 32 || right is not null ? 255 : 0));
            }
        }

        Level level = Level.CreateSimpleLevel(version);
        Room room = level.Rooms[0];

        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, new TextureArea
        {
            Texture = new WadTexture(image),
            TexCoord0 = Vector2.Zero,
            TexCoord1 = new Vector2(64, 0),
            TexCoord2 = new Vector2(64, 64),
            TexCoord3 = new Vector2(0, 64),
            BlendMode = blendMode,
            DoubleSided = doubleSided
        });
        room.BuildGeometry();
        return level;
    }
}
