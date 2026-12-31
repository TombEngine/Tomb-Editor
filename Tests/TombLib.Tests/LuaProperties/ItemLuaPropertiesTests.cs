using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;

namespace TombLib.Tests.LuaProperties;

/// <summary>What a level stores when the user sets a property of an object: the value, or nothing where it is the default of the catalog or of the wad.</summary>
[TestClass]
public class ItemLuaPropertiesTests
{
    [TestMethod]
    public void TheDefaultIsStoredAsNothing()
    {
        var definition = new LuaPropertyDefinition { InternalName = "speed", DisplayName = "Speed", Type = LuaPropertyType.Int, MinValue = int.MinValue, MaxValue = int.MaxValue, DefaultValue = "5" };
        var wad = new LuaPropertyContainer();

        wad.SetValue("speed", "6");

        Assert.IsNull(Stored(definition, "5", null), "The default of the catalog is not stored, so the object follows it.");
        Assert.AreEqual("5", Stored(definition, "5", wad), "Against a default of the wad the default of the catalog is a value.");
        Assert.IsNull(Stored(definition, "6", wad));
        Assert.IsNull(Stored(definition, null, null), "Resetting a property removes it from the object.");
        Assert.AreEqual("9", Stored(definition, "9", null));
    }

    // Sets the property on an object that has another value, and reads what is left.
    private static string? Stored(LuaPropertyDefinition definition, string? value, LuaPropertyContainer? wad)
    {
        var values = new LuaPropertyContainer();

        values.SetValue("speed", "7");
        ItemLuaProperties.Set(values, definition, value, wad);

        return values.Contains("speed") ? values.GetValue("speed") : null;
    }
}
