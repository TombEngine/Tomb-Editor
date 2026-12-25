using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData.Instances;

/// <summary>A copy of an object has its own Lua properties, however it is made: with the clipboard, by stamping, or with its group or room.</summary>
[TestClass]
public class ObjectCopyTests
{
    private const string Property = "Health";

    [TestMethod]
    public void AChangedPropertyOfACopiedMoveable_LeavesTheOriginal()
    {
        var original = new MoveableInstance();
        original.LuaProperties.SetValue(Property, "10");

        var copy = (MoveableInstance)original.Clone();
        Assert.AreEqual("10", copy.LuaProperties.GetValue(Property));

        copy.LuaProperties.SetValue(Property, "20");
        Assert.AreEqual("10", original.LuaProperties.GetValue(Property));
    }

    [TestMethod]
    public void AChangedPropertyOfACopiedStatic_LeavesTheOriginal()
    {
        var original = new StaticInstance();
        original.LuaProperties.SetValue(Property, "10");

        var copy = (StaticInstance)original.Clone();
        Assert.AreEqual("10", copy.LuaProperties.GetValue(Property));

        copy.LuaProperties.SetValue(Property, "20");
        Assert.AreEqual("10", original.LuaProperties.GetValue(Property));
    }
}
