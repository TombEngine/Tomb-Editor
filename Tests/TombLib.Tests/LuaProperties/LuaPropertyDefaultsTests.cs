using TombLib.LuaProperties;

namespace TombLib.Tests.LuaProperties;

/// <summary>
/// The one rule of the defaults of Lua properties that the property grid, the item properties panel and <c>objects.set-lua-properties</c> share: the default is the value of the
/// wad2 object type, else the default of the catalog, else the default of the type; and a holder stores a value only when it differs from that default.
/// </summary>
[TestClass]
public class LuaPropertyDefaultsTests
{
    [TestMethod]
    public void TheDefaultOfTheWadComesFirst_ThenTheCatalog_ThenTheType()
    {
        var definition = new LuaPropertyDefinition { InternalName = "speed", DisplayName = "Speed", Type = LuaPropertyType.Int, DefaultValue = "5" };

        Assert.AreEqual("6", definition.GetEffectiveDefault("6"));
        Assert.AreEqual("5", definition.GetEffectiveDefault(null));

        definition.DefaultValue = null;

        Assert.AreEqual(LuaValueParser.GetDefaultBoxedValue(LuaPropertyType.Int), definition.GetEffectiveDefault(null));
    }

    [TestMethod]
    public void AValueIsStoredOnlyWhenItDiffersFromTheDefault()
    {
        var values = new LuaPropertyContainer();

        values.SetUnlessDefault("speed", "9", "5");
        Assert.AreEqual("9", values.GetValue("speed"));

        values.SetUnlessDefault("speed", "5", "5");
        Assert.IsFalse(values.Contains("speed"), "Going back to the default removes the value, so the holder follows the default.");

        values.SetUnlessDefault("speed", "5", "6");
        Assert.AreEqual("5", values.GetValue("speed"), "Against another default the same text is a value.");
    }
}
