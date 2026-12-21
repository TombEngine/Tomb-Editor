using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;

namespace TombLib.Tests.LuaProperties;

/// <summary>
/// The plain-text values that <c>objects.set-lua-properties</c> takes, read with the checks of the editors of the item properties panel: the type, the range and the entries of a
/// property. A value that is valid comes back as the Lua text that the level stores, the same text the panel would store; one that is not comes back with what is wrong.
/// </summary>
[TestClass]
public class LuaPropertyTextTests
{
    [TestMethod]
    public void ABoolIsTrueOrFalse()
    {
        Assert.AreEqual("true", Box(Define(LuaPropertyType.Bool), "True"));
        Assert.IsNotNull(Problem(Define(LuaPropertyType.Bool), "yes"));
    }

    [TestMethod]
    public void AWholeNumberIsCheckedAgainstItsRange()
    {
        LuaPropertyDefinition definition = Define(LuaPropertyType.Int, min: 0, max: 10);

        Assert.AreEqual("7", Box(definition, " 7 "));
        StringAssert.Contains(Problem(definition, "11"), "out of range");
        Assert.IsNotNull(Problem(definition, "1.5"));
    }

    [TestMethod]
    public void ANumberUsesADotAndMustBeFinite()
    {
        LuaPropertyDefinition definition = Define(LuaPropertyType.Float, min: -5, max: 5);

        Assert.AreEqual(LuaValueParser.BoxFloat(2.5f), Box(definition, "2.5"));
        Assert.IsNotNull(Problem(definition, "2,5"));
        Assert.IsNotNull(Problem(definition, "NaN"));
    }

    [TestMethod]
    public void TextIsStoredQuoted()
        => Assert.AreEqual(LuaValueParser.BoxString("a \"b\""), Box(Define(LuaPropertyType.String), "a \"b\""));

    [TestMethod]
    public void AVectorTakesPlainPartsOrItsLuaForm()
    {
        LuaPropertyDefinition definition = Define(LuaPropertyType.Vec3, min: -100, max: 100);
        string expected = LuaValueParser.BoxVec3(1, 2.5f, -3);

        Assert.AreEqual(expected, Box(definition, "1, 2.5, -3"));
        Assert.AreEqual(expected, Box(definition, expected), "The Lua form that objects.get-lua-properties answers is read back.");
        Assert.IsNotNull(Problem(definition, "1, 2"));
        StringAssert.Contains(Problem(definition, "1, 2, 300"), "out of range");
    }

    [TestMethod]
    public void ARotationIsStoredBetween0And360Degrees()
        => Assert.AreEqual(LuaValueParser.BoxRotation(270, 0, 10), Box(Define(LuaPropertyType.Rotation), "-90, 360, 370"));

    [TestMethod]
    public void AColorTakesAlphaOnlyWhenItHasOne()
    {
        LuaPropertyDefinition plain = Define(LuaPropertyType.Color);
        LuaPropertyDefinition alpha = Define(LuaPropertyType.Color);

        alpha.HasAlpha = true;

        Assert.AreEqual(LuaValueParser.BoxColor(255, 128, 0), Box(plain, "255, 128, 0"));
        Assert.IsNotNull(Problem(plain, "255, 128, 0, 10"));
        Assert.AreEqual(LuaValueParser.BoxColor(1, 2, 3, 4), Box(alpha, "1, 2, 3, 4"));
        Assert.AreEqual(LuaValueParser.BoxColor(1, 2, 3, 255), Box(alpha, "1, 2, 3"), "A color with alpha given as r, g, b is opaque.");
        Assert.IsNotNull(Problem(plain, "256, 0, 0"));
    }

    [TestMethod]
    public void ATimeHasHoursMinutesSecondsAndHundredths()
    {
        LuaPropertyDefinition definition = Define(LuaPropertyType.Time);

        Assert.AreEqual(LuaValueParser.BoxTime(1, 2, 3, 4), Box(definition, "1, 2, 3, 4"));
        Assert.IsNotNull(Problem(definition, "0, 60, 0, 0"));
        Assert.IsNotNull(Problem(definition, "0, 0, 0, 100"));
    }

    [TestMethod]
    public void AnEnumerationTakesTheNameOfAnEntryOrItsNumber()
    {
        LuaPropertyDefinition definition = Define(LuaPropertyType.Enum);

        definition.EnumValues = ["Off", "Slow", "Fast"];

        Assert.AreEqual("2", Box(definition, "fast"));
        Assert.AreEqual("1", Box(definition, "1"));
        StringAssert.Contains(Problem(definition, "3"), "Off, Slow, Fast");
    }

    [TestMethod]
    public void TheDefaultIsStoredAsNothing()
    {
        LuaPropertyDefinition definition = Define(LuaPropertyType.Int);

        definition.DefaultValue = "5";

        var wad = new LuaPropertyContainer();

        Assert.IsNull(ItemLuaProperties.StoredValue(definition, "5", null), "The default of the catalog is not stored, so the object follows it.");
        Assert.AreEqual("5", ItemLuaProperties.StoredValue(definition, "5", WadWith(wad, "6")), "Against a default of the wad the default of the catalog is a value.");
        Assert.IsNull(ItemLuaProperties.StoredValue(definition, "6", wad));
        Assert.IsNull(ItemLuaProperties.StoredValue(definition, null, null));

        var values = new LuaPropertyContainer();

        ItemLuaProperties.Set(values, definition, "9", null);
        Assert.AreEqual("9", values.GetValue("speed"));

        ItemLuaProperties.Set(values, definition, null, null);
        Assert.IsFalse(values.Contains("speed"), "Resetting a property removes it from the object.");
    }

    private static LuaPropertyContainer WadWith(LuaPropertyContainer wad, string value)
    {
        wad.SetValue("speed", value);

        return wad;
    }

    private static LuaPropertyDefinition Define(LuaPropertyType type, double min = int.MinValue, double max = int.MaxValue)
        => new() { InternalName = "speed", DisplayName = "Speed", Type = type, MinValue = min, MaxValue = max };

    private static string Box(LuaPropertyDefinition definition, string text)
    {
        Assert.IsTrue(LuaPropertyText.TryBox(definition, text, out string? boxed, out string? problem), problem);

        return boxed;
    }

    private static string Problem(LuaPropertyDefinition definition, string text)
    {
        Assert.IsFalse(LuaPropertyText.TryBox(definition, text, out _, out string? problem), $"'{text}' must be refused.");

        return problem;
    }
}
