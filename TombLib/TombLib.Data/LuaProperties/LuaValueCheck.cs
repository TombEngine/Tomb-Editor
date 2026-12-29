#nullable enable

using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TombLib.Utils;

namespace TombLib.LuaProperties;

/// <summary>
/// Checks Lua values that do not come from the editors. <see cref="LuaValueParser"/> takes a default for what it cannot read, and the scripts of a level hold the text as it is, so a value from
/// elsewhere must be exactly what an editor could have written, and Lua must know it.
/// </summary>
public static partial class LuaValueCheck
{
    /// <summary>Brings a value into the form in which the editors write it.</summary>
    /// <param name="definition">The definition of the property.</param>
    /// <param name="value">The value, as Lua writes it. Spaces around the numbers do not matter.</param>
    /// <returns>The value for the property, or <see langword="null"/> when it is not one of the type, or not in the range of the property.</returns>
    public static string? Normalize(LuaPropertyDefinition definition, string value)
    {
        string text = value.Trim();

        if (text.Any(char.IsControl))
            return null;

        return definition.Type switch
        {
            LuaPropertyType.Bool => bool.TryParse(text, out bool isSet) ? LuaValueParser.BoxBool(isSet) : null,
            LuaPropertyType.Int => ReadWhole(text, definition.MinValue, definition.MaxValue) is { } whole ? LuaValueParser.BoxInt(whole) : null,
            LuaPropertyType.Enum => ReadWhole(text, 0, definition.EnumValues.Count - 1) is { } entry ? LuaValueParser.BoxInt(entry) : null,
            LuaPropertyType.Float => ReadNumber(text, definition.MinValue, definition.MaxValue) is { } number ? LuaValueParser.BoxFloat(number) : null,
            LuaPropertyType.String => QuotedPattern().IsMatch(text) ? LuaValueParser.BoxString(LuaValueParser.UnboxString(text)) : null,
            LuaPropertyType.Vec2 => ReadAll(GetParts(text, LuaSyntax.Vec2TypePrefix), 2, part => ReadNumber(part, definition.MinValue, definition.MaxValue)) is [var x, var y] ? LuaValueParser.BoxVec2(x, y) : null,
            LuaPropertyType.Vec3 => ReadAll(GetParts(text, LuaSyntax.Vec3TypePrefix), 3, part => ReadNumber(part, definition.MinValue, definition.MaxValue)) is [var x, var y, var z]
                ? LuaValueParser.BoxVec3(x, y, z)
                : null,
            LuaPropertyType.Rotation => ReadAll(GetParts(text, LuaSyntax.RotationTypePrefix), 3, static part => ReadNumber(part, float.MinValue, float.MaxValue)) is not null
                ? LuaValueParser.BoxByType(LuaPropertyType.Rotation, LuaValueParser.UnboxRotation(text))
                : null,
            LuaPropertyType.Color => NormalizeColor(text, definition.HasAlpha),
            LuaPropertyType.Time => NormalizeTime(text),
            _ => null
        };
    }

    private static string? NormalizeColor(string text, bool hasAlpha)
    {
        string[]? parts = GetParts(text, LuaSyntax.ColorTypePrefix);

        if (parts?.Length is not (3 or 4) || ReadAll(parts, parts.Length, static part => ReadWhole(part, byte.MinValue, byte.MaxValue)) is not { } numbers)
            return null;

        int alpha = numbers.Length > 3 ? numbers[3] : byte.MaxValue;

        // The editors show no alpha for the other colors, so one that is not full would be there unseen.
        if (!hasAlpha && alpha != byte.MaxValue)
            return null;

        return LuaValueParser.BoxColor((byte)numbers[0], (byte)numbers[1], (byte)numbers[2], hasAlpha ? (byte)alpha : null);
    }

    private static string? NormalizeTime(string text)
    {
        string? table = GetInside(text, LuaSyntax.TimeTypePrefix + LuaSyntax.BracketOpen, LuaSyntax.BracketClose)?.Trim();
        string[]? parts = table is null ? null : GetInside(table, LuaSyntax.TableOpen, LuaSyntax.TableClose)?.Split(LuaSyntax.Separator);

        return ReadAll(parts, 4, static part => ReadWhole(part, 0, int.MaxValue)) is [var hours, var minutes, var seconds, var centiseconds]
            ? LuaValueParser.BoxTime(hours, minutes, seconds, centiseconds)
            : null;
    }

    private static string[]? GetParts(string text, string type)
        => GetInside(text, type + LuaSyntax.BracketOpen, LuaSyntax.BracketClose)?.Split(LuaSyntax.Separator);

    private static string? GetInside(string text, string start, string end)
        => text.Length >= start.Length + end.Length && text.StartsWith(start, StringComparison.Ordinal) && text.EndsWith(end, StringComparison.Ordinal) ? text[start.Length..^end.Length] : null;

    private static T[]? ReadAll<T>(string[]? parts, int count, Func<string, T?> read)
        where T : struct
    {
        T?[] numbers = parts?.Length == count ? Array.ConvertAll(parts, part => read(part)) : [];

        return numbers.Length > 0 && numbers.All(static number => number.HasValue) ? Array.ConvertAll(numbers, static number => number!.Value) : null;
    }

    private static int? ReadWhole(string text, double minimum, double maximum)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && number >= minimum && number <= maximum ? number : null;

    private static float? ReadNumber(string text, double minimum, double maximum)
        => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number) && number >= minimum && number <= maximum ? number : null;

    // One string from the first quote to the last. After a backslash comes what Lua 5.4 knows: a letter, a quote or another backslash, the number of a byte in two hexadecimal or up to three decimal
    // digits, or the number of a character of at most 31 bits.
    [GeneratedRegex("""\A"(?:[^"\\]|\\(?:[abfnrtvz\\"']|x[0-9A-Fa-f]{2}|[0-9]{1,2}(?![0-9])|[01][0-9]{2}|2[0-4][0-9]|25[0-5]|u\{0*(?:[0-7][0-9A-Fa-f]{7}|[0-9A-Fa-f]{1,7})\}))*"\z""")]
    private static partial Regex QuotedPattern();
}
