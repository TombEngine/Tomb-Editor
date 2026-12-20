using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Limits;

namespace TombLib.Tests.LevelData.Analysis.Limits;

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
            EngineLimits limits = EngineLimits.ForGame(game);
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
            Assert.IsNotNull(EngineLimits.ForGame(game).RoomSize, game.ToString());

        EngineLimits tombEngine = EngineLimits.ForGame(TRVersion.Game.TombEngine);

        Assert.IsNull(tombEngine.RoomSize);
        Assert.IsNull(tombEngine.MoveableCount);
        Assert.AreEqual(Level.MaxNumberOfRooms, tombEngine.RoomCount, "With no limit of the engine, the rooms the editor holds are the limit.");
    }

    [TestMethod]
    public void ATrxGameTakesTheLimitsOfItsClassicGame_ExceptWhereItsOwnCatalogRaisesThem()
    {
        EngineLimits classic = EngineLimits.ForGame(TRVersion.Game.TR2);
        EngineLimits trx = EngineLimits.ForGame(TRVersion.Game.TR2X);

        Assert.AreEqual(classic with { OverlapCount = null }, trx with { OverlapCount = null });
        Assert.IsTrue(trx.OverlapCount > classic.OverlapCount, "TR2X raises the overlap limit.");
    }
}
