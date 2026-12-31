using TombLib.LuaProperties;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Makes the records of Lua properties that the extensions of all programs read.
/// </summary>
public static class LuaPropertyInfos
{
    /// <summary>Describes a property.</summary>
    /// <param name="definition">What the catalog says about it.</param>
    /// <param name="defaultValue">The value of an object that has none of its own.</param>
    /// <returns>The description.</returns>
    public static LuaPropertyInfo Create(LuaPropertyDefinition definition, string defaultValue)
    {
        bool hasLimits = definition.Type is LuaPropertyType.Int or LuaPropertyType.Float or LuaPropertyType.Vec2 or LuaPropertyType.Vec3;

        // Without a limit in the catalog, the definition has that of a whole number.
        return new LuaPropertyInfo(definition.InternalName, definition.DisplayName, definition.Type.ToString(), defaultValue)
        {
            Choices = [.. definition.EnumValues],
            Description = definition.Description ?? string.Empty,
            Category = definition.Category ?? string.Empty,
            Minimum = hasLimits && definition.MinValue > int.MinValue ? definition.MinValue : null,
            Maximum = hasLimits && definition.MaxValue < int.MaxValue ? definition.MaxValue : null,
            HasAlpha = definition.Type == LuaPropertyType.Color && definition.HasAlpha,
            ReplacesOcb = definition.ReplacesOCB
        };
    }
}
