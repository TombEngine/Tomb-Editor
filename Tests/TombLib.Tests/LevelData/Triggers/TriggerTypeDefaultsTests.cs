using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Triggers;

/// <summary>
/// The trigger type that a new trigger on a moveable starts with (<see cref="TriggerTypeDefaults"/>): a key hole or an empty puzzle hole of any engine gets a key trigger, whatever the
/// name of its slot in the catalog of that engine.
/// </summary>
[TestClass]
public class TriggerTypeDefaultsTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "Lock 1")]
    [DataRow(TRVersion.Game.TR1X, "Lock 1")]
    [DataRow(TRVersion.Game.TR1, "Slot 1 empty")]
    [DataRow(TRVersion.Game.TR1X, "Slot 4 empty")]
    [DataRow(TRVersion.Game.TR2, "Lock 1")]
    [DataRow(TRVersion.Game.TR2, "Slot 1 empty")]
    [DataRow(TRVersion.Game.TR2X, "Lock 4")]
    [DataRow(TRVersion.Game.TR2X, "Slot 4 empty")]
    [DataRow(TRVersion.Game.TR3, "Lock 1")]
    [DataRow(TRVersion.Game.TR3, "Slot 2 empty")]
    [DataRow(TRVersion.Game.TR4, "KEY_HOLE1")]
    [DataRow(TRVersion.Game.TR4, "PUZZLE_HOLE12")]
    [DataRow(TRVersion.Game.TRNG, "KEY_HOLE3")]
    [DataRow(TRVersion.Game.TR5, "Lock 1")]
    [DataRow(TRVersion.Game.TR5, "Slot empty 1")]
    [DataRow(TRVersion.Game.TombEngine, "KEY_HOLE1")]
    [DataRow(TRVersion.Game.TombEngine, "PUZZLE_HOLE16")]
    public void AKeyHoleOrAnEmptyPuzzleHoleStartsWithAKeyTrigger(TRVersion.Game version, string name)
        => Assert.AreEqual(TriggerType.Key, TriggerTypeDefaults.OfMoveable(version, Id(version, name)));

    [TestMethod]
    [DataRow(TRVersion.Game.TR2, "Slot 1 full")]
    [DataRow(TRVersion.Game.TR4, "PUZZLE_DONE1")]
    [DataRow(TRVersion.Game.TombEngine, "PUZZLE_DONE1")]
    [DataRow(TRVersion.Game.TR4, "KEY_ITEM1")]
    [DataRow(TRVersion.Game.TombEngine, "LARA")]
    public void AFilledPuzzleHoleOrAnotherMoveableStartsWithAPlainTrigger(TRVersion.Game version, string name)
        => Assert.IsNull(TriggerTypeDefaults.OfMoveable(version, Id(version, name)));

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, "Above-water switch", TriggerType.Switch)]
    [DataRow(TRVersion.Game.TR4, "SWITCH_TYPE1", TriggerType.Switch)]
    [DataRow(TRVersion.Game.TR4, "BRIDGE_FLAT", TriggerType.Dummy)]
    [DataRow(TRVersion.Game.TR4, "BRIDGE_TILT1", TriggerType.Dummy)]
    public void ASwitchOrABridgeStartsWithItsTriggerType_ByTheNameOfItsSlot(TRVersion.Game version, string name, TriggerType expected)
        => Assert.AreEqual(expected, TriggerTypeDefaults.OfMoveable(version, Id(version, name)));

    private static uint Id(TRVersion.Game version, string name)
    {
        uint? id = TrCatalog.GetItemIndex(version, name, out bool isMoveable);

        Assert.IsTrue(id.HasValue && isMoveable, $"The catalog of {version} has the moveable {name}.");
        return id.Value;
    }
}
