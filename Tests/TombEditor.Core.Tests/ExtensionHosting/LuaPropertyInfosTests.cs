using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LuaProperties;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What extensions read about a Lua property.
/// </summary>
[TestClass]
public sealed class LuaPropertyInfosTests
{
    [TestMethod]
    public void APropertyHasWhatItsWindowShows()
    {
        var health = new LuaPropertyDefinition
        {
            InternalName = "health", DisplayName = "Health", Type = LuaPropertyType.Int, Description = "How much it can take.", Category = "Fight", MinValue = 1, MaxValue = 32767, ReplacesOCB = true
        };

        LuaPropertyInfo read = LuaPropertyInfos.Create(health, "50");

        Assert.AreEqual(("health", "Health", "Int", "50"), (read.Name, read.Title, read.Type, read.Default));
        Assert.AreEqual(("How much it can take.", "Fight", 1.0, 32767.0, false, true), (read.Description, read.Category, read.Minimum, read.Maximum, read.HasAlpha, read.ReplacesOcb));
    }

    [TestMethod]
    public void OnlyNumbersHaveLimits_AndOnlyColorsAnAlphaValue()
    {
        foreach (LuaPropertyType type in Enum.GetValues<LuaPropertyType>())
        {
            var definition = new LuaPropertyDefinition { InternalName = "value", DisplayName = "Value", Type = type };
            LuaPropertyInfo open = LuaPropertyInfos.Create(definition, string.Empty);

            definition.MinValue = -0.5;
            definition.MaxValue = 2.5;
            definition.HasAlpha = true;

            LuaPropertyInfo limited = LuaPropertyInfos.Create(definition, string.Empty);
            bool isNumber = type is LuaPropertyType.Int or LuaPropertyType.Float or LuaPropertyType.Vec2 or LuaPropertyType.Vec3;

            Assert.AreEqual((null, null, false), (open.Minimum, open.Maximum, open.HasAlpha), type.ToString());
            Assert.AreEqual((isNumber ? -0.5 : (double?)null, isNumber ? 2.5 : null, type == LuaPropertyType.Color), (limited.Minimum, limited.Maximum, limited.HasAlpha), type.ToString());
        }
    }
}
