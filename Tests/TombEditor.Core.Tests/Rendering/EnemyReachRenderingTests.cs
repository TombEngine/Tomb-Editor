using System.Numerics;
using TestSupport;
using TombEditor.Pathfinding;
using TombEditor.Rendering;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.Pathfinding.Preview;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering;

/// <summary>
/// The tint on the floor that the selected enemy can get to: when its triangles go to the graphics card, which rooms show it, and what is seen of it on the floor. With a folder in the variable
/// TOMBEDITOR_RENDER_DIR the pictures are written there.
/// </summary>
[TestClass]
public sealed class EnemyReachRenderingTests
{
    private const string Vertices = "EnemyReachVertices";
    private const string Colors = "EnemyReachColors";
    private const int Click = Level.FullClickHeight;
    private const int Size = 512;

    private static readonly EnemyLimits s_walker = new() { Habitat = EnemyHabitat.Land, Zone = EnemyZone.Basic, StepUp = Click, Drop = Click };

    [TestMethod]
    public void TheTrianglesAreFilledOnlyForANewFloor()
    {
        (Level level, EnemyReachPicture picture) = CreateLevel();
        using var device = new RecordingDevice();
        using var renderer = new EnemyReachRenderer(device);
        Room[] rooms = [.. level.ExistingRooms];

        renderer.Render(device, CreateScene(level, picture), rooms);
        byte[] triangles = device.Written(Vertices).ToArray();
        byte[] colors = device.Written(Colors).ToArray();
        int draws = CountDraws(device);
        Assert.AreEqual(picture.Floor.Vertices.Length * 12, triangles.Length);

        // The hall has a sector with the Box flag, so it shows all four parts; the other room has a ground and a line.
        Assert.AreEqual(6, draws);

        // An outdated picture and other colors draw the same triangles.
        device.Clear();
        renderer.Render(device, CreateScene(level, picture with { IsOutdated = true }), rooms);
        Assert.IsTrue(device.Written(Vertices).IsEmpty);
        Assert.IsFalse(device.Written(Colors).SequenceEqual(colors));
        Assert.AreEqual(draws, CountDraws(device));

        device.Clear();
        renderer.Render(device, CreateScene(level, picture with { Floor = picture.Floor with { } }), rooms);
        Assert.IsTrue(device.Written(Vertices).SequenceEqual(triangles));

        device.Clear();
        renderer.Render(device, CreateScene(level, EnemyReachPicture.Off), rooms);
        Assert.AreEqual(0, CountDraws(device));
    }

    [TestMethod]
    public void OnlyRoomsThatAreDrawnWhereTheyWereShowIt()
    {
        (Level level, EnemyReachPicture picture) = CreateLevel();
        using var device = new RecordingDevice();
        using var renderer = new EnemyReachRenderer(device);
        Room hall = level.Rooms[0];
        Room side = level.Rooms[1];

        Assert.AreEqual(2, CountDrawsOf([side]));
        Assert.AreEqual(0, CountDrawsOf([side], cameraPreview: true));

        side.Properties.Hidden = true;
        Assert.AreEqual(2, CountDrawsOf([side]));
        Assert.AreEqual(0, CountDrawsOf([side], hideHiddenRooms: true));

        hall.Position += new VectorInt3(1, 0, 0);
        Assert.AreEqual(2, CountDrawsOf([hall, side]));

        int CountDrawsOf(Room[] rooms, bool hideHiddenRooms = false, bool cameraPreview = false)
        {
            device.Clear();
            renderer.Render(device, CreateScene(level, picture, hideHiddenRooms: hideHiddenRooms, cameraPreview: cameraPreview), rooms);
            return CountDraws(device);
        }
    }

    [TestMethod]
    public void EveryColorSchemeTellsThePartsApart()
    {
        foreach (ColorScheme scheme in new[] { ColorScheme.Default, ColorScheme.Gray, ColorScheme.Pastel, ColorScheme.Dark })
        {
            float ground = Luma(scheme.ColorEnemyReach);
            float box = Luma(scheme.ColorEnemyReachBox);

            Assert.IsTrue(MathF.Abs(ground - box) > 0.1f, "The two colors differ in brightness, not only in hue.");
            Assert.IsTrue(MathF.Abs(ground - Luma(scheme.ColorFloor)) > 0.1f, "The line stands out on the floor.");
            Assert.AreEqual(4, EnemyReachRenderer.GetColors(scheme, isOutdated: false).Distinct().Count());
        }

        static float Luma(Vector4 color)
            => new Vector3(color.X, color.Y, color.Z).GetLuma();
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(EditorMode.Geometry)]
    [DataRow(EditorMode.FaceEdit)]
    [DataRow(EditorMode.Lighting)]
    public void TheTintLiesOnTheWholeFloorThatIsReachedAndNowhereElse(EditorMode mode)
    {
        (Level level, EnemyReachPicture picture) = CreateLevel();
        Room hall = level.Rooms[0];

        // Straight from above.
        AssertTint(level, picture, mode, new ArcBallCamera(MiddleOf(hall), 1.5f, 0.0f, -1.57f, 1.57f, 14 * Level.SectorSizeUnit, 10, 100000, 0.9f));
    }

    // Low over the floor from far away, two surfaces in one plane fight for the pixels.
    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(0.05f)]
    [DataRow(0.6f)]
    public void TheTintDoesNotFlickerInTheDistance(float elevation)
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10);
        hall.FloorSlope(new RectangleInt2(1, 5, 8, 6), TombLib.LevelData.SectorEnums.Direction.PositiveZ, Click / 2).Floor(new RectangleInt2(1, 7, 8, 8), Click);
        Level level = builder.Build();

        AssertTint(level, CreatePicture(level), EditorMode.FaceEdit, new ArcBallCamera(MiddleOf(hall.Room), elevation, MathF.PI, -1.57f, 1.57f, 80 * Level.SectorSizeUnit, 10, 100000, 0.12f));
    }

    // Asks a few points of each floor of the first room whether the picture changes them.
    private static void AssertTint(Level level, EnemyReachPicture picture, EditorMode mode, ArcBallCamera camera)
    {
        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, Size, Size, antialias: false);

        Room room = level.Rooms[0];
        byte[] without = Draw(null);
        byte[] with = Draw(picture);

        for (int x = 1; x < room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.NumZSectors - 1; z++)
            {
                bool isReached = picture.Floor.Rooms[0].Tiles.Any(tile => tile.Sector == new VectorInt2(x, z));

                foreach (Vector2 place in new Vector2[] { new(0.3f, 0.4f), new(0.6f, 0.7f), new(0.7f, 0.3f), new(0.5f, 0.55f) })
                {
                    float height = room.Sectors[x, z].Floor.XnZn + place.Y * (room.Sectors[x, z].Floor.XnZp - room.Sectors[x, z].Floor.XnZn);
                    Vector3 point = room.WorldPos + new Vector3((x + place.X) * Level.SectorSizeUnit, height, (z + place.Y) * Level.SectorSizeUnit);
                    var seen = Vector4.Transform(new Vector4(point, 1.0f), camera.GetViewProjectionMatrix(Size, Size));
                    int column = (int)((seen.X / seen.W + 1.0f) / 2.0f * Size);
                    int row = (int)((1.0f - seen.Y / seen.W) / 2.0f * Size);
                    int offset = (row * Size + column) * 4;

                    Assert.AreEqual(isReached, !with.AsSpan(offset, 4).SequenceEqual(without.AsSpan(offset, 4)), $"{mode}, sector {x}, {z} at {place}");
                }
            }
        }

        AssertNoValidationErrors(device);

        byte[] Draw(EnemyReachPicture? shown)
        {
            Room[] rooms = [.. level.ExistingRooms];
            RenderScene scene = CreateScene(level, shown, mode, camera);
            byte[] pixels = surface.Draw(new Vector4(0.2f, 0.2f, 0.25f, 1.0f), commands => renderer.RenderFrame(commands, scene, rooms));

            Save(pixels, Size, Size, $"reach-{mode}-{camera.RotationX}-{(shown is null ? "off" : "on")}");
            return pixels;
        }
    }

    private static Vector3 MiddleOf(Room room)
        => room.WorldPos + new Vector3(room.NumXSectors, 0.0f, room.NumZSectors) * Level.HalfSectorSizeUnit;

    private static int CountDraws(RecordingDevice device)
        => device.Drawn.Count(static name => name == Vertices);

    private static void Save(byte[] pixels, int width, int height, string name)
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR") is not { Length: > 0 } folder)
            return;

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(pixels, width, height).SaveToFile(Path.Combine(folder, name + ".png"));
    }

    private static RenderScene CreateScene(Level level, EnemyReachPicture? picture, EditorMode mode = EditorMode.Geometry, ArcBallCamera? camera = null, bool hideHiddenRooms = false, bool cameraPreview = false)
    {
        camera ??= new ArcBallCamera(Vector3.Zero, 1.0f, 0.0f, -1.57f, 1.57f, 4096, 10, 100000, 1);

        return new RenderScene(level, camera, new System.Drawing.Size(Size, Size), camera.GetViewProjectionMatrix(Size, Size), level.Rooms[0], SectorRegion.Empty, SectorSelection.None.Bounds,
            ArrowType.EntireFace, new SectorColoringInfo(ColorScheme.Default), false, false, false, hideHiddenRooms, false, false, false, false, false, false, false, mode, 1.5f / 1024.0f,
            cameraPreview: cameraPreview, enemyReach: picture);
    }

    // A hall with a wall that has a gap with the Box flag, a high step at its end, and a room beside it.
    private static (Level Level, EnemyReachPicture Picture) CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder hall = builder.AddRoom("Hall", 10, 10, ceiling: 6 * Click);
        RoomBuilder side = builder.AddRoom("Side", 6, 6, new VectorInt3(0, 0, 8));

        hall.Floor(new RectangleInt2(3, 1, 3, 8), 4 * Click).Floor(new RectangleInt2(3, 4, 3, 4), 0).Flags(new RectangleInt2(3, 4, 3, 4), SectorFlags.Box);
        hall.Floor(new RectangleInt2(7, 1, 7, 8), 4 * Click);
        hall.Portal(new RectangleInt2(1, 9, 4, 9), PortalDirection.WallPositiveZ, side.Room);

        Level level = builder.Build();
        return (level, CreatePicture(level));
    }

    // Where a walker in the corner of the first room gets to.
    private static EnemyReachPicture CreatePicture(Level level)
    {
        foreach (Room room in level.ExistingRooms)
            room.BuildGeometry();

        PathfindingPreview preview = PathfindingPreview.Build(level);
        EnemyReachArea area = EnemyReach.FindAll(preview, s_walker, flipped: false, new EnemyPlace(level.Rooms[0], 1, 1));

        return new EnemyReachPicture { State = EnemyReachState.Shown, Floor = EnemyReachFloorBuilder.Build(preview, area, flipped: false) };
    }
}
