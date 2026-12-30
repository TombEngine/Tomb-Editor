using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using TestSupport;
using TombEditor.Pathfinding;
using TombEditor.Rendering;
using TombEditor.Rendering.Particles;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Wad;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>Tests the particle effects together with the rest of a frame: the rooms that the camera sees, and what is drawn before them.</summary>
[TestClass]
public sealed class EmitterSceneTests
{
    private const int Size = 256;

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AJetIntoTheNextRoomStaysWhenItsOwnRoomLeavesTheView(TRVersion.Game game)
    {
        var made = new EmitterLevel(game);
        Room small = made.AddRoom(3, 3);
        Room large = made.AddRoom(14, 14, new VectorInt3(2, 0, -5));
        Vector3 place = small.WorldPos + made.Add(small, EmitterKind.Steam, small.GetLocalCenter(), 8, 270.0f).Position;

        var device = new RecordingDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        var visibility = new RoomVisibility();
        int hiddenRooms = 0;

        // The camera looks across the jet and goes along it.
        for (float along = 1024.0f; along <= 6144.0f; along += 256.0f)
        {
            Camera camera = CreateCamera(place + (Vector3.UnitX * along), 0.0f, 2048.0f);
            visibility.Collect(made.Level, large, true, true, 10, Vector3.UnitZ);
            Room[] visible = visibility.CullAndSort(camera.GetViewProjectionMatrix(Size, Size), camera.GetPosition()).ToArray();
            hiddenRooms += visible.Contains(small) ? 0 : 1;

            Assert.AreEqual(ShowsJet(camera, [small, large], default), ShowsJet(camera, visible, visibility.CollectedRooms), $"{along} units along the jet");
        }

        Assert.IsTrue(hiddenRooms > 0, "The room of the emitter never left the view.");

        bool ShowsJet(Camera camera, ReadOnlySpan<Room> visible, ReadOnlySpan<Room> shown)
        {
            for (int tick = 0; tick < 20; tick++)
            {
                device.Clear();
                renderer.RenderFrame(device, CreateScene(made.Level, camera, large, tick), visible, shown);

                if (device.Drawn.Any(static name => name.StartsWith("Emitter", StringComparison.Ordinal)))
                    return true;
            }

            return false;
        }
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    public void TheReachOfAnEnemyIsDrawnBeforeTheFlames(TRVersion.Game game)
    {
        (Level level, Room room, Camera camera) = CreateFlameOverFloor(game);
        var device = new RecordingDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());

        renderer.RenderFrame(device, CreateScene(level, camera, room, 600, reach: CreateReach(room)), [room]);

        List<string> drawn = [.. device.Drawn];
        int lastReach = drawn.FindLastIndex(static name => name.StartsWith("EnemyReach", StringComparison.Ordinal));
        int firstFlame = drawn.FindIndex(static name => name.StartsWith("Emitter", StringComparison.Ordinal));
        Assert.IsTrue(lastReach >= 0 && lastReach < firstFlame, string.Join(", ", drawn));
    }

    // The flames of TR4 add their light to what is behind them, so the tint of the floor must not take any of it away.
    [TestMethod]
    [TestCategory("Vulkan")]
    public void AFlameKeepsItsLightOverTheReachOfAnEnemy()
    {
        (Level level, Room room, Camera camera) = CreateFlameOverFloor(TRVersion.Game.TR4);
        EnemyReachPicture reach = CreateReach(room);

        using IRhiDevice device = RenderingTestDevice.CreateDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        using var surface = new OffscreenSurface(device, Size, Size, antialias: false);

        double light = GetDifference(Draw(false, null), Draw(true, null));
        double lightOverReach = GetDifference(Draw(false, reach), Draw(true, reach));

        Assert.IsTrue(light > 0.0, "The flame is not in the picture.");
        Assert.IsTrue(lightOverReach > light * 0.8, $"The flame changes the picture by {lightOverReach:0} instead of {light:0}.");

        byte[] Draw(bool showsFlame, EnemyReachPicture? picture)
        {
            RenderScene scene = CreateScene(level, camera, room, 600, showsFlame, picture);
            return surface.Draw(Vector4.UnitW, commands => renderer.RenderFrame(commands, scene, [room]));
        }
    }

    [TestMethod]
    public void TheRendererLetsGoOfAClosedLevelWithAWaterfall()
    {
        var device = new RecordingDevice();
        using var renderer = new LevelRenderer(device, new WadSceneGeometry());
        WeakReference closed = DrawWaterfall(device, renderer);

        renderer.InvalidateAllRooms();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.IsFalse(closed.IsAlive);
    }

    // No local of the test may hold the level, so this is a call of its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DrawWaterfall(RecordingDevice device, LevelRenderer renderer)
    {
        var made = new EmitterLevel(TRVersion.Game.TombEngine);
        Room room = made.AddRoom(6, 6);
        made.Add(room, EmitterKind.Waterfall, room.GetLocalCenter(), 4);
        renderer.RenderFrame(device, CreateScene(made.Level, CreateCamera(room.WorldPos + room.GetLocalCenter(), 0.0f, 3000.0f), room, 600), [room]);

        Assert.IsTrue(device.Drawn.Any(static name => name.StartsWith("Emitter", StringComparison.Ordinal)));
        return new WeakReference(made.Level);
    }

    // The camera looks from above at a slant, so that the whole flame is before the floor.
    private static (Level Level, Room Room, Camera Camera) CreateFlameOverFloor(TRVersion.Game game)
    {
        var made = new EmitterLevel(game);
        Room room = made.AddRoom(10, 10);
        Vector3 center = room.GetLocalCenter();
        made.Add(room, EmitterKind.Flame, new Vector3(center.X, 200.0f, center.Z));
        return (made.Level, room, CreateCamera(room.WorldPos + new Vector3(center.X, 300.0f, center.Z), 0.9f, 2500.0f));
    }

    private static double GetDifference(byte[] first, byte[] second)
        => first.Zip(second, static (left, right) => Math.Abs(left - right) / 255.0).Sum();

    private static Camera CreateCamera(Vector3 target, float tilt, float distance)
        => new ArcBallCamera(target, tilt, 0.0f, -1.57f, 1.57f, distance, 10.0f, 100000.0f, 0.9f);

    private static RenderScene CreateScene(Level level, Camera camera, Room selected, int tick, bool showsFlames = true, EnemyReachPicture? reach = null)
        => new(level, camera, new Size(Size, Size), camera.GetViewProjectionMatrix(Size, Size), selected, SectorRegion.Empty, default, default,
            new SectorColoringInfo(ColorScheme.Default), false, false, false, false, showsFlames, false, false, false, false, false, false, EditorMode.FaceEdit, 0.0f,
            animationTime: EmitterParticles.GetStart(tick), showParticleEffects: showsFlames, enemyReach: reach);

    // The enemy gets to all sectors of the room but those beside the walls.
    private static EnemyReachPicture CreateReach(Room room)
    {
        const float From = Level.SectorSizeUnit;
        const float To = 9.0f * Level.SectorSizeUnit;

        Vector3 first = room.WorldPos + new Vector3(From, 0.0f, From);
        Vector3 second = room.WorldPos + new Vector3(From, 0.0f, To);
        Vector3 third = room.WorldPos + new Vector3(To, 0.0f, To);
        Vector3 fourth = room.WorldPos + new Vector3(To, 0.0f, From);
        Vector3[] vertices = [first, second, third, first, third, fourth];

        var none = new VertexRange(0, 0);
        var reached = new EnemyReachRoom(room, room.WorldPos, room.SectorSize, [], new VertexRange(0, vertices.Length), none, none, none);
        return new EnemyReachPicture { State = EnemyReachState.Shown, Floor = new EnemyReachFloor([reached], vertices) };
    }
}
