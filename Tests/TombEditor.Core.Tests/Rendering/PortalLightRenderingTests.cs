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

/// <summary>
/// The lighting view of two rooms beside each other, a dark one and a bright one, from straight above. With the variable TOMBEDITOR_RENDER_DIR the pictures are written to its folder.
/// </summary>
[TestClass]
public sealed class PortalLightRenderingTests
{
    private const int ImageSize = 256;
    private const int RoomSize = 6;

    // The portal lies in the middle of the picture, and a sector is 32 pixels wide.
    private const int PortalColumn = ImageSize / 2;
    private const int Row = (ImageSize / 2) + 8;

    private static readonly TextureArea s_white = new()
    {
        Texture = new WadTexture(CreateWhite()),
        TexCoord1 = Vector2.UnitX,
        TexCoord2 = Vector2.One,
        TexCoord3 = Vector2.UnitY
    };

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void TheLightFadesAcrossAPortal_AndFollowsTheRoomBeyondIt(TRVersion.Game version)
    {
        Level level = Level.CreateSimpleLevel(version);
        Room dark = AddRoom(level, 0, 0, new Vector3(0.25f));
        Room bright = AddRoom(level, 1, RoomSize - 2, new Vector3(0.75f));
        var portal = new PortalInstance(new RectangleInt2(RoomSize - 1, 1, RoomSize - 1, RoomSize - 2), PortalDirection.WallPositiveX, bright);

        dark.AddObject(level, portal);

        foreach (Room room in level.ExistingRooms)
            room.Rebuild(relight: true);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, ImageSize, ImageSize, antialias: false);
        var pictures = new List<byte[]>();

        byte[] matched = Draw();

        // The edge has three quarters of the light of the room that comes first: 0.375. The sectors away from the portal keep the light of their rooms.
        AssertBrightness(matched, PortalColumn - 2, 0.375f, "the dark side");
        AssertBrightness(matched, PortalColumn + 1, 0.375f, "the bright side");
        AssertBrightness(matched, PortalColumn - 48, 0.25f, "the dark room");
        AssertBrightness(matched, PortalColumn + 48, 0.75f, "the bright room");

        // Only the bright room is lit again and announced; the edge of the dark one follows.
        bright.Properties.AmbientLight = new Vector3(0.5f);
        bright.RebuildLighting(false);
        renderer.InvalidateRoomLighting(bright);

        byte[] dimmed = Draw();

        AssertBrightness(dimmed, PortalColumn - 2, 0.3125f, "the dark side after the change");
        AssertBrightness(dimmed, PortalColumn + 1, 0.3125f, "the bright side after the change");

        // The opacity belongs to one side of a portal.
        portal.Opacity = PortalOpacity.SolidFaces;
        portal.FindOppositePortal(dark).Opacity = PortalOpacity.SolidFaces;
        renderer.InvalidatePortals(dark);
        renderer.InvalidatePortals(bright);

        byte[] solid = Draw();

        AssertBrightness(solid, PortalColumn - 2, 0.25f, "the dark side of a solid portal");
        AssertBrightness(solid, PortalColumn + 1, 0.5f, "the bright side of a solid portal");

        WritePictures(pictures, $"portal-light-{version}.png");
        AssertNoValidationErrors(device);

        byte[] Draw()
        {
            Vector3 target = bright.WorldPos + new Vector3(Level.SectorSizeUnit, 0.0f, RoomSize * Level.SectorSizeUnit / 2.0f);
            var camera = new ArcBallCamera(target, 0, 0, -1.57f, 1.57f, 1000, 10, 100000, 1);
            Matrix4x4 projection = Matrix4x4.CreateLookAtLeftHanded(target + (Vector3.UnitY * 512.0f), target, Vector3.UnitZ)
                * Matrix4x4.CreateOrthographicLeftHanded(8 * Level.SectorSizeUnit, 8 * Level.SectorSizeUnit, 1, 1024);
            var scene = new RenderScene(level, camera, new System.Drawing.Size(ImageSize, ImageSize), projection, dark,
                default, default, default, new SectorColoringInfo(new ColorScheme()), false, false, false, false,
                false, false, false, false, false, true, false, EditorMode.Lighting, 10);

            byte[] picture = surface.Draw(Vector4.Zero, commands => renderer.RenderFrame(commands, scene, [dark, bright]));
            pictures.Add(picture);
            return picture;
        }
    }

    private static Room AddRoom(Level level, int slot, int x, Vector3 light)
    {
        var room = new Room(level, RoomSize, RoomSize, light, "Room " + slot) { Position = new VectorInt3(x, 0, 0) };
        level.Rooms[slot] = room;

        // A face without a texture is drawn without light.
        for (int sectorX = 1; sectorX < RoomSize - 1; sectorX++)
        {
            for (int sectorZ = 1; sectorZ < RoomSize - 1; sectorZ++)
                room.Sectors[sectorX, sectorZ].SetFaceTexture(SectorFace.Floor, s_white);
        }

        return room;
    }

    private static ImageC CreateWhite()
    {
        ImageC image = ImageC.CreateNew(1, 1);
        image.SetPixel(0, 0, 255, 255, 255, 255);
        return image;
    }

    private static void AssertBrightness(byte[] picture, int column, float light, string where)
    {
        // Two pixels of the fade.
        const float Tolerance = 8.0f;

        Assert.AreEqual(light * 255.0f, picture[((Row * ImageSize) + column) * 4], Tolerance, where);
    }

    // Writes the pictures below each other, so they can be looked at; it does nothing without the variable.
    private static void WritePictures(List<byte[]> pictures, string name)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR") is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray([.. pictures.SelectMany(static picture => picture)], ImageSize, ImageSize * pictures.Count).SaveToFile(Path.Combine(folder, name));
    }
}
