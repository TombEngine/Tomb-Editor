using TestSupport;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.Wad.Catalog;

/// <summary>
/// The key and puzzle objects of TR1 and TR2 lead to the Tomb Engine slot of the same kind and number, so they stay what they are when a level or a wad is converted. The object
/// numbers are those of the engines (<c>data/trx/ship/games/tr1/catalog_objects.csv</c> and <c>tr2/catalog_objects.csv</c> of TRX).
/// </summary>
[TestClass]
public class KeyAndPuzzleSlotTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 114, "PUZZLE_ITEM")]
    [DataRow(TRVersion.Game.TR1, 118, "PUZZLE_HOLE")]
    [DataRow(TRVersion.Game.TR1, 122, "PUZZLE_DONE")]
    [DataRow(TRVersion.Game.TR1, 133, "KEY_ITEM")]
    [DataRow(TRVersion.Game.TR1, 137, "KEY_HOLE")]
    [DataRow(TRVersion.Game.TR2, 178, "PUZZLE_ITEM")]
    [DataRow(TRVersion.Game.TR2, 182, "PUZZLE_HOLE")]
    [DataRow(TRVersion.Game.TR2, 186, "PUZZLE_DONE")]
    [DataRow(TRVersion.Game.TR2, 197, "KEY_ITEM")]
    [DataRow(TRVersion.Game.TR2, 201, "KEY_HOLE")]
    public void TheFourObjectsOfAKindLeadToTheSlotsOfThatKindInOrder(TRVersion.Game version, int firstId, string family)
    {
        for (int number = 1; number <= 4; number++)
        {
            uint id = (uint)(firstId + number - 1);
            IReadOnlyList<uint> slots = TrCatalog.GetMoveableTombEngineSlots(version, id);

            Assert.AreEqual(1, slots.Count, $"{version} moveable {id} has one slot.");
            Assert.AreEqual(family + number, TrCatalog.GetMoveableName(TRVersion.Game.TombEngine, slots[0]), $"{version} moveable {id}");
        }
    }
}
