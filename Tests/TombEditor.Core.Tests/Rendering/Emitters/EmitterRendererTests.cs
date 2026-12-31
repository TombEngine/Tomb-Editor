using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Rendering;
using TombEditor.Rendering.Emitters;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorStructs;
using TombLib.Wad;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>The flames of the emitters in the level renderer.</summary>
[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class EmitterRendererTests
{
    private static readonly TimeSpan s_time = TimeSpan.FromSeconds(20.0);
    private static readonly TimeSpan s_tick = TimeSpan.FromMilliseconds(33.4);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AFlameBurnsAndStandsStillWithoutATime(TRVersion.Game game)
    {
        using EmitterView view = CreateView(game);

        byte[] without = view.DrawRooms();
        byte[] withModel = view.Draw(false);
        byte[] still = view.Draw(true);

        Assert.IsNull(view.Renderer.NextAnimationChange);
        AssertSame(still, view.Draw(true));

        byte[] moving = view.Draw(true, s_time);

        Assert.AreEqual((s_time + s_tick).TotalSeconds, view.Renderer.NextAnimationChange!.Value.TotalSeconds, 0.001);
        AssertSame(moving, view.Draw(true, s_time));
        AssertDiffers(moving, view.Draw(true, s_time + s_tick));

        // Fire is more red than blue.
        (Vector3 light, _) = EmitterView.Compare(without, still);
        Assert.IsTrue(light.X > 100.0f && light.X > light.Z * 1.25f, $"{light}");
        AssertSame(withModel, view.Draw(false));
        view.AssertValid();
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void WhiteSmokeIsBrighterThanTheRoomAndBlackSmokeDarker(TRVersion.Game game)
    {
        foreach (EmitterKind kind in new[] { EmitterKind.WhiteSmoke, EmitterKind.Steam, EmitterKind.BlackSmoke })
        {
            using EmitterView view = CreateView(game, kind: kind);
            (Vector3 brighter, Vector3 darker) = EmitterView.Compare(view.DrawRooms(), view.Draw(true));

            (Vector3 shown, Vector3 other) = kind == EmitterKind.BlackSmoke ? (darker, brighter) : (brighter, darker);
            Assert.IsTrue(shown.X > 20.0f && other.X < 1.0f, $"{kind}: {brighter} {darker}");

            view.Draw(true, s_time);
            Assert.IsNotNull(view.Renderer.NextAnimationChange);
            view.AssertValid();
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AWadWithoutTheSpritesShowsTheObjectAlone(TRVersion.Game game)
    {
        using EmitterView view = CreateView(game, hasSprites: false);

        AssertSame(view.Draw(false), view.Draw(true, s_time));
        Assert.IsNull(view.Renderer.NextAnimationChange);
        view.AssertValid();
    }

    [TestMethod]
    public void HiddenObjectsAndRoomsHaveNoFlame()
    {
        var level = new EmitterLevel(TRVersion.Game.TR4);
        Room room = level.AddRoom(6, 6);
        level.Add(room, EmitterKind.Flame, room.GetLocalCenter());
        using var view = new EmitterView(level.Level);

        AssertSame(view.Draw(false, showsMoveables: false), view.Draw(true, s_time, showsMoveables: false));
        Assert.IsNull(view.Renderer.NextAnimationChange);

        room.Properties.Hidden = true;
        AssertDiffers(view.DrawRooms(), view.Draw(true, s_time));
        AssertSame(view.Draw(false, hidesHiddenRooms: true), view.Draw(true, s_time, hidesHiddenRooms: true));
        Assert.IsNull(view.Renderer.NextAnimationChange);
        view.AssertValid();
    }

    [TestMethod]
    public void NothingMovesWhenNoFlameIsInTheView()
    {
        using EmitterView view = CreateView(TRVersion.Game.TR4);
        Vector3 eye = view.Camera.GetPosition();
        view.Camera = new ArcBallCamera(eye + (Vector3.UnitZ * 50000.0f), 0.0f, 0.0f, -1.57f, 1.57f, 1000.0f, 10, 1000000, 0.9f);

        view.Draw(true, s_time);
        Assert.IsNull(view.Renderer.NextAnimationChange);
    }

    [TestMethod]
    [DataRow(EditorMode.Geometry)]
    [DataRow(EditorMode.Lighting)]
    public void EveryModeShowsTheFlames(EditorMode mode)
    {
        using EmitterView view = CreateView(TRVersion.Game.TR4);
        AssertDiffers(view.DrawRooms(mode), view.Draw(true, mode: mode));
        view.AssertValid();
    }

    [TestMethod]
    public void AChangeOfTheObjectShowsAtOnce()
    {
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        Room room = level.AddRoom(6, 6);
        MoveableInstance emitter = level.Add(room, EmitterKind.Flame, room.GetLocalCenter());
        using var view = new EmitterView(level.Level);
        byte[] without = view.Draw(false);
        byte[] fire = view.Draw(true);

        // A blue object has a blue flame.
        emitter.Color = new Vector3(0.1f, 0.3f, 2.0f);
        (Vector3 blue, _) = EmitterView.Compare(view.DrawRooms(), view.Draw(true));
        Assert.IsTrue(blue.Z > blue.X, $"{blue}");

        emitter.Color = Vector3.One;
        emitter.Ocb = -2;
        AssertDiffers(fire, view.Draw(true));

        emitter.Position += Vector3.UnitY * 20000.0f;
        room.RemoveObject(level.Level, emitter);
        Assert.IsTrue(EmitterView.Compare(without, view.Draw(true)).Brighter.X < 5.0f);
        view.AssertValid();
    }

    [TestMethod]
    public void TheBoxOfASelectedEmitterLiesOverTheFlames_AndAWallHidesIt()
    {
        var level = new EmitterLevel(TRVersion.Game.TR4);
        Room room = level.AddRoom(6, 6);
        MoveableInstance emitter = level.Add(room, EmitterKind.Flame, new Vector3(3072.0f, 300.0f, 3072.0f));
        using var view = new EmitterView(level.Level);
        view.Camera = new ArcBallCamera(room.WorldPos + emitter.Position, 0.0f, 0.0f, -1.57f, 1.57f, 1800.0f, 10, 1000000, 0.9f);

        // Every pixel of the lines has the plain color of the selection, whatever burns behind it.
        byte[] burning = view.Draw(true, s_time);
        view.Selected = emitter;
        byte[] marked = view.Draw(true, s_time);
        int[] changed = [.. Enumerable.Range(0, marked.Length / 4).Where(pixel => BitConverter.ToUInt32(marked, pixel * 4) != BitConverter.ToUInt32(burning, pixel * 4))];

        Assert.IsTrue(changed.Length > 100, $"{changed.Length} pixels");
        Assert.IsTrue(changed.All(pixel => BitConverter.ToUInt32(marked, pixel * 4) == 0xFFFF0000u));

        // A step between the camera and the emitter.
        float side = MathF.Sign(view.Camera.GetPosition().Z - (room.WorldPos.Z + emitter.Position.Z));

        for (int x = 1; x < 5; x++)
            room.Sectors[x, side > 0.0f ? 3 : 2].Floor = new SectorSurface { XnZp = 2048, XpZp = 2048, XpZn = 2048, XnZn = 2048 };

        emitter.Position -= Vector3.UnitZ * side * 1024.0f;
        level.Paint(room);
        view.Renderer.InvalidateRoom(room);
        marked = view.Draw(true, s_time);
        view.Selected = null;
        AssertSame(view.Draw(true, s_time), marked);
        view.AssertValid();
    }

    [TestMethod]
    public void ANewAtlasHasTheSpritesToo()
    {
        using EmitterView view = CreateView(TRVersion.Game.TR4);
        byte[] first = view.Draw(true);

        view.Renderer.InvalidateAllRooms();
        AssertSame(first, view.Draw(true));
        view.AssertValid();
    }

    [TestMethod]
    public void OnlyTheNearestOfManyFlamesAreShown()
    {
        var level = new EmitterLevel(TRVersion.Game.TR4);
        Room room = level.AddRoom(20, 20);

        for (int index = 0; index < VisibleEmitters.Limit * 2; index++)
            level.Add(room, EmitterKind.Flame, new Vector3(1500.0f + (index % 16 * 1000.0f), 0.0f, 1500.0f + (index / 16 * 1000.0f)));

        var eye = new Vector3(10000.0f, 1000.0f, -20000.0f);
        Matrix4x4 viewProjection = Matrix4x4.CreateLookAtLeftHanded(eye, new Vector3(10000.0f, 0.0f, 10000.0f), Vector3.UnitY) * Matrix4x4.CreatePerspectiveFieldOfViewLeftHanded(1.5f, 1.0f, 10.0f, 100000.0f);
        IReadOnlyList<VisibleEmitters.Emitter> emitters = new VisibleEmitters().Find([room], level.Rules, viewProjection, eye, false);

        Assert.AreEqual(VisibleEmitters.Limit, emitters.Count);
        Assert.IsTrue(emitters.Zip(emitters.Skip(1)).All(static pair => pair.First.Distance <= pair.Second.Distance));

        float nearest = room.Objects.Select(emitter => Vector3.Distance(eye, room.WorldPos + emitter.Position)).Order().ElementAt(VisibleEmitters.Limit - 1);
        Assert.AreEqual(nearest, emitters[^1].Distance, 0.01f);
        Assert.IsTrue(emitters.All(static emitter => emitter.Brightness is > 0.0f and <= 1.0f));

        // Far away there are none.
        Assert.AreEqual(0, new VisibleEmitters().Find([room], level.Rules, viewProjection, eye - (Vector3.UnitZ * 40000.0f), false).Count);
    }

    [TestMethod]
    public void AWaterfallAndFirefliesAreInThePictureAndMove()
    {
        foreach ((EmitterKind kind, int ocb) in new[] { (EmitterKind.Waterfall, 4), (EmitterKind.Fireflies, 1), (EmitterKind.Fireflies, -1) })
        {
            // The flies are so small that the camera has to be near.
            using EmitterView view = CreateView(TRVersion.Game.TombEngine, kind: kind, ocb: ocb, size: 512);
            view.Camera = new ArcBallCamera(new Vector3(3072.0f, 1500.0f, 3072.0f), 0.0f, 0.0f, -1.57f, 1.57f, 1000.0f, 10, 1000000, 0.9f);
            byte[] without = view.DrawRooms();
            byte[] still = view.Draw(true);

            Assert.IsNull(view.Renderer.NextAnimationChange);
            AssertSame(still, view.Draw(true));

            byte[] moving = view.Draw(true, s_time);
            Assert.AreEqual((s_time + s_tick).TotalSeconds, view.Renderer.NextAnimationChange!.Value.TotalSeconds, 0.001);
            AssertSame(moving, view.Draw(true, s_time));
            Assert.IsFalse(moving.AsSpan().SequenceEqual(view.Draw(true, s_time + s_tick)));

            // Dark flies darken, and everything else gives light.
            (Vector3 brighter, Vector3 darker) = EmitterView.Compare(without, still);
            (Vector3 shown, Vector3 other) = ocb < 0 ? (darker, brighter) : (brighter, darker);
            Assert.IsTrue(shown.X > 0.5f && other.X < 0.1f, $"{kind} {ocb}: {brighter} {darker}");
            view.AssertValid();
        }
    }

    [TestMethod]
    [DataRow(EmitterKind.Waterfall)]
    [DataRow(EmitterKind.Fireflies)]
    public void WithoutTheSpritesThereIsNoWaterfallAndNoFly(EmitterKind kind)
    {
        using EmitterView view = CreateView(TRVersion.Game.TombEngine, hasSprites: false, kind: kind);
        AssertSame(view.Draw(false), view.Draw(true, s_time));
        Assert.IsNull(view.Renderer.NextAnimationChange);
    }

    // The renderer remembers how far the drops fall until it hears of a change.
    [TestMethod]
    public void AWaterfallFindsItsNewFloor()
    {
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        Room room = level.AddRoom(6, 6, ceiling: 5120);
        level.Add(room, EmitterKind.Waterfall, new Vector3(3072.0f, 4608.0f, 3072.0f), 4);
        using var view = new EmitterView(level.Level);
        view.Camera = new ArcBallCamera(new Vector3(3072.0f, 1500.0f, 3072.0f), 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10, 1000000, 0.9f);
        Vector3 toTheFloor = GetLight();

        var bridge = new MoveableInstance { WadObjectId = new WadMoveableId(1340), Position = new Vector3(3584.0f, 3840.0f, 3584.0f) };

        // The emitter is over the corner of four sectors, and the bridge under one of them takes half of the drops.
        room.AddObject(level.Level, bridge);
        view.Renderer.InvalidateWaterfalls();
        Vector3 toTheBridge = GetLight();
        Assert.IsTrue(toTheBridge.X < toTheFloor.X * 0.9f, $"{toTheBridge} {toTheFloor}");

        room.RemoveObject(level.Level, bridge);

        foreach (Sector sector in room.Sectors)
        {
            if (!sector.IsAnyWall)
                sector.Floor = new SectorSurface { XnZp = 3840, XpZp = 3840, XpZn = 3840, XnZn = 3840 };
        }

        level.Paint(room);
        view.Renderer.InvalidateRoom(room);
        Assert.IsTrue(GetLight().X < toTheBridge.X * 0.5f);
        view.AssertValid();

        Vector3 GetLight()
            => EmitterView.Compare(view.DrawRooms(), view.Draw(true)).Brighter;
    }

    // The emitter is over the view, and the water that falls through it is not.
    [TestMethod]
    public void AWaterfallFromAboveTheViewIsInThePicture()
    {
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        Room room = level.AddRoom(6, 6, ceiling: 14 * 1024);
        level.Add(room, EmitterKind.Waterfall, new Vector3(3072.0f, 13.0f * 1024.0f, 3072.0f), 4);
        using var view = new EmitterView(level.Level);
        view.Camera = new ArcBallCamera(new Vector3(3072.0f, 1500.0f, 3072.0f), 0.0f, 0.0f, -1.57f, 1.57f, 4096.0f, 10, 1000000, 0.9f);

        AssertDiffers(view.DrawRooms(), view.Draw(true, s_time));
        Assert.IsNotNull(view.Renderer.NextAnimationChange);

        // Beside the water nothing moves, although the reach of the drops is large.
        view.Camera = new ArcBallCamera(new Vector3(3072.0f + 6000.0f, 1500.0f, 3072.0f), 0.0f, 0.0f, -1.57f, 1.57f, 1000.0f, 10, 1000000, 0.9f);
        view.Draw(true, s_time);
        Assert.IsNull(view.Renderer.NextAnimationChange);
    }

    private static EmitterView CreateView(TRVersion.Game game, bool hasSprites = true, EmitterKind kind = EmitterKind.Flame, int ocb = 0, int size = 256)
    {
        var level = new EmitterLevel(game, hasSprites);
        Room room = level.AddRoom(6, 6);
        level.Add(room, kind, room.GetLocalCenter(), ocb);
        return new EmitterView(level.Level, size, size);
    }

    private static void AssertSame(byte[] expected, byte[] actual)
        => CollectionAssert.AreEqual(expected, actual);

    private static void AssertDiffers(byte[] first, byte[] second)
    {
        (Vector3 brighter, Vector3 darker) = EmitterView.Compare(first, second);
        Assert.IsTrue((brighter + darker).X > 5.0f, $"{brighter} {darker}");
    }
}
