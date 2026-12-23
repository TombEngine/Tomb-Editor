using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData;

[TestClass]
public sealed class AutoStaticMeshMergeEntryTests
{
    [TestMethod]
    public void AStaticMeshThatNoWadHas_IsNamedAfterItsSlot()
    {
        var settings = new LevelSettings { GameVersion = TRVersion.Game.TombEngine };
        var entry = new AutoStaticMeshMergeEntry(12, true, false, false, false, settings);

        Assert.AreEqual(new WadStaticId(12).ToString(TRVersion.Game.TombEngine), entry.StaticMesh);

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        var id = new WadStaticId(12);

        wad.Statics.Add(id, new WadStatic(id));
        settings.Wads.Add(InMemoryWad.Create(wad));

        Assert.AreEqual(wad.Statics[id].ToString(TRVersion.Game.TombEngine), entry.StaticMesh);
    }
}
