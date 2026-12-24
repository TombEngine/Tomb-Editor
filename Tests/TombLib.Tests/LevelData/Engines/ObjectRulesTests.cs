using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// The game versions whose numbers do not follow their engines: the TRX versions and TRNG Community Edition count as the games they extend, as the property windows of the editor
/// offer the values and <c>objects.edit</c> checks them. A comparison of the raw numbers would get them wrong without any other test noticing.
/// </summary>
[TestClass]
public class ObjectRulesTests
{
    [TestMethod]
    public void TheTrxVersionsCountAsTheGamesTheyExtend()
    {
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR1X).Objects.HasRoomSprites, "TR1X is TR1, which has room sprites.");
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR2X).Objects.HasRoomSprites, "TR2X is TR2, which has room sprites.");
        Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TR3X).Objects.HasRoomSprites, "TR3X is TR3, which has room sprites.");
        Assert.IsFalse(EngineSpec.Of(TRVersion.Game.TR3X).Objects.HasMoveableOcb, "TR3X is TR3, whose moveables have no OCB.");
    }

    [TestMethod]
    public void TrngCommunityEditionHasTheStaticMeshOcbOfTrng()
        => Assert.IsTrue(EngineSpec.Of(TRVersion.Game.TRNGCE).Objects.HasStaticOcb);

    [TestMethod]
    public void WhereScriptIdsAreShownGivenAndAskedForDiffers()
    {
        CollectionAssert.AreEqual(new[] { TRVersion.Game.TRNG, TRVersion.Game.TRNGCE }, EnginesWith(static rules => rules.ShowsScriptIds));
        CollectionAssert.AreEqual(new[] { TRVersion.Game.TR4, TRVersion.Game.TRNG, TRVersion.Game.TRNGCE }, EnginesWith(static rules => rules.GivesNewObjectsScriptIds));
        CollectionAssert.AreEqual(new[] { TRVersion.Game.TRNG, TRVersion.Game.TRNGCE }, EnginesWith(static rules => rules.GivesPastedRoomsScriptIds));
        CollectionAssert.AreEqual(new[] { TRVersion.Game.TRNG, TRVersion.Game.TRNGCE, TRVersion.Game.TombEngine }, EnginesWith(static rules => rules.GivesScriptIdsOnRequest));
    }

    private static TRVersion.Game[] EnginesWith(Func<ObjectRules, bool> has)
        => [.. TRVersion.AllVersions.Where(game => has(EngineSpec.Of(game).Objects))];
}
