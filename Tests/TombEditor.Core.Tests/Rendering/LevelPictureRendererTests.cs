using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Extensions;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>A picture of a level has the size of its scene, shows the rooms that it is given, and leaves nothing on the device.</summary>
[TestClass]
public sealed class LevelPictureRendererTests
{
    private static readonly Vector4 _background = new(0.0f, 0.0f, 1.0f, 1.0f);

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(false, DisplayName = "Hard edges")]
    [DataRow(true, DisplayName = "Smooth edges")]
    public void APicture_ShowsTheRoomsThatItIsGiven_InTheColorsOfTheirTextures(bool antialias)
    {
        (Level level, Room west, Room east) = CreateTwoRooms();
        var middle = new Vector3(7.0f * Level.SectorSizeUnit, 0.0f, 3.0f * Level.SectorSizeUnit);
        var size = new System.Drawing.Size(128, 64);

        // Straight down over the gap between the rooms, far enough to see both.
        var camera = new ArcBallCamera(middle, MathF.PI / 2.0f, MathF.PI, -MathF.PI / 2.0f, MathF.PI / 2.0f, 12000.0f, 100.0f, 1000000.0f, float.DegreesToRadians(50.0f));
        Matrix4x4 viewProjection = camera.GetViewProjectionMatrix(size.Width, size.Height);
        using IRhiDevice device = CreateDevice();

        ExtensionPicture Draw(params Room[] rooms)
        {
            var scene = new RenderScene(level, camera, size, viewProjection, null!, default, default, default, new SectorColoringInfo(new ColorScheme()),
                false, false, false, false, true, true, true, true, true, true, true, EditorMode.FaceEdit, -1000000.0f);

            return LevelPictureRenderer.Draw(device, scene, rooms, _background, safeMode: false, antialias);
        }

        Color At(ExtensionPicture picture, Vector3 world)
        {
            Vector4 clip = Vector4.Transform(new Vector4(world, 1.0f), viewProjection);
            int x = (int)(((clip.X / clip.W * 0.5f) + 0.5f) * size.Width);
            int y = (int)((0.5f - (clip.Y / clip.W * 0.5f)) * size.Height);
            ReadOnlySpan<byte> pixel = picture.Pixels.Span.Slice(((y * size.Width) + x) * 4, 4);

            return new Color(pixel[0], pixel[1], pixel[2], pixel[3]);
        }

        Vector3 inWest = (west.WorldPos + west.GetLocalCenter()) with { Y = 0.0f };
        Vector3 inEast = (east.WorldPos + east.GetLocalCenter()) with { Y = 0.0f };
        ExtensionPicture both = Draw(west, east);

        Assert.AreEqual((128, 64), (both.Width, both.Height));
        Assert.AreEqual(new Color(255, 0, 0, 255), At(both, inWest));
        Assert.AreEqual(new Color(0, 255, 0, 255), At(both, inEast));
        Assert.AreEqual(new Color(0, 0, 255, 255), At(both, middle), "The background between the rooms.");

        ExtensionPicture one = Draw(east);

        Assert.AreEqual(new Color(0, 0, 255, 255), At(one, inWest), "The other room is not drawn.");
        Assert.AreEqual(new Color(0, 255, 0, 255), At(one, inEast));
        Assert.AreEqual(both, Draw(west, east), "The picture between leaves nothing behind.");
        AssertNoValidationErrors(device);
    }

    // Two rooms with two sectors between them, whose floors are red and green.
    private static (Level Level, Room West, Room East) CreateTwoRooms()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var west = new Room(level, 6, 6, Vector3.One, "West") { Position = new VectorInt3(0, 0, 0) };
        var east = new Room(level, 6, 6, Vector3.One, "East") { Position = new VectorInt3(8, 0, 0) };

        level.Rooms[0] = west;
        level.Rooms[1] = east;
        PaintFloor(west, 255, 0);
        PaintFloor(east, 0, 255);

        return (level, west, east);
    }

    private static void PaintFloor(Room room, byte red, byte green)
    {
        var image = ImageC.CreateNew(1, 1);

        image.SetPixel(0, 0, red, green, 0);

        var texture = new TextureArea { Texture = new WadTexture(image), TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One, TexCoord3 = Vector2.UnitY };

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor, texture);
        }

        room.BuildGeometry();
    }

    private readonly record struct Color(byte Red, byte Green, byte Blue, byte Alpha);
}
