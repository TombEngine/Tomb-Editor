using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

[TestClass]
public class Wad2Tests
{
    [TestMethod]
    [DataRow(new uint[] { }, 0u)]
    [DataRow(new uint[] { 0, 1, 2 }, 3u)]
    [DataRow(new uint[] { 0, 2 }, 1u)]
    [DataRow(new uint[] { 5, 6 }, 0u)]
    public void TheFirstFreeStaticSlotHoldsNoStatic(uint[] occupied, uint free)
    {
        var wad = new Wad2();

        foreach (uint slot in occupied)
        {
            var id = new WadStaticId(slot);
            wad.Statics.Add(id, new WadStatic(id));
        }

        Assert.AreEqual(new WadStaticId(free), wad.GetFirstFreeStaticMesh());
    }
}
