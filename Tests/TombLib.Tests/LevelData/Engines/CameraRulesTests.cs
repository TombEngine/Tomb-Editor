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
