using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Instances;

/// <summary>What "Replace object" writes into an object: the kind of object alone, or the second value beside it as well.</summary>
[TestClass]
public class ReplaceableObjectTests
{
    [TestMethod]
    [DataRow(5u, 7, true, 5u, 7, true, DisplayName = "The same slot with properties")]
    [DataRow(5u, 7, false, 5u, 0, false, DisplayName = "The same slot without properties")]
    [DataRow(6u, 7, true, 6u, 7, true, DisplayName = "Another slot with properties")]
    [DataRow(6u, 7, false, 6u, 0, true, DisplayName = "Another slot without properties")]
    [DataRow(5u, 0, true, 5u, 0, false, DisplayName = "Nothing is different")]
    public void AnItemTakesTheSlot_AndWithPropertiesTheOcb(uint slot, int ocb, bool withProperties, uint expectedSlot, int expectedOcb, bool expectedResult)
    {
        var moveable = new MoveableInstance { WadObjectId = new WadMoveableId(5) };
        var staticMesh = new StaticInstance { WadObjectId = new WadStaticId(5) };

        Assert.AreEqual(expectedResult, moveable.Replace(new MoveableInstance { WadObjectId = new WadMoveableId(slot), Ocb = (short)ocb }, withProperties));
        Assert.AreEqual(expectedResult, staticMesh.Replace(new StaticInstance { WadObjectId = new WadStaticId(slot), Ocb = (short)ocb }, withProperties));

        Assert.AreEqual(expectedSlot, moveable.WadObjectId.TypeId);
        Assert.AreEqual(expectedOcb, moveable.Ocb);
        Assert.AreEqual(expectedSlot, staticMesh.WadObjectId.TypeId);
        Assert.AreEqual(expectedOcb, staticMesh.Ocb);
    }

    [TestMethod]
    [DataRow(true, 2.0f)]
    [DataRow(false, 1.0f)]
    public void AnImportedGeometryOfTheSameModel_TakesTheScaleWithProperties(bool withProperties, float expectedScale)
    {
        var model = new ImportedGeometry();
        var geometry = new ImportedGeometryInstance { Model = model };

        Assert.AreEqual(withProperties, geometry.Replace(new ImportedGeometryInstance { Model = model, Scale = 2.0f }, withProperties));
        Assert.AreEqual(expectedScale, geometry.Scale);
    }
}
