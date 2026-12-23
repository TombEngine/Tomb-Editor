using TestSupport;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.Wad.Catalog;

/// <summary>
/// The setting "Remove unused objects" keeps the objects that a game makes or needs itself, although nobody places them in the level. The objects are those of TRX, tr2main and tomb3.
/// </summary>
[TestClass]
public class EssentialObjectTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR1, 10, 11, DisplayName = "The crocodile changes between its form on land and its form in water")]
    [DataRow(TRVersion.Game.TR1, 16, 17, DisplayName = "The rat changes between its form on land and its form in water")]
    [DataRow(TRVersion.Game.TR1, 20, 23, DisplayName = "The mutants hatch from the pods")]
    [DataRow(TRVersion.Game.TR1, 29, 29, DisplayName = "The skateboard comes with its rider")]
    [DataRow(TRVersion.Game.TR1, 34, 34, DisplayName = "The giant mutant hatches from a pod")]
    [DataRow(TRVersion.Game.TR1, 45, 45, DisplayName = "The head of the hammer comes with its handle")]
    [DataRow(TRVersion.Game.TR1, 133, 136, DisplayName = "The keys of TR1 in the inventory")]
    [DataRow(TRVersion.Game.TR1, 148, 149, DisplayName = "The pickups of TR1 in the inventory")]
    [DataRow(TRVersion.Game.TR2, 13, 13, DisplayName = "The armed snowmobile becomes one that Lara can ride")]
    [DataRow(TRVersion.Game.TR2, 22, 23, DisplayName = "Bartoli becomes the dragon")]
    [DataRow(TRVersion.Game.TR2, 42, 42, DisplayName = "The guard with the spear needs its statue")]
    [DataRow(TRVersion.Game.TR2, 44, 44, DisplayName = "The guard with the sword needs its statue")]
    [DataRow(TRVersion.Game.TR2, 51, 51, DisplayName = "The armed snowmobile comes with its driver")]
    [DataRow(TRVersion.Game.TR2, 178, 181, DisplayName = "The puzzle items of TR2 in the inventory")]
    [DataRow(TRVersion.Game.TR2, 197, 200, DisplayName = "The keys of TR2 in the inventory")]
    [DataRow(TRVersion.Game.TR2, 221, 221, DisplayName = "A mine leaves the pieces of the boat")]
    [DataRow(TRVersion.Game.TR3, 90, 90, DisplayName = "The dart emitters shoot darts")]
    [DataRow(TRVersion.Game.TR3, 122, 122, DisplayName = "Shiva needs its statue")]
    public void AnObjectThatTheGameMakesOrNeedsItself_IsKept(TRVersion.Game version, int firstId, int lastId)
    {
        for (int id = firstId; id <= lastId; id++)
            Assert.IsTrue(TrCatalog.IsEssential(version, (uint)id), $"{version} moveable {id} {TrCatalog.GetMoveableName(version, (uint)id)}");
    }
}
