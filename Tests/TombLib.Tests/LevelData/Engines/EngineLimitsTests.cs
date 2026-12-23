using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>
/// The engine limits a level is built against, read from the engine catalogs: every game version has a value or no limit for each, a TRX game takes the
/// limits of its classic game where its own catalog has none, and the room count never passes the rooms the editor holds.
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
    public void ATrxGameTakesTheLimitsOfItsClassicGame_ExceptWhereItsOwnCatalogRaisesThem()
    {
        EngineLimits classic = EngineSpec.Of(TRVersion.Game.TR2).Limits;
        EngineLimits trx = EngineSpec.Of(TRVersion.Game.TR2X).Limits;

        Assert.AreEqual(classic with { OverlapCount = null }, trx with { OverlapCount = null });
        Assert.IsTrue(trx.OverlapCount > classic.OverlapCount, "TR2X raises the overlap limit.");
    }
}
