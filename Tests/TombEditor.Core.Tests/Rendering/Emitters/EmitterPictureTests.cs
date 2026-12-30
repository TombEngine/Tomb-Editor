using System;
using System.Numerics;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>One picture of the emitters of each family of the games, to look at (<see cref="EmitterView.Write"/>).</summary>
[TestClass]
[TestCategory("LevelRendering")]
#if !WINDOWS
[TestCategory("Vulkan")]
#endif
public sealed class EmitterPictureTests
{
    private const float Sector = Level.SectorSizeUnit;

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "flames-tr1-tr2.png")]
    [DataRow(TRVersion.Game.TR3, "flames-tr3.png")]
    [DataRow(TRVersion.Game.TR4, "flames-tr4-trng-tr5.png")]
    [DataRow(TRVersion.Game.TombEngine, "flames-tombengine.png")]
    public void EveryFlameOfAGameIsInThePicture(TRVersion.Game game, string fileName)
    {
        var level = new EmitterLevel(game);
        Room room = level.AddRoom(12, 7);

        (EmitterKind Kind, int Ocb, float RotationY)[] emitters = game switch
        {
            TRVersion.Game.TR1 => [(EmitterKind.Flame, 0, 0), (EmitterKind.Flame, 0, 0), (EmitterKind.Flame, 0, 0)],
            TRVersion.Game.TR3 => [(EmitterKind.Flame, 0, 0), (EmitterKind.TorchFlame, 0, 0), (EmitterKind.FlameGrid, 0, 0), (EmitterKind.SideFlame, 0, 90)],
            _ => [(EmitterKind.Flame, 0, 0), (EmitterKind.TorchFlame, 123, 0), (EmitterKind.TorchFlame, 1, 180), (EmitterKind.FlameGrid, 0, 0), (EmitterKind.Flame, -1, 0), (EmitterKind.Flame, -2, 270)]
        };

        float step = 9.0f * Sector / emitters.Length;

        for (int index = 0; index < emitters.Length; index++)
            level.Add(room, emitters[index].Kind, new Vector3((1.5f * Sector) + (step * (index + 0.4f)), 200.0f, 4.0f * Sector), emitters[index].Ocb, emitters[index].RotationY);

        AssertPicture(level, fileName);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, "smoke-tr3.png")]
    [DataRow(TRVersion.Game.TR4, "smoke-tr4-trng.png")]
    [DataRow(TRVersion.Game.TR5, "smoke-tr5.png")]
    [DataRow(TRVersion.Game.TombEngine, "smoke-tombengine.png")]
    public void EverySmokeOfAGameIsInThePicture(TRVersion.Game game, string fileName)
    {
        var level = new EmitterLevel(game);
        Room room = level.AddRoom(12, 7);

        level.Add(room, EmitterKind.WhiteSmoke, new Vector3(2.0f * Sector, 200.0f, 4.0f * Sector));
        level.Add(room, EmitterKind.BlackSmoke, new Vector3(4.5f * Sector, 200.0f, 4.0f * Sector));
        level.Add(room, EmitterKind.Steam, new Vector3(7.0f * Sector, 200.0f, 4.0f * Sector));

        // The OCB blows the steam out of a wall, except in Tomb Raider III.
        level.Add(room, EmitterKind.Steam, new Vector3(9.5f * Sector, 200.0f, 4.0f * Sector), 8, 270.0f);

        AssertPicture(level, fileName);
    }

    [TestMethod]
    [DataRow(4, "waterfall-ocb4.png")]
    [DataRow(42, "waterfall-ocb42.png")]
    public void AWaterfallFallsIntoTheWaterBelow(int ocb, string fileName)
    {
        const float Middle = 7.0f * Sector;
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        Room upper = level.AddRoom(14, 8, new VectorInt3(0, 0, 0), ceiling: 5120);
        Room lower = level.AddRoom(14, 8, new VectorInt3(0, -2048, 0), ceiling: 2048);
        lower.Properties.Type = RoomType.Water;

        // A pool with a rim around it.
        level.OpenFloor(upper, new RectangleInt2(1, 2, 12, 5), lower);
        level.Add(upper, EmitterKind.Waterfall, new Vector3(Middle, 4096.0f, 4.0f * Sector), ocb, 180.0f);

        using var view = new EmitterView(level.Level, 1280, 720);
        view.Camera = new ArcBallCamera(new Vector3(Middle, 1500.0f, 4.0f * Sector), 0.35f, MathF.PI - 0.35f, -1.57f, 1.57f, (ocb > 10 ? 13.0f : 7.0f) * Sector, 10, 1000000, 0.9f);
        AssertLight(view, fileName, darkens: false);
    }

    [TestMethod]
    [DataRow(false, "fireflies-light.png")]
    [DataRow(true, "fireflies-dark.png")]
    public void ThreeSwarmsOfFliesAreInThePicture(bool isDark, string fileName)
    {
        var level = new EmitterLevel(TRVersion.Game.TombEngine);
        Room room = level.AddRoom(8, 5);
        int index = 0;

        foreach (int spread in new[] { 1, 3, 8 })
            level.Add(room, EmitterKind.Fireflies, new Vector3((2.0f + (index++ * 2.0f)) * Sector, 900.0f, 2.0f * Sector), isDark ? -spread : spread);

        using var view = new EmitterView(level.Level, 1280, 720);
        view.Camera = new ArcBallCamera(new Vector3(4.0f * Sector, 1000.0f, 2.0f * Sector), 0.3f, MathF.PI, -1.57f, 1.57f, 2.5f * Sector, 10, 1000000, 0.9f);
        AssertLight(view, fileName, isDark);
    }

    private static void AssertLight(EmitterView view, string fileName, bool darkens)
    {
        byte[] picture = view.Draw(true, TimeSpan.FromSeconds(20.0));
        view.Write(fileName, picture);

        (Vector3 brighter, Vector3 darker) = EmitterView.Compare(view.DrawRooms(), picture);
        Assert.IsTrue((darkens ? darker : brighter).X > 1.0f && (darkens ? brighter : darker).X < 0.1f, $"{brighter} {darker}");
        view.AssertValid();
    }

    private static void AssertPicture(EmitterLevel level, string fileName)
    {
        using var view = new EmitterView(level.Level, 1280, 640);
        view.Camera = new ArcBallCamera(new Vector3(6.0f * Sector, 700.0f, 4.0f * Sector), 0.3f, MathF.PI, -1.57f, 1.57f, 5.5f * Sector, 10, 1000000, 0.9f);
        byte[] picture = view.Draw(true);
        view.Write(fileName, picture);

        (Vector3 brighter, Vector3 darker) = EmitterView.Compare(view.DrawRooms(), picture);
        Assert.IsTrue((brighter + darker).X > 100.0f);
        view.AssertValid();
    }
}
