using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombEditor.Rendering.DirectionMarks;
using TombEditor.SectorEditing;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.RenderingTestDevice;

namespace TombEditor.Tests.Rendering.DirectionMarks;

/// <summary>
/// The marks of doors, trapdoors and balls in the 3D view: when they are shown, when they are made again, and what is seen of them. With a folder in the variable TOMBEDITOR_RENDER_DIR the
/// pictures are written there.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class DirectionMarkRenderingTests
{
    private const string Vertices = "DirectionMarkVertices";
    private const string Colors = "DirectionMarkColors";
    private const int Click = Level.FullClickHeight;
    private const int Width = 1280;
    private const int Height = 960;

    // Slots of Tomb Engine, which has doors, trapdoors and both kinds of balls.
    private const uint Trapdoor = 375;
    private const uint FloorBall = 383;
    private const uint Boulder = 433;
    private const uint HingedDoor = 850;
    private const uint DoubleDoor = 851;
    private const uint LiftingDoor = 852;
    private const uint SlidingDoor = 853;

    private static readonly RectangleInt2 s_inside = new(1, 1, 7, 7);

    private static readonly (string Name, ColorScheme Scheme)[] s_schemes = [("default", ColorScheme.Default), ("gray", ColorScheme.Gray), ("pastel", ColorScheme.Pastel), ("dark", ColorScheme.Dark)];

    [TestMethod]
    public void OnlyTheGeometryModeOfTheViewShowsThem()
    {
        Level level = CreateLevel().Level;
        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());

        Assert.IsTrue(IsShown(CreateScene(level)));
        Assert.IsFalse(IsShown(CreateScene(level, isOn: false)), "The switch is off.");
        Assert.IsFalse(IsShown(CreateScene(level, preview: true)), "The view of a camera has no overlays.");
        Assert.IsFalse(IsShown(CreateScene(level, showMoveables: false)), "The objects are hidden.");

        foreach (EditorMode mode in Enum.GetValues<EditorMode>())
            Assert.AreEqual(mode is EditorMode.Geometry, IsShown(CreateScene(level, mode: mode)), mode.ToString());

        level.Rooms[0].Properties.Hidden = true;
        Assert.IsTrue(IsShown(CreateScene(level)));
        Assert.IsFalse(IsShown(CreateScene(level, hideHiddenRooms: true)), "The room is hidden.");

        bool IsShown(RenderScene scene)
        {
            device.Clear();
            renderer.Render(device, scene, [level.Rooms[0]]);
            return device.Drawn.Contains(Vertices);
        }
    }

    [TestMethod]
    public void TheyAreMadeAgainOnlyAfterAChange()
    {
        Level level = CreateLevel().Level;
        Room room = level.Rooms[0];
        MoveableInstance door = Find(room, HingedDoor);
        MoveableInstance ball = Find(room, FloorBall);
        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());

        byte[] first = Draw();
        Assert.AreNotEqual(0, first.Length);
        AssertUnchanged("Nothing changed.");

        // Each frame of a drag.
        for (int i = 0; i < 3; i++)
        {
            door.Position += new Vector3(64.0f, 0.0f, 0.0f);
            Assert.IsFalse(Draw().AsSpan().SequenceEqual(first), "The door moved.");
        }

        door.Position -= new Vector3(192.0f, 0.0f, 0.0f);
        Assert.IsTrue(Draw().AsSpan().SequenceEqual(first), "The door is back.");

        door.RotationY += 45.0f;
        Assert.AreNotEqual(0, Draw().Length, "The door turned.");
        door.RotationY -= 45.0f;
        door.Ocb = 1;
        Assert.AreNotEqual(0, Draw().Length, "The OCB raises the door.");
        door.Ocb = 0;
        door.WadObjectId = new WadMoveableId(SlidingDoor);
        Assert.AreNotEqual(0, Draw().Length, "Another door.");
        door.WadObjectId = new WadMoveableId(HingedDoor);
        Draw();

        room.RemoveObject(level, door);
        Assert.IsTrue(Draw() is { Length: > 0 } without && without.Length < first.Length, "The door is gone.");
        room.AddObject(level, door);
        Draw();

        // A ball that is turned stays where the floor leads it, but the marks are made to be sure.
        ball.RotationY += 90.0f;
        Draw();
        AssertUnchanged("The ball was turned one frame before.");

        byte[] Draw()
        {
            device.Clear();
            renderer.Render(device, CreateScene(level), [room]);
            return device.Written(Vertices).ToArray();
        }

        void AssertUnchanged(string message)
        {
            Assert.AreEqual(0, Draw().Length, message);
            Assert.IsTrue(device.Drawn.Contains(Vertices));
        }
    }

    [TestMethod]
    public void AChangeOfAFloorMovesTheArrowOfABallButNoHinge_AndUndoBringsTheArrowBack()
    {
        (Level level, RoomBuilder hall) = CreateLevel();
        Room side = level.Rooms[1];
        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());

        byte[] first = Draw(hall.Room);
        Assert.AreNotEqual(0, Draw(side).Length);

        TiltToACorner(hall, 2, 1);
        renderer.InvalidateSpace();
        Assert.IsTrue(Draw(hall.Room) is { Length: > 0 } changed && !changed.AsSpan().SequenceEqual(first));
        Assert.AreEqual(0, Draw(side).Length, "This room has only a door with a hinge.");

        TiltToACorner(hall, 1, 1);
        renderer.InvalidateSpace();
        Assert.IsTrue(Draw(hall.Room).AsSpan().SequenceEqual(first));

        byte[] Draw(Room room)
        {
            device.Clear();
            renderer.Render(device, CreateScene(level), [room]);
            return device.Written(Vertices).ToArray();
        }
    }

    [TestMethod]
    public void ABridgeThatComesMovesAndGoes_RenewsTheArrowOfTheBall()
    {
        const uint Bridge = 1340;

        // The ball falls into the lower room, which has the bridge.
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 9, 9, ceiling: 40 * Click);
        RoomBuilder lower = builder.AddRoom("Lower", 9, 9, new VectorInt3(0, -40 * Click, 0), ceiling: 40 * Click);
        Level level = builder.Level;
        Room side = lower.Room;
        level.Settings.Wads.Add(CreateWad([.. CreateDoors(), OpeningModel.CreateBall(FloorBall, 256.0f)]));
        hall.Portal(s_inside, PortalDirection.Floor, side);
        TiltToACorner(lower, 1, 1);
        hall.Add(CreateMoveable(FloorBall, 4, 4, 0.0f, 20 * Click));
        hall.Add(CreateMoveable(HingedDoor, 2, 6, 0.0f, 0.0f));
        lower.Add(CreateMoveable(HingedDoor, 2, 2, 0.0f, 0.0f));

        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());

        byte[] first = Draw(hall.Room);
        Draw(side);

        MoveableInstance bridge = CreateMoveable(Bridge, 4, 4, 0.0f, 18 * Click);
        side.AddObject(level, bridge);
        Assert.IsTrue(Change() is { Length: > 0 } with && with.Length < first.Length, "It came.");

        bridge.Position += new Vector3(2 * Level.SectorSizeUnit, 0.0f, 0.0f);
        Assert.IsTrue(Change().AsSpan().SequenceEqual(first), "It moved away.");
        bridge.Position -= new Vector3(2 * Level.SectorSizeUnit, 0.0f, 0.0f);
        Assert.IsTrue(Change().Length < first.Length, "It is back.");

        bridge.WadObjectId = new WadMoveableId(HingedDoor);
        Assert.IsTrue(Change().AsSpan().SequenceEqual(first), "It is no bridge any more.");
        bridge.WadObjectId = new WadMoveableId(Bridge);
        Assert.IsTrue(Change().Length < first.Length, "It is one again.");

        side.RemoveObject(level, bridge);
        Assert.IsTrue(Change().AsSpan().SequenceEqual(first), "It is gone.");

        renderer.InvalidateMoveable(Find(hall.Room, HingedDoor));
        Assert.AreEqual(0, Draw(hall.Room).Length, "A door changes nothing for a ball.");
        renderer.InvalidateMoveable(bridge);
        Assert.AreEqual(0, Draw(side).Length, "This room has no ball.");

        byte[] Change()
        {
            renderer.InvalidateMoveable(bridge);
            return Draw(hall.Room);
        }

        byte[] Draw(Room room)
        {
            device.Clear();
            renderer.Render(device, CreateScene(level), [room]);
            return device.Written(Vertices).ToArray();
        }
    }

    // The arrow stands in front of a leaf where there is space, and lies on it where there is none.
    [TestMethod]
    [DataRow(LiftingDoor, 0)]
    [DataRow(HingedDoor, 1)]
    [DataRow(SlidingDoor, 0)]
    public void AChangeOfTheSpaceMovesTheArrowOfADoor_AndUndoBringsItBack(uint slot, int ocb)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Room", 9, 9, ceiling: 20 * Click);
        RoomBuilder above = builder.AddRoom("Above", 9, 9, new VectorInt3(0, 20 * Click, 0), ceiling: 20 * Click);
        RoomBuilder beside = builder.AddRoom("Beside", 9, 9, new VectorInt3(7, 0, 0), ceiling: 20 * Click);
        builder.Level.Settings.Wads.Add(CreateWad(CreateDoors()));

        MoveableInstance door = room.Add(CreateMoveable(slot, 4, 4, 0.0f, 0.0f));
        door.Ocb = (short)ocb;

        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());
        byte[] free = Draw();

        AssertMoved(() => room.Ceiling(s_inside, 4 * Click), () => room.Ceiling(s_inside, 20 * Click), slot != SlidingDoor, "ceiling");
        AssertMoved(() => room.Walls(new RectangleInt2(5, 1, 5, 7)), () => OpenWalls(room, new RectangleInt2(5, 1, 5, 7)), slot == SlidingDoor, "wall");
        AssertMoved(() => room.Floor(new RectangleInt2(5, 1, 5, 7), 8 * Click), () => room.Floor(new RectangleInt2(5, 1, 5, 7), 0), slot == SlidingDoor, "floor");

        // The place is in another room, behind a portal that comes, is closed, and goes.
        door.Position = slot == SlidingDoor ? new Vector3(7.5f * Level.SectorSizeUnit, 0.0f, 4.5f * Level.SectorSizeUnit) : new Vector3(4.5f * Level.SectorSizeUnit, 16 * Click, 4.5f * Level.SectorSizeUnit);
        byte[] closed = Draw();
        PortalInstance portal = slot == SlidingDoor
            ? room.Portal(new RectangleInt2(8, 1, 8, 7), PortalDirection.WallPositiveX, beside.Room)
            : room.Portal(s_inside, PortalDirection.Ceiling, above.Room);

        renderer.InvalidateSpace();
        byte[] open = Draw();
        Assert.IsTrue(open.Length > 0 && !open.AsSpan().SequenceEqual(closed), "The portal came.");

        RoomBuilder next = slot == SlidingDoor ? beside : above;
        next.Walls(slot == SlidingDoor ? new RectangleInt2(1, 1, 1, 7) : s_inside);
        renderer.InvalidateSpace();
        Assert.IsTrue(Draw().AsSpan().SequenceEqual(closed), "A wall in the room behind the portal.");

        OpenWalls(next, slot == SlidingDoor ? new RectangleInt2(1, 1, 1, 7) : s_inside);
        renderer.InvalidateSpace();
        Assert.IsTrue(Draw().AsSpan().SequenceEqual(open), "The wall is gone.");

        room.Room.RemoveObject(builder.Level, portal);
        renderer.InvalidateSpace();
        Assert.IsTrue(Draw().AsSpan().SequenceEqual(closed), "The portal is gone.");

        void AssertMoved(Action change, Action undo, bool isMoved, string message)
        {
            change();
            renderer.InvalidateSpace();
            byte[] changed = Draw();
            Assert.AreEqual(isMoved, changed.Length > 0 && !changed.AsSpan().SequenceEqual(free), message);

            undo();
            renderer.InvalidateSpace();
            byte[] undone = Draw();
            Assert.IsTrue(isMoved ? undone.AsSpan().SequenceEqual(free) : undone.Length == 0, "undo of the " + message);
        }

        byte[] Draw()
        {
            device.Clear();
            renderer.Render(device, CreateScene(builder.Level), [room.Room]);
            return device.Written(Vertices).ToArray();
        }

        static void OpenWalls(RoomBuilder walled, RectangleInt2 area)
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                    walled.Room.Sectors[x, z].Type = SectorType.Floor;
            }
        }
    }

    [TestMethod]
    public void AnEditThatLeavesTheSpaceOfADoorOpen_MakesNoMarkAgain()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Doors", 12, 12, ceiling: 20 * Click);
        builder.Level.Settings.Wads.Add(CreateWad(CreateDoors()));

        for (int i = 0; i < 1000; i++)
            room.Add(CreateMoveable(LiftingDoor, 1 + (i % 10), 1 + (i / 100), 0.0f, i % 7));

        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());
        Assert.AreNotEqual(0, Draw());

        for (int height = 0; height < 4; height++)
        {
            room.Floor(new RectangleInt2(2, 2, 9, 9), -height * Click);
            renderer.InvalidateSpace();
            Assert.AreEqual(0, Draw());
            Assert.IsTrue(device.Drawn.Contains(Vertices));
        }

        int Draw()
        {
            device.Clear();
            renderer.Render(device, CreateScene(builder.Level), [room.Room]);
            return device.Written(Vertices).Length;
        }
    }

    [TestMethod]
    public void AnotherWadAndAnotherEngineGiveOtherMarks()
    {
        Level level = CreateLevel().Level;
        Room side = level.Rooms[1];
        var geometry = new WadSceneGeometry();
        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, geometry);

        int before = Draw();
        Assert.AreNotEqual(0, before);

        // The same slot opens another way in the new wad.
        level.Settings.Wads.Clear();
        level.Settings.Wads.Add(CreateWad(OpeningModel.CreateDouble(HingedDoor)));
        geometry.Clear();
        renderer.Forget();
        Assert.IsTrue(Draw() is > 0 and var other && other != before);

        level.Settings.GameVersion = TRVersion.Game.TR1;
        Draw();
        Assert.IsFalse(device.Drawn.Contains(Vertices), "The slot is another object there.");

        int Draw()
        {
            device.Clear();
            renderer.Render(device, CreateScene(level), [side]);
            return device.Written(Vertices).Length;
        }
    }

    [TestMethod]
    public void AFrameWithoutAChangeTakesAsFewBytes_HoweverManyDoorsThereAre()
    {
        long few = Measure(1);
        long many = Measure(1000);

        Assert.IsTrue(many <= few + 100, $"1000 doors take {many} bytes and one takes {few}.");

        static long Measure(int doors)
        {
            var builder = new LevelBuilder(TRVersion.Game.TombEngine);
            Room room = builder.AddRoom("Doors", 12, 12).Room;
            builder.Level.Settings.Wads.Add(CreateWad(OpeningModel.CreateHinged(HingedDoor)));

            for (int i = 0; i < doors; i++)
                room.AddObject(builder.Level, new MoveableInstance { WadObjectId = new WadMoveableId(HingedDoor), Position = new Vector3(2000 + i, 0, 2000) });

            using var device = new RecordingDevice();
            using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());
            RenderScene scene = CreateScene(builder.Level);
            Room[] rooms = [room];
            long least = long.MaxValue;

            for (int i = 0; i < 20; i++)
            {
                long start = GC.GetAllocatedBytesForCurrentThread();
                renderer.Render(device, scene, rooms);
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - start);
            }

            return least;
        }
    }

    // The mark lies on floors and doors and beside other overlays, so its color is another one than theirs.
    [TestMethod]
    public void TheColorOfEachSchemeStandsOut()
    {
        foreach ((string name, ColorScheme scheme) in s_schemes)
        {
            Vector4 color = scheme.ColorDirectionMark;

            (string, Vector4)[] others =
            [
                ("floor", scheme.ColorFloor), ("wall", scheme.ColorWall), ("lower wall", scheme.ColorWallLower), ("upper wall", scheme.ColorWallUpper), ("trigger", scheme.ColorTrigger),
                ("selection", scheme.ColorSelection), ("box", scheme.ColorBox), ("death", scheme.ColorDeath), ("slide direction", scheme.ColorSlideDirection), ("water", scheme.ColorPortalEffect),
                ("monkey", scheme.ColorMonkey), ("red arrow", new Vector4(1, 0, 0, 1)), ("green arrow", new Vector4(0, 1, 0, 1)), ("blue arrow", new Vector4(0, 0, 1, 1))
            ];

            foreach ((string other, Vector4 value) in others)
                Assert.IsTrue(Vector3.Distance(Rgb(color), Rgb(value)) > 0.12f, $"{name}: {other} is {Vector3.Distance(Rgb(color), Rgb(value))} away.");

            Assert.IsTrue(Rgb(color).GetLuma() - Rgb(scheme.ColorFloor).GetLuma() > 0.2f, $"{name}: the mark is brighter than the floor.");
        }

        static Vector3 Rgb(Vector4 color)
            => new(color.X, color.Y, color.Z);
    }

    [TestMethod]
    public void ThePickedColorIsDrawn()
    {
        Level level = CreateLevel().Level;
        using var device = new RecordingDevice();
        using var renderer = new DirectionMarkRenderer(device, new WadSceneGeometry());

        renderer.Render(device, CreateScene(level), [level.Rooms[0]]);
        byte[] before = device.Written(Colors).ToArray();

        device.Clear();
        renderer.Render(device, CreateScene(level, scheme: new ColorScheme { ColorDirectionMark = new Vector4(0.1f, 0.2f, 1.0f, 1.0f) }), [level.Rooms[0]]);
        Assert.IsFalse(device.Written(Colors).SequenceEqual(before));
        Assert.IsTrue(device.Written(Vertices).IsEmpty, "Another color keeps the marks.");
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    [DataRow(1.2f, 6.0f)]
    [DataRow(0.35f, 9.0f)]
    [DataRow(0.2f, 9.0f)]
    public void AnArrowIsSeenOnItsFloor_ButNotThroughAWall(float elevation, float distance)
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Slope", 12, 12, ceiling: 12 * Click);
        builder.Level.Settings.Wads.Add(CreateWad(OpeningModel.CreateBall(Boulder, 256.0f)));
        room.FloorSlope(new RectangleInt2(1, 1, 10, 10), Direction.PositiveX, -Click / 2, 5 * Click);
        room.Add(CreateMoveable(Boulder, 5, 5, 90.0f, HeightAt(5.5f)));
        Level level = builder.Build();
        BuildGeometry(level);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, Width, Height, antialias: false);

        var camera = new ArcBallCamera(room.Room.WorldPos + new Vector3(6.1f * Level.SectorSizeUnit, HeightAt(6.1f), 5.5f * Level.SectorSizeUnit), elevation, 0.0f, -1.57f, 1.57f, distance * Level.SectorSizeUnit, 10, 100000, 0.7f);
        Vector4 color = ColorScheme.Default.ColorDirectionMark;

        // Along the head of the arrow, on two sectors.
        Vector3[] places = [.. Enumerable.Range(0, 12).Select(static i => 5.5f + ((800.0f - 140.0f + (i * 3.0f)) / Level.SectorSizeUnit)).Select(x => room.Room.WorldPos + new Vector3(x * Level.SectorSizeUnit, HeightAt(x), 5.5f * Level.SectorSizeUnit))];

        byte[] open = Draw();
        Assert.IsTrue(places.All(place => IsColor(open, place)), "On the floor.");

        // A wall on the side of the camera.
        foreach (int z in new[] { 3, 4, 7, 8 })
        {
            room.Walls(new RectangleInt2(2, z, 9, z));
            renderer.InvalidateRoom(room.Room);
        }

        BuildGeometry(level);
        renderer.InvalidateAllRooms();
        byte[] hidden = Draw();

        if (elevation < 0.5f)
            Assert.IsFalse(places.Any(place => IsColor(hidden, place)), "Behind a wall.");

        AssertNoValidationErrors(device);

        bool IsColor(byte[] pixels, Vector3 place)
        {
            var seen = Vector4.Transform(new Vector4(place, 1.0f), camera.GetViewProjectionMatrix(Width, Height));
            int column = (int)((seen.X / seen.W + 1.0f) / 2.0f * Width);
            int row = (int)((1.0f - seen.Y / seen.W) / 2.0f * Height);
            Span<byte> pixel = pixels.AsSpan(((row * Width) + column) * 4, 4);

            return Vector3.Distance(new Vector3(pixel[2], pixel[1], pixel[0]) / 255.0f, new Vector3(color.X, color.Y, color.Z)) < 0.02f;
        }

        byte[] Draw()
            => DrawPicture(renderer, surface, CreateScene(level, camera: camera), level, string.Empty);

        static float HeightAt(float x)
            => (11.0f - x) * Click / 2.0f;
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void AChangeOfAFloorAndItsUndoReachTheArrowOfTheView()
    {
        (Level level, RoomBuilder hall) = CreateLevel();
        BuildGeometry(level);

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, Width, Height, antialias: false);

        byte[] first = Draw();
        TiltToACorner(hall, 2, 1);
        byte[] changed = Refresh();
        TiltToACorner(hall, 1, 1);

        Assert.IsFalse(changed.AsSpan().SequenceEqual(first));
        Assert.IsTrue(Refresh().AsSpan().SequenceEqual(first));
        AssertNoValidationErrors(device);

        byte[] Refresh()
        {
            BuildGeometry(level);
            renderer.InvalidateRoom(hall.Room);
            return Draw();
        }

        byte[] Draw()
            => DrawPicture(renderer, surface, CreateScene(level), level, string.Empty);
    }

    [TestMethod]
    [TestCategory("LevelRendering")]
#if !WINDOWS
    [TestCategory("Vulkan")]
#endif
    public void TheMarksOfEveryKindInEveryScheme()
    {
        Level gallery = CreateGallery();
        Level corner = CreateCorner();

        using var device = CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, Width, Height, antialias: true);

        foreach ((Level shown, string kind, ArcBallCamera camera) in new[]
        {
            (gallery, "doors", LookAt(gallery, new Vector3(5.5f, 0.6f, 5.0f), 0.75f, 0.0f, 9.5f)),
            (gallery, "slope", LookAt(gallery, new Vector3(8.0f, 0.5f, 2.5f), 0.45f, 0.3f, 5.0f)),
            (corner, "corner", LookAt(corner, new Vector3(3.7f, 1.3f, 3.7f), 0.7f, 4.5f, 6.0f))
        })
        {
            BuildGeometry(shown);

            foreach ((string name, ColorScheme scheme) in s_schemes)
            {
                renderer.InvalidateAllRooms();
                byte[] without = DrawPicture(renderer, surface, CreateScene(shown, camera: camera, scheme: scheme, isOn: false), shown, string.Empty);
                byte[] with = DrawPicture(renderer, surface, CreateScene(shown, camera: camera, scheme: scheme), shown, $"directions-{kind}-{name}");

                Assert.IsFalse(with.AsSpan().SequenceEqual(without), kind + ", " + name);
            }
        }

        // The arrows of the gizmo on the hinged door.
        MoveableInstance door = Find(gallery.Rooms[0], HingedDoor);
        var gizmo = new DoorGizmo(door.WorldPosition);
        ArcBallCamera view = LookAt(gallery, new Vector3(5.5f, 0.6f, 5.0f), 0.75f, 0.0f, 9.5f);

        foreach ((string name, ColorScheme scheme) in s_schemes)
        {
            renderer.InvalidateAllRooms();
            _ = DrawPicture(renderer, surface, CreateScene(gallery, camera: view, scheme: scheme, gizmo: gizmo.GetPublicState(), selected: door), gallery, $"directions-gizmo-{name}");
        }

        AssertNoValidationErrors(device);
    }

    private static byte[] DrawPicture(LevelRenderer renderer, OffscreenSurface surface, RenderScene scene, Level level, string name)
    {
        Room[] rooms = [.. level.ExistingRooms];
        Vector4 background = scene.ColoringInfo.SectorColorScheme.Color3DBackground;
        byte[] pixels = surface.Draw(background, commands => renderer.RenderFrame(commands, scene, rooms));

        if (name.Length > 0 && Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            ImageC.FromByteArray(pixels, Width, Height).SaveToFile(Path.Combine(folder, name + ".png"));
        }

        return pixels;
    }

    private static ArcBallCamera LookAt(Level level, Vector3 sectors, float elevation, float turn, float distance)
        => new(level.Rooms[0].WorldPos + (sectors * Level.SectorSizeUnit), elevation, MathF.PI + turn, -1.57f, 1.57f, distance * Level.SectorSizeUnit, 10, 100000, 0.75f);

    private static RenderScene CreateScene(Level level, bool isOn = true, bool preview = false, bool showMoveables = true, EditorMode mode = EditorMode.Geometry, bool hideHiddenRooms = false,
        ArcBallCamera? camera = null, ColorScheme? scheme = null, BaseGizmo.PublicState? gizmo = null, ObjectInstance? selected = null)
    {
        camera ??= LookAt(level, new Vector3(4.0f, 1.0f, 4.0f), 0.8f, 0.0f, 9.0f);

        return new RenderScene(level, camera, new System.Drawing.Size(Width, Height), camera.GetViewProjectionMatrix(Width, Height), level.Rooms[0], SectorRegion.Empty, SectorSelection.None.Bounds,
            ArrowType.EntireFace, new SectorColoringInfo(scheme ?? ColorScheme.Default), false, false, false, hideHiddenRooms, showMoveables, false, false, false, false, false, false, mode, 1.5f / 1024.0f,
            gizmoState: gizmo, highlighted: selected is null ? null : HighlightedObjects.Create(selected), cameraPreview: preview, showDirectionMarks: isOn);
    }

    // A hall that tilts to a corner, with a ball, a boulder and a door, and a room beside it that has only a door.
    private static (Level Level, RoomBuilder Hall) CreateLevel()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder hall = builder.AddRoom("Hall", 9, 9, ceiling: 40 * Click);
        RoomBuilder side = builder.AddRoom("Side", 6, 6, new VectorInt3(12, 0, 0));

        builder.Level.Settings.Wads.Add(CreateWad([.. CreateDoors(), OpeningModel.CreateBall(Boulder, 256.0f), OpeningModel.CreateBall(FloorBall, 256.0f)]));
        TiltToACorner(hall, 1, 1);

        hall.Add(CreateMoveable(FloorBall, 4, 4, 0.0f, 20 * Click));
        hall.Add(CreateMoveable(Boulder, 6, 3, 270.0f, HeightAt(6.5f, 3.5f, 1, 1)));
        hall.Add(CreateMoveable(HingedDoor, 2, 6, 0.0f, HeightAt(2.5f, 6.5f, 1, 1)));
        side.Add(CreateMoveable(HingedDoor, 2, 2, 0.0f, 0.0f));

        return (builder.Build(), hall);
    }

    // All doors beside each other on a level floor, a trapdoor over a pit, and a boulder that rolls down a slope of two parts.
    private static Level CreateGallery()
    {
        var builder = new LevelBuilder(TRVersion.Game.TombEngine);
        RoomBuilder room = builder.AddRoom("Gallery", 12, 10, ceiling: 12 * Click);
        builder.Level.Settings.Wads.Add(CreateWad([.. CreateDoors(), OpeningModel.CreateBall(Boulder, 256.0f)]));

        room.Floor(new RectangleInt2(2, 3, 2, 3), -8 * Click).FloorSlope(new RectangleInt2(7, 1, 7, 3), Direction.PositiveX, Click).FloorSlope(new RectangleInt2(8, 1, 10, 3), Direction.PositiveX, 2 * Click, Click);
        room.Add(CreateMoveable(HingedDoor, 2, 6, 0.0f, 0.0f));
        room.Add(CreateMoveable(DoubleDoor, 4, 6, 0.0f, 0.0f));
        room.Add(CreateMoveable(LiftingDoor, 6, 6, 0.0f, 0.0f));
        room.Add(CreateMoveable(SlidingDoor, 8, 6, 0.0f, 0.0f));
        room.Add(CreateMoveable(Trapdoor, 2, 3, 0.0f, 0.0f));
        room.Add(CreateMoveable(Boulder, 5, 3, 55.0f, 0.0f));
        room.Add(CreateMoveable(Boulder, 8, 2, 270.0f, 2 * Click));

        return builder.Build();
    }

    // The rolling ball of TR4 on a floor that tilts to a corner.
    private static Level CreateCorner()
    {
        const uint Ball = 130;

        var builder = new LevelBuilder(TRVersion.Game.TR4);
        RoomBuilder room = builder.AddRoom("Corner", 9, 9, ceiling: 40 * Click);
        builder.Level.Settings.Wads.Add(CreateWad(OpeningModel.CreateBall(Ball, 256.0f)));
        TiltToACorner(room, 1, 1);
        room.Add(CreateMoveable(Ball, 4, 4, 0.0f, HeightAt(4.5f, 4.5f, 1, 1)));

        return builder.Build();
    }

    private static WadMoveable[] CreateDoors() =>
    [
        OpeningModel.CreateHinged(HingedDoor), OpeningModel.CreateDouble(DoubleDoor), OpeningModel.CreateSliding(LiftingDoor, new Vector3(0, 1024, 0)),
        OpeningModel.CreateSliding(SlidingDoor, new Vector3(1024, 0, 0)), OpeningModel.CreateTrapdoor(Trapdoor)
    ];

    private static ReferencedWad CreateWad(params WadMoveable[] models)
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };

        foreach (WadMoveable model in models)
            wad.Moveables.Add(model.Id, model);

        return InMemoryWad.Create(wad);
    }

    private static MoveableInstance CreateMoveable(uint slot, int x, int z, float turn, float height)
        => new() { WadObjectId = new WadMoveableId(slot), Position = new Vector3((x + 0.5f) * Level.SectorSizeUnit, height, (z + 0.5f) * Level.SectorSizeUnit), RotationY = turn };

    private static MoveableInstance Find(Room room, uint slot)
        => room.Objects.OfType<MoveableInstance>().First(moveable => moveable.WadObjectId.TypeId == slot);

    // The floor falls toward the corner of the lower X and Z.
    private static void TiltToACorner(RoomBuilder room, int riseX, int riseZ)
    {
        for (int x = 1; x < room.Room.NumXSectors - 1; x++)
        {
            for (int z = 1; z < room.Room.NumZSectors - 1; z++)
                room.FloorCorners(x, z, Corner(x, z + 1), Corner(x + 1, z + 1), Corner(x + 1, z), Corner(x, z));
        }

        int Corner(int x, int z)
            => (int)HeightAt(x, z, riseX, riseZ);
    }

    private static float HeightAt(float x, float z, int riseX, int riseZ)
        => (((x - 1.0f) * riseX) + ((z - 1.0f) * riseZ)) * Click;

    private static void BuildGeometry(Level level)
    {
        foreach (Room room in level.ExistingRooms)
            room.BuildGeometry();
    }

    private sealed class DoorGizmo(Vector3 place) : BaseGizmo
    {
        protected override Vector3 Position => place;
        protected override Vector3 Scale => Vector3.One;
        protected override float RotationX => 0.0f;
        protected override float RotationY => 0.0f;
        protected override float RotationZ => 0.0f;
        protected override float Size => 1536.0f;
        protected override float CenterCubeSize => 128.0f;
        protected override float TranslationConeSize => 220.0f;
        protected override float ScaleCubeSize => 128.0f;
        protected override float LineThickness => 45.0f;
        protected override GizmoOrientation Orientation => GizmoOrientation.Normal;
        protected override bool SupportTranslateX => true;
        protected override bool SupportTranslateY => true;
        protected override bool SupportTranslateZ => true;
        protected override bool SupportScale => false;
        protected override bool SupportRotationX => false;
        protected override bool SupportRotationY => true;
        protected override bool SupportRotationZ => false;

        protected override void GizmoMove(Vector3 newPos) { }
        protected override void GizmoMoveDelta(Vector3 delta) { }
        protected override void GizmoRotateX(float newAngle) { }
        protected override void GizmoRotateY(float newAngle) { }
        protected override void GizmoRotateZ(float newAngle) { }
        protected override void GizmoScaleX(float newScale) { }
        protected override void GizmoScaleY(float newScale) { }
        protected override void GizmoScaleZ(float newScale) { }
    }
}
