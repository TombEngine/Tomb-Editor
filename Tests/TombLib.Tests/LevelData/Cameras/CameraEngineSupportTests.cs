using TombLib.LevelData;
using TombLib.LevelData.Cameras;

namespace TombLib.Tests.LevelData.Cameras;

[TestClass]
public class CameraEngineSupportTests
{
    [TestMethod]
    public void TheCameraModesFollowTheGameVersion()
    {
        CollectionAssert.AreEqual(new[] { CameraInstanceMode.Default }, CameraEngineSupport.ModesOf(TRVersion.Game.TR2).ToArray());
        CollectionAssert.AreEqual(new[] { CameraInstanceMode.Default, CameraInstanceMode.Locked }, CameraEngineSupport.ModesOf(TRVersion.Game.TombEngine).ToArray());
        CollectionAssert.AreEqual(new[] { CameraInstanceMode.Default, CameraInstanceMode.Locked, CameraInstanceMode.Sniper }, CameraEngineSupport.ModesOf(TRVersion.Game.TR5).ToArray());
    }

    [TestMethod]
    public void FlybySequencesAreFromTr4_AndInTrxUnlessTheyBecomeCinematicFrames()
    {
        Assert.IsFalse(CameraEngineSupport.HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TR3 }));
        Assert.IsTrue(CameraEngineSupport.HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TRNG }));
        Assert.IsTrue(CameraEngineSupport.HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TR2X }));
        Assert.IsFalse(CameraEngineSupport.HasFlybys(new LevelSettings { GameVersion = TRVersion.Game.TR2X, TrxConvertFlybysToCinematicFrames = true }));
    }

    [TestMethod]
    public void FourFlybyFlagsMeanOtherThingsInTr5AndTombEngine()
    {
        Assert.AreEqual("Track entity position", CameraEngineSupport.FlybyFlagName(1, TRVersion.Game.TR4));
        Assert.AreEqual("Vignette", CameraEngineSupport.FlybyFlagName(1, TRVersion.Game.TombEngine));
        Assert.AreEqual("Unused", CameraEngineSupport.FlybyFlagName(13, TRVersion.Game.TR4));
        Assert.AreEqual("Make fade-out", CameraEngineSupport.FlybyFlagName(13, TRVersion.Game.TR5));
    }
}
