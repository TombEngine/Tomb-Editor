#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Checks the Lua properties that an edit gives to a moveable or a static mesh, and brings their values into the form in which the panel of the editor writes them.
/// </summary>
/// <param name="refusals">Says why a change is refused.</param>
internal sealed class ItemPropertyCheck(LevelEditRefusals refusals)
{
    /// <summary>Checks the properties.</summary>
    /// <param name="properties">The values by name.</param>
    /// <param name="item">The object, with the slot that it has after the edit, or <see langword="null"/> for one of another kind.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The values to write, <see langword="null"/> for each that is the default.</returns>
    /// <exception cref="LevelEditRefusedException">The object does not have one of them, or a value is not of its type.</exception>
    public IReadOnlyDictionary<string, string?> Check(IReadOnlyDictionary<string, string?> properties, ItemInstance? item, LevelSettings settings)
    {
        if (item is null || !settings.Engine.Objects.HasLuaProperties)
            throw refusals.Create("NoLuaProperties");

        List<LuaPropertyDefinition> definitions = ItemLuaProperties.Definitions(item, settings);
        LuaPropertyContainer? defaults = ItemLuaProperties.WadDefaults(item, settings);

        return properties.ToDictionary(static entry => entry.Key, entry => entry.Value is { } value ? Check(entry.Key, value, definitions, defaults) : null);
    }

    private string? Check(string name, string value, List<LuaPropertyDefinition> definitions, LuaPropertyContainer? defaults)
    {
        LuaPropertyDefinition definition = definitions.Find(known => known.InternalName == name) ?? throw refusals.Create("NoLuaProperty", name);
        string written = Normalize(definition, value) ?? throw refusals.Create("LuaPropertyValue", name, value);

        return written == ItemLuaProperties.DefaultOf(definition, defaults) ? null : written;
    }

    // The scripts of the level hold the text as it is, so only what the panel could have written gets there.
    private static string? Normalize(LuaPropertyDefinition definition, string value)
    {
        string text = value.Trim();

        if (text.Any(char.IsControl) || !LuaValueParser.ValidateBoxedValue(definition.Type, text))
            return null;

        switch (definition.Type)
        {
            case LuaPropertyType.Bool:
                return bool.TryParse(text, out bool isSet) ? LuaValueParser.BoxBool(isSet) : null;

            case LuaPropertyType.Int:
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int whole) && whole >= definition.MinValue && whole <= definition.MaxValue ? LuaValueParser.BoxInt(whole) : null;

            case LuaPropertyType.Enum:
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int entry) && entry < definition.EnumValues.Count ? LuaValueParser.BoxInt(entry) : null;

            case LuaPropertyType.Float:
                return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && number >= definition.MinValue && number <= definition.MaxValue ? LuaValueParser.BoxFloat(number) : null;

            case LuaPropertyType.String:
                return text.Length > 1 ? LuaValueParser.BoxString(LuaValueParser.UnboxString(text)) : null;

            default:
                return HasNumbers(definition.Type, text) ? Rewrite(definition.Type, text) : null;
        }
    }

    // The parser takes 0 for what it cannot read, so the numbers are looked at first.
    private static bool HasNumbers(LuaPropertyType type, string text)
    {
        int start = text.IndexOfAny(['(', '{']);
        int end = text.LastIndexOfAny([')', '}']);

        if (start < 0 || end < start)
            return false;

        string[] parts = text[start..(end + 1)].Trim('(', ')', '{', '}', ' ').Split(',');

        bool isCount = type switch
        {
            LuaPropertyType.Vec2 => parts.Length == 2,
            LuaPropertyType.Color => parts.Length is 3 or 4,
            LuaPropertyType.Time => parts.Length == 4,
            _ => parts.Length == 3
        };

        return isCount && parts.All(static part => float.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number));
    }

    private static string Rewrite(LuaPropertyType type, string text) => LuaValueParser.BoxByType(type, type switch
    {
        LuaPropertyType.Vec2 => LuaValueParser.UnboxVec2(text),
        LuaPropertyType.Vec3 => LuaValueParser.UnboxVec3(text),
        LuaPropertyType.Rotation => LuaValueParser.UnboxRotation(text),
        LuaPropertyType.Color => LuaValueParser.UnboxColor(text),
        _ => LuaValueParser.UnboxTime(text)
    });
}
