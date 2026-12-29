#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.ObjectProperties;
using TombLib.LuaProperties;
using TombLib.Utils;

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

        string unset = ItemLuaProperties.DefaultOf(definition, defaults);

        // The catalogs write some defaults in another way than the panel, such as 1.0 or with spaces.
        return written == unset || written == Normalize(definition, unset) ? null : written;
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
                return IsOneString(text) ? LuaValueParser.BoxString(LuaValueParser.UnboxString(text)) : null;

            default:
                return IsOneCall(definition.Type, text) ? Rewrite(definition.Type, text) : null;
        }
    }

    // The parser takes away the first and the last quotation mark, whatever is between them.
    private static bool IsOneString(string text)
    {
        for (int i = 1; i < text.Length; i++)
        {
            if (text[i] == '\\')
                i++;
            else if (text[i] == '"')
                return i == text.Length - 1;
        }

        return false;
    }

    // The parser takes 0 for what it cannot read, and cuts numbers that do not fit. So the text has to be the type with numbers in brackets, and nothing else.
    private static bool IsOneCall(LuaPropertyType type, string text)
    {
        (string prefix, int[] counts) = type switch
        {
            LuaPropertyType.Vec2 => (LuaSyntax.Vec2TypePrefix, (int[])[2]),
            LuaPropertyType.Vec3 => (LuaSyntax.Vec3TypePrefix, [3]),
            LuaPropertyType.Rotation => (LuaSyntax.RotationTypePrefix, [3]),
            LuaPropertyType.Color => (LuaSyntax.ColorTypePrefix, [3, 4]),
            _ => (LuaSyntax.TimeTypePrefix, [4])
        };

        if (!TryUnwrap(text, prefix + LuaSyntax.BracketOpen, LuaSyntax.BracketClose, out string arguments)
            || (type == LuaPropertyType.Time && !TryUnwrap(arguments.Trim(), LuaSyntax.TableOpen, LuaSyntax.TableClose, out arguments)))
        {
            return false;
        }

        string[] numbers = arguments.Split(LuaSyntax.Separator);

        return counts.Contains(numbers.Length)
            && Array.TrueForAll(numbers, part => double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && IsKept(type, number));
    }

    private static bool TryUnwrap(string text, string start, string end, out string content)
    {
        bool isWrapped = text.Length >= start.Length + end.Length && text.StartsWith(start, StringComparison.Ordinal) && text.EndsWith(end, StringComparison.Ordinal);

        content = isWrapped ? text[start.Length..^end.Length] : string.Empty;

        return isWrapped;
    }

    // A color has whole numbers of a byte. The parser reads the parts of a time as floating-point numbers too, which hold any whole number up to this size.
    private static bool IsKept(LuaPropertyType type, double number) => type switch
    {
        LuaPropertyType.Color => number is >= byte.MinValue and <= byte.MaxValue && double.IsInteger(number),
        LuaPropertyType.Time => Math.Abs(number) <= 1 << 24 && double.IsInteger(number),
        _ => float.IsFinite((float)number)
    };

    private static string Rewrite(LuaPropertyType type, string text) => LuaValueParser.BoxByType(type, type switch
    {
        LuaPropertyType.Vec2 => LuaValueParser.UnboxVec2(text),
        LuaPropertyType.Vec3 => LuaValueParser.UnboxVec3(text),
        LuaPropertyType.Rotation => LuaValueParser.UnboxRotation(text),
        LuaPropertyType.Color => LuaValueParser.UnboxColor(text),
        _ => LuaValueParser.UnboxTime(text)
    });
}
