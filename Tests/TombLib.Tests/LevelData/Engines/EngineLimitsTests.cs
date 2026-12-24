using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// The engine limits a level is built against: every game version has a value or no limit for each, TRX has all of its own, and the room count never passes the rooms the editor holds.
/// </summary>
[TestClass]
public class EngineLimitsTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    public void EveryGameVersionHasAPositiveValueOrNoLimit_AndNoMoreRoomsThanTheEditorHolds()
    {
        foreach (TRVersion.Game game in TRVersion.AllVersions)
        {
            EngineLimits limits = EngineSpec.Of(game).Limits;
            int?[] values =
            [
                limits.RoomSize, limits.RoomCount, limits.VerticalRoomCount, limits.MoveableCount, limits.MoveableSafeCount, limits.RoomLightCount,
                limits.RoomVertexCount, limits.RoomFaceCount, limits.FloorHeight, limits.BoxCount, limits.OverlapCount, limits.TexturePages, limits.TextureInfos
            ];

            Assert.IsTrue(values.All(static value => value is null or > 0), game + ": " + limits);
            Assert.IsTrue(limits.RoomCount is > 0 and <= Level.MaxNumberOfRooms, game + " room count " + limits.RoomCount);
        }
    }

    [TestMethod]
    public void TheClassicEnginesLimitTheRoomSize_AndTombEngineDoesNot()
    {
        foreach (TRVersion.Game game in TRVersion.AllVersions.Where(static game => game != TRVersion.Game.TombEngine))
            Assert.IsNotNull(EngineSpec.Of(game).Limits.RoomSize, game.ToString());

        EngineLimits tombEngine = EngineSpec.Of(TRVersion.Game.TombEngine).Limits;

        Assert.IsNull(tombEngine.RoomSize);
        Assert.IsNull(tombEngine.MoveableCount);
        Assert.AreEqual(Level.MaxNumberOfRooms, tombEngine.RoomCount, "With no limit of the engine, the rooms the editor holds are the limit.");
    }

    [TestMethod]
    public void TrngHoldsFewerRoomsThanTheCatalogOfItsGameSays()
    {
        foreach (TRVersion.Game game in new[] { TRVersion.Game.TRNG, TRVersion.Game.TRNGCE })
        {
            Assert.AreEqual(512, EngineSpec.Of(game).Limits.RoomCount);
            Assert.AreEqual(512, EngineSpec.Of(game).LimitOf(Limit.RoomMaxCount));
        }

        Assert.AreEqual(1023, EngineSpec.Of(TRVersion.Game.TR4).Limits.RoomCount);
        Assert.AreEqual(1023, EngineSpec.Of(TRVersion.Game.TR4).LimitOf(Limit.RoomMaxCount));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 16384)]
    [DataRow(TRVersion.Game.TR5, 16384)]
    [DataRow(TRVersion.Game.TRNG, 32767)]
    [DataRow(TRVersion.Game.TRNGCE, 32767)]
    public void ARoomFaceOfTr4AndTr5NamesFewerTextureInfosThanTheirCatalogsSay(TRVersion.Game version, int infos)
        => Assert.AreEqual(infos, EngineSpec.Of(version).Limits.TextureInfos);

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
            Assert.IsTrue(trx.Limits.OverlapCount > classic.Limits.OverlapCount, $"{game} raises the overlap limit.");
        }
    }
}
