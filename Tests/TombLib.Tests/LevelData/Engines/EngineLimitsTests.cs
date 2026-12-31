using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// The engine limits a level is built against: the numbers that an engine has of its own instead of those of its catalog.
/// </summary>
[TestClass]
public class EngineLimitsTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void TrngHoldsFewerRoomsThanTheCatalogOfItsGameSays()
    {
        foreach (TRVersion.Game game in new[] { TRVersion.Game.TRNG, TRVersion.Game.TRNGCE })
            Assert.AreEqual(512, EngineSpec.Of(game).LimitOf(Limit.RoomMaxCount));

        Assert.AreEqual(1023, EngineSpec.Of(TRVersion.Game.TR4).LimitOf(Limit.RoomMaxCount));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 16384)]
    [DataRow(TRVersion.Game.TR5, 16384)]
    [DataRow(TRVersion.Game.TRNG, 16384)]
    [DataRow(TRVersion.Game.TRNGCE, 16384)]
    public void ARoomFaceNamesFewerTextureInfosThanTheCatalogsOfTr4AndTr5Say(TRVersion.Game version, int infos)
        => Assert.AreEqual(infos, EngineSpec.Of(version).LimitOf(Limit.TexInfos));

    [TestMethod]
    public void TrxNamesEveryLimitThatItsClassicGameHas_SoNoLimitOfThatGameReachesIt()
    {
        foreach (TRVersion.Game game in TRVersion.AllVersions.Where(static game => game.IsTRX()))
        {
            EngineSpec trx = EngineSpec.Of(game);
            EngineSpec classic = trx.LevelFileEngine;

            // The catalogs of TRX hold the overlaps, and 0 stands for a limit that the catalog of the classic game does not have.
            Limit[] taken = [.. Enum.GetValues<Limit>().Where(limit => limit != Limit.OverlapLimit && classic.LimitOf(limit) != 0 && !trx.OwnLimits.ContainsKey(limit))];

            Assert.AreEqual(0, taken.Length, $"{game} takes from {classic.Name}: {string.Join(", ", taken)}");
            Assert.IsTrue(trx.LimitOf(Limit.OverlapLimit) > classic.LimitOf(Limit.OverlapLimit), $"{game} raises the overlap limit.");
        }
    }
}
