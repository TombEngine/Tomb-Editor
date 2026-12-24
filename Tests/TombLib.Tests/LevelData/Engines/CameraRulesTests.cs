using TombLib.LevelData;
using TombLib.LevelData.Cameras;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>What the cameras hold in each engine, as the camera window offers it and the commands check it, and what the flags of a flyby camera mean.</summary>
[TestClass]
public class CameraRulesTests
{
    [TestMethod]
    public void TheCameraModesFollowTheGameVersion()
    {
        CollectionAssert.AreEqual(new[] { CameraInstanceMode.Default }, EngineSpec.Of(TRVersion.Game.TR2).Cameras.Modes.ToArray());
        CollectionAssert.AreEqual(new[] { CameraInstanceMode.Default, CameraInstanceMode.Locked }, EngineSpec.Of(TRVersion.Game.TombEngine).Cameras.Modes.ToArray());
        CollectionAssert.AreEqual(new[] { CameraInstanceMode.Default, CameraInstanceMode.Locked, CameraInstanceMode.Sniper }, EngineSpec.Of(TRVersion.Game.TR5).Cameras.Modes.ToArray());
    }

    [TestMethod]
    public void FlybySequencesAreFromTr4_AndInTrxUnlessTheyBecomeCinematicFrames()
    {
        Assert.IsFalse(HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TR3 }));
        Assert.IsTrue(HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TRNG }));
        Assert.IsTrue(HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TR2X }));
        Assert.IsFalse(HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TR2X, TrxConvertFlybysToCinematicFrames = true }));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 7, 128)]
    [DataRow(TRVersion.Game.TR5, 15, 256)]
    [DataRow(TRVersion.Game.TRNG, 255, null)]
    [DataRow(TRVersion.Game.TR1X, 255, null)]
    [DataRow(TRVersion.Game.TombEngine, 255, null)]
    public void TheFlybySequencesAndCamerasFollowTheGameVersion(TRVersion.Game version, int sequence, int? cameras)
    {
        Assert.AreEqual(sequence, EngineSpec.Of(version).Cameras.MaxFlybySequence);
        Assert.AreEqual(cameras, EngineSpec.Of(version).Cameras.MaxFlybyCameras);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, (ushort)5, (ushort)0)]
    [DataRow(TRVersion.Game.TR4, (ushort)3, (ushort)3)]
    [DataRow(TRVersion.Game.TR4, (ushort)12, (ushort)0)]
    [DataRow(TRVersion.Game.TRNG, (ushort)12, (ushort)12)]
    public void ACopiedRoomKeepsItsFlybySequence_WhenItIsFreeAndTheEngineHasIt(TRVersion.Game version, ushort sequence, ushort expected)
    {
        var settings = new LevelSettings { GameVersion = version };
        var args = new Room.CopyDependentLevelSettingsArgs([new FlybyCameraInstance { Sequence = 5 }], settings, settings, false);

        Assert.AreEqual(expected, args.ReassociateFlyBySequence(sequence));
    }

    [TestMethod]
    public void SomeFlybyFlagsMeanOtherThingsInOtherEngines()
    {
        Assert.AreEqual("Track entity position", FlybyFlagNames.Of(1, TRVersion.Game.TR4));
        Assert.AreEqual("Vignette", FlybyFlagNames.Of(1, TRVersion.Game.TR5));
        StringAssert.StartsWith(FlybyFlagNames.Of(1, TRVersion.Game.TombEngine), "Hide Lara", "Tomb Engine draws no vignette.");
        Assert.AreEqual("Unused", FlybyFlagNames.Of(13, TRVersion.Game.TR4));
        Assert.AreEqual("Make fade-out", FlybyFlagNames.Of(13, TRVersion.Game.TR5));
        StringAssert.Contains(FlybyFlagNames.Of(15, TRVersion.Game.TombEngine), "first camera");
        StringAssert.Contains(FlybyFlagNames.Of(15, TRVersion.Game.TR1X), "last camera");
    }

    private static bool HasFlybys(LevelSettings settings)
        => settings.Engine.Cameras.HasFlybys(settings);
}
