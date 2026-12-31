using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Wad.Catalog;

namespace TombLib.Tests.LevelData.Engines;

/// <summary>The slots of a wad that the editor looks up by their number, against the names that the catalogs give them.</summary>
[TestClass]
public class WadRulesTests
{
    [ClassInitialize]
    public static void LoadCatalogs(TestContext _)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, "Skybox")]
    [DataRow(TRVersion.Game.TR4, "HORIZON")]
    [DataRow(TRVersion.Game.TR5, "Horizon")]
    [DataRow(TRVersion.Game.TRNG, "HORIZON")]
    public void TheHorizonIsTheObjectThatTheCatalogCallsSo(TRVersion.Game version, string name)
    {
        uint? slot = EngineSpec.Of(version).Wads.HorizonSlot;

        Assert.IsNotNull(slot);
        Assert.AreEqual(name, TrCatalog.GetMoveableName(version, slot.Value));
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void TheObjectsWithACollisionInTheEngineAreThoseThatTheCatalogCallsSo(TRVersion.Game version)
    {
        WadRules rules = EngineSpec.Of(version).Wads;

        Assert.AreEqual("FIREROPE ANIMATING12 ANIMATING13 ANIMATING14 ANIMATING15 ANIMATING16", NamesOf(rules.SlotsWithoutCollision));
        Assert.AreEqual("TURN_SWITCH", NamesOf(rules.SlotsWithFixedWidth));

        string NamesOf(IEnumerable<uint> slots)
            => string.Join(' ', slots.Select(slot => TrCatalog.GetMoveableName(version, slot)));
    }
}
