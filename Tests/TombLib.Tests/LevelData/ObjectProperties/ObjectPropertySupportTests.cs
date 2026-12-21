using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;

namespace TombLib.Tests.LevelData.ObjectProperties;

/// <summary>
/// The game versions whose numbers do not follow their engines: the TRX versions and TRNG Community Edition count as the games they extend, as the property windows of the editor
/// offer the values and <c>objects.edit</c> checks them. A comparison of the raw numbers would get them wrong without any other test noticing.
/// </summary>
[TestClass]
public class ObjectPropertySupportTests
{
    [TestMethod]
    public void TheTrxVersionsCountAsTheGamesTheyExtend()
    {
        Assert.IsTrue(ObjectPropertySupport.HasRoomSprites(TRVersion.Game.TR1X), "TR1X is TR1, which has room sprites.");
        Assert.IsTrue(ObjectPropertySupport.HasRoomSprites(TRVersion.Game.TR2X), "TR2X is TR2, which has room sprites.");
        Assert.IsFalse(ObjectPropertySupport.HasRoomSprites(TRVersion.Game.TR3X));
        Assert.IsFalse(ObjectPropertySupport.HasMoveableOcb(TRVersion.Game.TR3X), "TR3X is TR3, whose moveables have no OCB.");
    }

    [TestMethod]
    public void TrngCommunityEditionHasTheStaticMeshOcbOfTrng()
        => Assert.IsTrue(ObjectPropertySupport.HasStaticOcb(TRVersion.Game.TRNGCE));
}
