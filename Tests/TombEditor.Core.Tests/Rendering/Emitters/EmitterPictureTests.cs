using System;
using System.Numerics;
using TombEditor.Rendering;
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

    private static void AssertPicture(EmitterLevel level, string fileName)
    {
        using var view = new EmitterView(level.Level, 1280, 640);
        view.Camera = new ArcBallCamera(new Vector3(6.0f * Sector, 700.0f, 4.0f * Sector), 0.3f, MathF.PI, -1.57f, 1.57f, 5.5f * Sector, 10, 1000000, 0.9f);
        byte[] picture = view.Draw(true);
        view.Write(fileName, picture);

        (Vector3 brighter, Vector3 darker) = EmitterView.Compare(view.Draw(false), picture);
        Assert.IsTrue((brighter + darker).X > 100.0f);
        view.AssertValid();
    }
}
