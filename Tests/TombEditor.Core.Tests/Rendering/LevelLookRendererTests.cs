using System.Numerics;
using TestSupport;
using TombEditor.Navigation;
using TombEditor.Rendering;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// A look draws the level offscreen from its own camera and reads the picture back: the rooms it starts from, the rooms it reaches, the size it was asked for and an opaque picture.
/// </summary>
[TestClass]
public sealed class LevelLookRendererTests
{
    private const uint Red = 0xFF0000u;
    private const uint Green = 0x00FF00u;

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void ALookFromAboveShowsTheFloorsOfTheRoomsItDraws_AtTheSizeAskedFor_AndTheRoomScopeDecidesWhichRoomsAreDrawn()
    {
        (Level level, Room west, Room east) = CreateTwoRooms();
        var scheme = new ColorScheme { Color3DBackground = new Vector4(0.0f, 0.0f, 1.0f, 1.0f) };
        var coloring = new SectorColoringInfo(scheme);

        // Straight down over the gap between the rooms, far enough to see both.
        var middle = new Vector3(7.0f * Level.SectorSizeUnit, 0.0f, 3.0f * Level.SectorSizeUnit);
        LookCamera camera = LookCamera.Create(middle, 0.0f, 90.0f, 12000.0f, 50.0f);
        using var device = CreateDevice();
        var renderer = new LevelLookRenderer(device);

        LookPicture Look(Room? start, LookRoomScope scope, bool labels = false)
        {
            var request = new LookRequest(level, camera, 128, 64, new LookOptions(Rooms: scope, Horizon: false, RoomLabels: labels)) { Room = start, Coloring = coloring };

            return renderer.Render(request);
        }

        uint At(LookPicture picture, Vector3 world)
            => PixelAt(picture, camera, world);

        Vector3 westMiddle = (west.WorldPos + west.GetLocalCenter()) with { Y = 0.0f };
        Vector3 eastMiddle = (east.WorldPos + east.GetLocalCenter()) with { Y = 0.0f };

        LookPicture both = Look(west, LookRoomScope.All);

        Assert.AreEqual(128, both.Image.Width);
        Assert.AreEqual(64, both.Image.Height);
        Assert.AreEqual(0xFF000000u | Red, At(both, westMiddle), "The floor of the west room, opaque.");
        Assert.AreEqual(0xFF000000u | Green, At(both, eastMiddle), "The floor of the east room.");
        Assert.AreEqual(0xFF0000FFu, At(both, middle), "The gap between the rooms shows the background of the 3D view.");
        CollectionAssert.AreEquivalent(new[] { west, east }, both.Rooms.ToArray());

        LookPicture one = Look(west, LookRoomScope.Room);

        Assert.AreEqual(0xFF000000u | Red, At(one, westMiddle));
        Assert.AreEqual(0xFF0000FFu, At(one, eastMiddle), "Only the room the look starts from is drawn.");
        CollectionAssert.AreEqual(new[] { west }, one.Rooms.ToArray());

        LookPicture fromEast = Look(east, LookRoomScope.Portals);

        Assert.AreEqual(0xFF0000FFu, At(fromEast, westMiddle), "The rooms are not joined by a portal, so the west room is not reached.");
        Assert.AreEqual(0xFF000000u | Green, At(fromEast, eastMiddle));

        LookPicture labeled = Look(null, LookRoomScope.Room, labels: true);

        CollectionAssert.AreEquivalent(new[] { west, east }, labeled.Rooms.ToArray(), "Without a start room every room is drawn.");
        Assert.AreNotEqual(0xFF000000u | Red, At(labeled, westMiddle), "The label of the room covers its middle.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TwoLooksFromDifferentCamerasDrawWhatEachCameraSees_OnOneDevice()
    {
        (Level level, Room west, Room east) = CreateTwoRooms();
        using var device = CreateDevice();
        var renderer = new LevelLookRenderer(device);

        uint Middle(Room room)
        {
            // Framed as view.focus frames a room, looking straight down.
            LookCamera camera = LookCamera.Orbit(ViewFocus.OfRoom(room), 0.0f, 90.0f, 50.0f);
            LookPicture picture = renderer.Render(new LookRequest(level, camera, 96, 64, new LookOptions(Rooms: LookRoomScope.All)) { Room = room });

            return BitConverter.ToUInt32(picture.Image.ToByteArray(), (32 * 96 + 48) * 4) & 0xFFFFFF;
        }

        Assert.AreEqual(Red, Middle(west));
        Assert.AreEqual(Green, Middle(east));
        Assert.AreEqual(Red, Middle(west), "A look leaves nothing behind that the next look draws.");
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TheTextureViewsDrawUntexturedFacesAsTheGeometryView_SelectionIncluded_AndInvisibleFacesAsTheirGridOutline()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var room = new Room(level, 6, 6, Vector3.One, "Untextured");

        level.Rooms[0] = room;
        room.Sectors[3, 3].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        room.Sectors[4, 3].SetFaceTexture(SectorFace.Floor, TextureArea.Invisible);
        room.BuildGeometry();

        var scheme = new ColorScheme { Color3DBackground = new Vector4(0.0f, 0.0f, 1.0f, 1.0f), ColorFloor = new Vector4(1.0f, 0.0f, 0.0f, 1.0f), ColorSelection = new Vector4(0.0f, 1.0f, 0.0f, 1.0f) };
        var coloring = new SectorColoringInfo(scheme);
        Vector3 SectorPoint(float x, float z) => new(x * Level.SectorSizeUnit, 0.0f, z * Level.SectorSizeUnit);
        LookCamera camera = LookCamera.Create(SectorPoint(3.5f, 3.5f), 0.0f, 90.0f, 3000.0f, 50.0f);
        using var device = CreateDevice();
        var renderer = new LevelLookRenderer(device);

        LookPicture Look(LookShading shading, bool markers = true)
            => renderer.Render(new LookRequest(level, camera, 128, 128, new LookOptions(Shading: shading, Rooms: LookRoomScope.Room, Markers: markers, Horizon: false)) { Room = room, Coloring = coloring, MarkedArea = new RectangleInt2(2, 4, 2, 4) });

        LookPicture geometry = Look(LookShading.Geometry);
        uint untextured = PixelAt(geometry, camera, SectorPoint(2.5f, 3.5f));

        Assert.AreEqual(0xFF000000u | Red, untextured, "The geometry view draws the floor in its sector color.");
        Assert.AreEqual(0xFF000000u | Green, PixelAt(geometry, camera, SectorPoint(2.5f, 4.5f)), "The geometry view fills a selected sector with the selection color.");

        foreach (LookShading shading in new[] { LookShading.Textured, LookShading.Lit })
        {
            LookPicture look = Look(shading);

            Assert.AreEqual(untextured, PixelAt(look, camera, SectorPoint(2.5f, 3.5f)), $"{shading}: an untextured face shows its sector color.");
            Assert.AreEqual(0xFF000000u | Green, PixelAt(look, camera, SectorPoint(2.5f, 4.5f)), $"{shading}: a selected untextured face shows the selection color.");
            Assert.AreEqual(0xFF0000FFu, PixelAt(look, camera, SectorPoint(3.5f, 3.5f)), $"{shading}: an invisible face shows what is behind it.");
            Assert.AreEqual(0xFF000000u, PixelAt(look, camera, SectorPoint(4.0f, 3.5f)), $"{shading}: the grid outline of an invisible face.");
            Assert.AreEqual(0xFF0000FFu, PixelAt(Look(shading, markers: false), camera, SectorPoint(4.0f, 3.5f)), $"{shading}: without the markers an invisible face has no outline.");
        }

        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void LaraStandsInThePictureOfALook_AndNotInTheLevel()
    {
        (Level level, Room west, _) = CreateTwoRooms();
        var lara = new WadMoveable(WadMoveableId.Lara);

        lara.Bones.Add(new WadBone { Mesh = CreatePlate(256.0f, CreateColor(0, 0, 255)) });

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        wad.Moveables.Add(lara.Id, lara);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));

        Vector3 middle = (west.WorldPos + west.GetLocalCenter()) with { Y = 0.0f };
        LookCamera camera = LookCamera.Create(middle, 0.0f, 90.0f, 6000.0f, 50.0f);
        using var device = CreateDevice();
        var request = new LookRequest(level, camera, 96, 64, new LookOptions(Rooms: LookRoomScope.Room, Horizon: false)) { Room = west };

        LookPicture without = new LevelLookRenderer(device).Render(request);
        LookPicture with = new LevelLookRenderer(device).Render(request with { Lara = new LookLara(middle, 180.0f) });

        Assert.AreEqual(0xFF000000u | Red, PixelAt(without, camera, middle));
        Assert.AreEqual(0xFF0000FFu, PixelAt(with, camera, middle));
        Assert.AreEqual(0, west.Objects.Count);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void ALitLookShowsAnObjectInTheLightOfItsRoom()
    {
        (Level level, Room west, _) = CreateTwoRooms();
        var plate = new WadStatic(new WadStaticId(1)) { Mesh = CreatePlate(256.0f, CreateColor(0, 0, 255)) };
        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        wad.Statics.Add(plate.Id, plate);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        west.Properties.AmbientLight = new Vector3(0.5f);

        Vector3 middle = west.GetLocalCenter() with { Y = 0.0f };

        west.AddObject(level, new StaticInstance { WadObjectId = plate.Id, Position = middle });

        LookCamera camera = LookCamera.Create(west.WorldPos + middle, 0.0f, 90.0f, 6000.0f, 50.0f);
        using var device = CreateDevice();

        uint Blue(LookShading shading)
            => PixelAt(new LevelLookRenderer(device).Render(new LookRequest(level, camera, 96, 64, new LookOptions(shading, LookRoomScope.Room, Horizon: false)) { Room = west }), camera, west.WorldPos + middle) & 0xFFu;

        Assert.AreEqual(255u, Blue(LookShading.Textured));
        Assert.AreEqual(128.0, Blue(LookShading.Lit), 8.0);
        AssertNoValidationErrors(device);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(1000.0f, DisplayName = "A small horizon")]
    [DataRow(20000.0f, DisplayName = "A horizon that is larger than the view reaches")]
    public void TheHorizonIsDrawnWhole_HoweverLargeItIs(float size)
    {
        (Level level, Room west, _) = CreateTwoRooms();
        var horizon = new WadMoveable(new WadMoveableId(level.Settings.Engine.Wads.HorizonSlot!.Value));

        horizon.Bones.Add(new WadBone { Mesh = CreatePlate(size, CreateColor(0, 0, 255), height: -size) });

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        wad.Moveables.Add(horizon.Id, horizon);
        level.Settings.Wads.Add(InMemoryWad.Create(wad));

        // Straight down beside the rooms, where nothing hides the horizon.
        Vector3 middle = new(7.0f * Level.SectorSizeUnit, 0.0f, 3.0f * Level.SectorSizeUnit);
        LookCamera camera = LookCamera.Create(middle, 0.0f, 90.0f, 1000.0f, 50.0f);
        using var device = CreateDevice();
        LookPicture picture = new LevelLookRenderer(device).Render(new LookRequest(level, camera, 96, 64, new LookOptions(Rooms: LookRoomScope.Room)) { Room = west });

        Assert.AreEqual(0xFF0000FFu, PixelAt(picture, camera, middle));
        AssertNoValidationErrors(device);
    }

    // A level square of one color that faces up, above the floor.
    private static WadMesh CreatePlate(float half, ImageC color, float height = 100.0f)
    {
        var mesh = new WadMesh();
        var texture = new TextureArea { Texture = new WadTexture(color), TexCoord1 = Vector2.UnitX, TexCoord2 = Vector2.One, TexCoord3 = Vector2.UnitY, DoubleSided = true };

        mesh.VertexPositions.AddRange([new Vector3(-half, height, -half), new Vector3(-half, height, half), new Vector3(half, height, half), new Vector3(half, height, -half)]);
        mesh.Polys.Add(new WadPolygon { Shape = WadPolygonShape.Quad, Index0 = 0, Index1 = 1, Index2 = 2, Index3 = 3, Texture = texture });
        mesh.BoundingBox = mesh.CalculateBoundingBox();

        return mesh;
    }

    private static uint PixelAt(LookPicture picture, LookCamera camera, Vector3 world)
    {
        Vector4 clip = Vector4.Transform(new Vector4(world, 1.0f), camera.GetViewProjection(picture.Image.Width, picture.Image.Height));
        int x = (int)((clip.X / clip.W * 0.5f + 0.5f) * picture.Image.Width);
        int y = (int)((0.5f - clip.Y / clip.W * 0.5f) * picture.Image.Height);

        return BitConverter.ToUInt32(picture.Image.ToByteArray(), (y * picture.Image.Width + x) * 4);
    }

    // Two rooms of 6 by 6 sectors with 2 sectors between them: the west one has a red floor, the east one a green floor.
    private static (Level Level, Room West, Room East) CreateTwoRooms()
    {
        var level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        var west = new Room(level, 6, 6, Vector3.One, "West") { Position = new VectorInt3(0, 0, 0) };
        var east = new Room(level, 6, 6, Vector3.One, "East") { Position = new VectorInt3(8, 0, 0) };

        level.Rooms[0] = west;
        level.Rooms[1] = east;
        PaintFloor(west, ImageC.Red);
        PaintFloor(east, CreateColor(0, 255, 0));

        return (level, west, east);
    }

    private static void PaintFloor(Room room, ImageC color)
    {
        var texture = new TextureArea
        {
            Texture = new WadTexture(color),
            TexCoord1 = Vector2.UnitX,
            TexCoord2 = Vector2.One,
            TexCoord3 = Vector2.UnitY
        };

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
                room.Sectors[x, z].SetFaceTexture(SectorFace.Floor, texture);
        }

        room.BuildGeometry();
    }

    private static ImageC CreateColor(byte red, byte green, byte blue)
    {
        var image = ImageC.CreateNew(1, 1);

        image.SetPixel(0, 0, red, green, blue);

        return image;
    }
}
