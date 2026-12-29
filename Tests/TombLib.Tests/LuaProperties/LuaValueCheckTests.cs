using TombLib.LuaProperties;

namespace TombLib.Tests.LuaProperties;

/// <summary>
/// Which values from outside the editors a property takes, and in which form.
/// </summary>
[TestClass]
public class LuaValueCheckTests
{
    [TestMethod]
    [DataRow(LuaPropertyType.Bool, " True ", "true")]
    [DataRow(LuaPropertyType.Int, "-7", "-7")]
    [DataRow(LuaPropertyType.Enum, "1", "1")]
    [DataRow(LuaPropertyType.Float, "0.50", "0.5")]
    [DataRow(LuaPropertyType.String, "\"a \\\"b\\\" it's\"", "\"a \\\"b\\\" it\\'s\"")]
    [DataRow(LuaPropertyType.String, "\"C:\\\\\"", "\"C:\\\\\"")]
    [DataRow(LuaPropertyType.String, "\"\"", "\"\"")]
    [DataRow(LuaPropertyType.String, @"""\a\b\f\n\r\t\v\z  end""", @"""\a\b\f\n\r\t\v\z  end""")]
    [DataRow(LuaPropertyType.String, @"""\x4F\xff\0\65a\0651\255""", @"""\x4F\xff\0\65a\0651\255""")]
    [DataRow(LuaPropertyType.String, @"""\u{0}\u{20aC}\u{0007FFFFFFF}""", @"""\u{0}\u{20aC}\u{0007FFFFFFF}""")]
    [DataRow(LuaPropertyType.Vec2, "TEN.Vec2(1, 2.5)", "TEN.Vec2(1,2.5)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3( 1 ,2,-3 )", "TEN.Vec3(1,2,-3)")]
    [DataRow(LuaPropertyType.Rotation, "TEN.Rotation(-90,0,370)", "TEN.Rotation(270,0,10)")]
    [DataRow(LuaPropertyType.Color, "TEN.Color(1,2,255)", "TEN.Color(1,2,255)")]
    [DataRow(LuaPropertyType.Color, "TEN.Color(1,2,3,255)", "TEN.Color(1,2,3)")]
    [DataRow(LuaPropertyType.Time, "TEN.Time({1, 2, 3, 4})", "TEN.Time({1,2,3,4})")]
    public void AValueGetsTheFormOfTheEditors(LuaPropertyType type, string value, string expected)
    {
        string? written = LuaValueCheck.Normalize(Create(type), value);

        Assert.AreEqual(expected, written);
        Assert.AreEqual(expected, LuaValueCheck.Normalize(Create(type), expected), "What an editor writes stays as it is.");
        Assert.IsTrue(LuaValueParser.ValidateBoxedValue(type, expected));
    }

    [TestMethod]
    [DataRow(LuaPropertyType.Bool, "1")]
    [DataRow(LuaPropertyType.Bool, "nil")]
    [DataRow(LuaPropertyType.Int, "1.5")]
    [DataRow(LuaPropertyType.Int, "101")]
    [DataRow(LuaPropertyType.Enum, "2")]
    [DataRow(LuaPropertyType.Enum, "-1")]
    [DataRow(LuaPropertyType.Float, "1e99")]
    [DataRow(LuaPropertyType.Float, "NaN")]
    [DataRow(LuaPropertyType.Float, "1,5")]
    [DataRow(LuaPropertyType.String, "plain")]
    [DataRow(LuaPropertyType.String, "\"")]
    [DataRow(LuaPropertyType.String, "\"a\" .. \"b\"")]
    [DataRow(LuaPropertyType.String, "\"a\\\"")]
    [DataRow(LuaPropertyType.String, "\"a\nb\"")]
    [DataRow(LuaPropertyType.String, @"""C:\qx""")]
    [DataRow(LuaPropertyType.String, @"""\N""")]
    [DataRow(LuaPropertyType.String, @"""\256""")]
    [DataRow(LuaPropertyType.String, @"""\999""")]
    [DataRow(LuaPropertyType.String, @"""\x0""")]
    [DataRow(LuaPropertyType.String, @"""\x0g""")]
    [DataRow(LuaPropertyType.String, @"""\X41""")]
    [DataRow(LuaPropertyType.String, @"""\u0041""")]
    [DataRow(LuaPropertyType.String, @"""\u{}""")]
    [DataRow(LuaPropertyType.String, @"""\u{41""")]
    [DataRow(LuaPropertyType.String, @"""\u{80000000}""")]
    [DataRow(LuaPropertyType.Vec2, "TEN.Vec2(1,2,3)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3 (1,2,3)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3) * 2")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,3) + TEN.Vec3(1,2,3)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3(1,2,101)")]
    [DataRow(LuaPropertyType.Vec3, "TEN.Vec3((1,2,3))")]
    [DataRow(LuaPropertyType.Rotation, "TEN.Vec3(1,2,3)")]
    [DataRow(LuaPropertyType.Color, "TEN.Color(300,0,0)")]
    [DataRow(LuaPropertyType.Color, "TEN.Color(1.5,0,0)")]
    [DataRow(LuaPropertyType.Color, "TEN.Color(1,2,3,40)")]
    [DataRow(LuaPropertyType.Time, "TEN.Time{1,2,3,4}")]
    [DataRow(LuaPropertyType.Time, "TEN.Time(1,2,3,4)")]
    [DataRow(LuaPropertyType.Time, "TEN.Time({1,2,3,-4})")]
    [DataRow(LuaPropertyType.Time, "TEN.Time({1,2,3})")]
    public void WhatCannotBeReadExactly_IsNoValue(LuaPropertyType type, string value)
        => Assert.IsNull(LuaValueCheck.Normalize(Create(type), value));

    [TestMethod]
    public void AColorWithAlpha_AlwaysHasIt()
    {
        LuaPropertyDefinition definition = Create(LuaPropertyType.Color);
        definition.HasAlpha = true;

        Assert.AreEqual("TEN.Color(1,2,3,40)", LuaValueCheck.Normalize(definition, "TEN.Color(1,2,3,40)"));
        Assert.AreEqual("TEN.Color(1,2,3,255)", LuaValueCheck.Normalize(definition, "TEN.Color(1,2,3)"));
    }

    private static LuaPropertyDefinition Create(LuaPropertyType type)
        => new() { InternalName = "value", DisplayName = "Value", Type = type, MinValue = -100, MaxValue = 100, EnumValues = ["One", "Two"] };
}
