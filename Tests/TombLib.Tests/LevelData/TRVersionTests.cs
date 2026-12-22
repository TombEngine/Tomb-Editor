using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.LevelOptions;
using TombLib.LevelData.Texturing;
using TombLib.LevelData.Triggers;

namespace TombLib.Tests.LevelData;

/// <summary>
/// TRNG Community Edition is an NG engine: it writes the TR4 level of TRNG and has every NG feature that the editor offers for TRNG.
/// </summary>
[TestClass]
public class TRVersionTests
{
    [TestMethod]
    public void TheNgEnginesAreTrngAndItsCommunityEdition_AndBothAreTR4Underneath()
    {
        TRVersion.Game[] ng = [.. TRVersion.AllVersions.Where(static version => version.IsNG())];

        CollectionAssert.AreEquivalent(new[] { TRVersion.Game.TRNG, TRVersion.Game.TRNGCE }, ng);
        Assert.AreEqual(TRVersion.Game.TR4, TRVersion.Game.TRNGCE.Native());
        Assert.IsFalse(TRVersion.NativeVersions.Contains(TRVersion.Game.TRNGCE), "A wad is never made for the community edition: it uses TR4 wads.");
    }

    [TestMethod]
    public void TheCommunityEditionOffersEveryNgFeatureThatTrngOffers()
    {
        LevelSettings trng = new() { GameVersion = TRVersion.Game.TRNG };
        LevelSettings ce = new() { GameVersion = TRVersion.Game.TRNGCE };

        CollectionAssert.AreEqual(TriggerSlots.TypesOf(trng).ToArray(), TriggerSlots.TypesOf(ce).ToArray());

        foreach (TriggerType type in TriggerSlots.TypesOf(trng))
            CollectionAssert.AreEqual(TriggerSlots.TargetTypesOf(trng, type).ToArray(), TriggerSlots.TargetTypesOf(ce, type).ToArray(), type.ToString());

        CollectionAssert.AreEqual(EngineSpec.Of(TRVersion.Game.TRNG).Textures.AnimatedTextureKinds.ToArray(), EngineSpec.Of(TRVersion.Game.TRNGCE).Textures.AnimatedTextureKinds.ToArray());
        CollectionAssert.AreEqual(LevelOptionSupport.UnusedIn(TRVersion.Game.TRNG).ToArray(), LevelOptionSupport.UnusedIn(TRVersion.Game.TRNGCE).ToArray());
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TRNGCE).Cameras.HasGlideOut);
        Assert.IsTrue(Level.CreateSimpleLevel(TRVersion.Game.TRNGCE).IsNG);
        Assert.AreEqual(".tr4", Path.GetExtension(LevelWithExtension(TRVersion.Game.TRNGCE)));
    }

    private static string LevelWithExtension(TRVersion.Game version)
    {
        var settings = new LevelSettings { GameVersion = version, GameLevelFilePath = "level.ten" };

        settings.ConvertLevelExtension();

        return settings.GameLevelFilePath;
    }
}
