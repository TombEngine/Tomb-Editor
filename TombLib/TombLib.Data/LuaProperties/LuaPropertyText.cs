#nullable enable

using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LuaProperties;

/// <summary>
/// Reads the value of a Lua property from plain text, with the checks of the editors of the property grid: the type of the property, its range and its entries. Numbers use a dot for
/// decimals; a value with several parts (a vector, a rotation, a color or a time) lists them separated by commas, and the Lua form that the level stores (<c>TEN.Vec3(1, 2, 3)</c>) is read too.
/// </summary>
public static class LuaPropertyText
{
    private static readonly CultureInfo s_invariant = CultureInfo.InvariantCulture;

    /// <summary>Describes how a value of a type is written as text.</summary>
    /// <param name="type">The type.</param>
    /// <returns>The description.</returns>
    public static string FormatOf(LuaPropertyType type)
        => type switch
        {
            LuaPropertyType.Bool => "true or false",
            LuaPropertyType.Int => "a whole number",
            LuaPropertyType.Float => "a number",
            LuaPropertyType.String => "any text, not quoted",
            LuaPropertyType.Vec2 => "x, y",
            LuaPropertyType.Vec3 => "x, y, z",
            LuaPropertyType.Rotation => "x, y, z in degrees",
            LuaPropertyType.Color => "r, g, b from 0 to 255, and a fourth number for the alpha when the property has one",
            LuaPropertyType.Time => "hours, minutes, seconds, hundredths of a second",
            LuaPropertyType.Enum => "the name of an entry, or its number from 0",
            _ => type.ToString()
        };

    /// <summary>Reads a value as the Lua text that a property stores.</summary>
    /// <param name="definition">The definition of the property.</param>
    /// <param name="text">The value as plain text.</param>
    /// <param name="boxed">The Lua text of the value, when it is valid.</param>
    /// <param name="problem">What is wrong with the value, when it is not.</param>
    /// <returns><see langword="true"/> when the value is valid for the property.</returns>
    public static bool TryBox(LuaPropertyDefinition definition, string text, [NotNullWhen(true)] out string? boxed, [NotNullWhen(false)] out string? problem)
    {
        string? value = null;

        problem = Box(definition, text, ref value);
        boxed = problem is null ? value : null;

        return boxed is not null;
    }

    // Returns what is wrong with the value, or null when the value is valid and boxed holds it.
    private static string? Box(LuaPropertyDefinition definition, string text, ref string? boxed)
    {
        string trimmed = text.Trim();

        switch (definition.Type)
        {
            case LuaPropertyType.Bool:
                if (!bool.TryParse(trimmed, out bool flag))
                    return "give true or false";

                boxed = LuaValueParser.BoxBool(flag);
                return null;

            case LuaPropertyType.Int:
                if (!int.TryParse(trimmed, NumberStyles.Integer, s_invariant, out int number))
                    return "give a whole number";

                boxed = LuaValueParser.BoxInt(number);
                return CheckRange(definition, number);

            case LuaPropertyType.Float:
                if (!TryParseNumber(trimmed, out float value))
                    return "give a number, with a dot for decimals";

                boxed = LuaValueParser.BoxFloat(value);
                return CheckRange(definition, value);

            case LuaPropertyType.String:
                boxed = LuaValueParser.BoxString(text);
                return null;

            case LuaPropertyType.Vec2:
                return BoxNumbers(definition, trimmed, LuaSyntax.Vec2TypePrefix, 2, static parts => LuaValueParser.BoxVec2(parts[0], parts[1]), ref boxed);

            case LuaPropertyType.Vec3:
                return BoxNumbers(definition, trimmed, LuaSyntax.Vec3TypePrefix, 3, static parts => LuaValueParser.BoxVec3(parts[0], parts[1], parts[2]), ref boxed);

            case LuaPropertyType.Rotation:
                return BoxRotation(trimmed, ref boxed);

            case LuaPropertyType.Color:
                return BoxColor(definition, trimmed, ref boxed);

            case LuaPropertyType.Time:
                return BoxTime(trimmed, ref boxed);

            case LuaPropertyType.Enum:
                return BoxEnum(definition, trimmed, ref boxed);

            default:
                return $"the type {definition.Type} cannot be set";
        }
    }

    private static string? BoxNumbers(LuaPropertyDefinition definition, string text, string prefix, int count, Func<float[], string> box, ref string? boxed)
    {
        if (!TryParseParts(text, prefix, count, out float[]? parts))
            return $"give {count} numbers separated by commas";

        foreach (float part in parts)
        {
            if (CheckRange(definition, part) is { } problem)
                return problem;
        }

        boxed = box(parts);
        return null;
    }

    private static string? BoxRotation(string text, ref string? boxed)
    {
        if (!TryParseParts(text, LuaSyntax.RotationTypePrefix, 3, out float[]? parts))
            return "give 3 angles in degrees separated by commas";

        // The rotation is stored between 0 and 360 degrees, as the level reads it back.
        float[] angles = [.. parts.Select(static angle => (angle % 360.0f + 360.0f) % 360.0f)];

        boxed = LuaValueParser.BoxRotation(angles[0], angles[1], angles[2]);
        return null;
    }

    private static string? BoxColor(LuaPropertyDefinition definition, string text, ref string? boxed)
    {
        string inner = Unwrap(text, LuaSyntax.ColorTypePrefix);
        string[] items = inner.Split(',');
        int count = definition.HasAlpha ? 4 : 3;

        if (items.Length != 3 && items.Length != count)
            return definition.HasAlpha ? "give r, g, b and optionally a, from 0 to 255" : "give r, g and b from 0 to 255; this color has no alpha";

        var channels = new byte[items.Length];

        for (int index = 0; index < items.Length; index++)
        {
            if (!int.TryParse(items[index].Trim(), NumberStyles.Integer, s_invariant, out int channel) || channel < 0 || channel > 255)
                return "each part of a color is a whole number from 0 to 255";

            channels[index] = (byte)channel;
        }

        boxed = definition.HasAlpha
            ? LuaValueParser.BoxColor(channels[0], channels[1], channels[2], channels.Length > 3 ? channels[3] : byte.MaxValue)
            : LuaValueParser.BoxColor(channels[0], channels[1], channels[2]);

        return null;
    }

    private static string? BoxTime(string text, ref string? boxed)
    {
        string inner = Unwrap(text, LuaSyntax.TimeTypePrefix).Replace(LuaSyntax.TableOpen, string.Empty).Replace(LuaSyntax.TableClose, string.Empty);
        string[] items = inner.Split(',');

        if (items.Length != 4)
            return "give hours, minutes, seconds and hundredths of a second separated by commas";

        int[] parts = new int[4];
        int[] limits = [int.MaxValue, 59, 59, 99];

        for (int index = 0; index < 4; index++)
        {
            if (!int.TryParse(items[index].Trim(), NumberStyles.Integer, s_invariant, out parts[index]) || parts[index] < 0 || parts[index] > limits[index])
                return "the hours are a whole number from 0, the minutes and the seconds from 0 to 59 and the hundredths from 0 to 99";
        }

        boxed = LuaValueParser.BoxTime(parts[0], parts[1], parts[2], parts[3]);
        return null;
    }

    private static string? BoxEnum(LuaPropertyDefinition definition, string text, ref string? boxed)
    {
        int index = definition.EnumValues.FindIndex(entry => string.Equals(entry, text, StringComparison.OrdinalIgnoreCase));

        if (index < 0 && int.TryParse(text, NumberStyles.Integer, s_invariant, out int number) && number >= 0 && number < definition.EnumValues.Count)
            index = number;

        if (index < 0)
            return $"give one of the entries: {string.Join(", ", definition.EnumValues)}";

        boxed = LuaValueParser.BoxInt(index);
        return null;
    }

    private static string? CheckRange(LuaPropertyDefinition definition, double value)
    {
        if (value < definition.MinValue || value > definition.MaxValue)
            return $"{value.ToString(s_invariant)} is out of range; give from {definition.MinValue.ToString(s_invariant)} to {definition.MaxValue.ToString(s_invariant)}";

        return null;
    }

    private static bool TryParseParts(string text, string prefix, int count, [NotNullWhen(true)] out float[]? parts)
    {
        string[] items = Unwrap(text, prefix).Split(',');

        parts = null;

        if (items.Length != count)
            return false;

        var values = new float[count];

        for (int index = 0; index < count; index++)
        {
            if (!TryParseNumber(items[index].Trim(), out values[index]))
                return false;
        }

        parts = values;
        return true;
    }

    private static bool TryParseNumber(string text, out float value)
        => float.TryParse(text, NumberStyles.Float, s_invariant, out value) && float.IsFinite(value);

    // The parts inside the Lua form of a value, or the text itself when it is not in that form.
    private static string Unwrap(string text, string prefix)
        => LuaValueParser.StripTypePrefix(text.Replace(" ", string.Empty), prefix);
}
