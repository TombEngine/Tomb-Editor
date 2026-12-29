#nullable enable

using System;
using System.Globalization;

namespace TombLib.NG;

/// <summary>The three values of a trigger in a TRNG script, as the trigger window exports them and as a <c>TriggerGroup</c> command holds them.</summary>
/// <param name="Plugin">The number of the plugin that the trigger is from, or <see langword="null"/>.</param>
/// <param name="Type">The type of the trigger, the first value without its flags: <c>0x2000</c>, <c>0x4000</c>, <c>0x5000</c>, <c>0x8000</c> or <c>0x9000</c>, unless the line is wrong.</param>
/// <param name="Target">The second value.</param>
/// <param name="Timer">The third value.</param>
public readonly record struct ScriptTriggerLine(ushort? Plugin, ushort Type, ushort Target, ushort Timer)
{
    private const string FlagPrefix = "TGROUP_";

    // The first value holds the type in its highest four bits. The others are the TGROUP_ flags (TRNG structures.h).
    private const ushort TypeBits = 0xF000;

    /// <summary>
    /// Reads a line. The first value can have flags for the group, by name or as a number, before or after it: <c>TGROUP_ELSE + $2000, 96, $0</c>. They belong to the group and not to the trigger, so they are
    /// left out. A comment, the sign for a line that goes on and the commas to the values before and after the trigger do no harm.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="line">The values.</param>
    /// <returns><see langword="false"/> when the text does not hold the three values of one trigger.</returns>
    public static bool TryParse(string text, out ScriptTriggerLine line)
    {
        line = default;

        // The export with comments has a sign for a comment before the values too.
        text = text.TrimStart(' ', '\t', ';');

        int comment = text.IndexOf(';');
        string[] values = (comment < 0 ? text : text[..comment]).Trim().TrimEnd('>').Trim().Trim(',').Split(',', StringSplitOptions.TrimEntries);

        if (values.Length != 3 || !TryParseType(values[0], out ushort? plugin, out ushort type) || !TryParseNumber(values[1], out ushort target) || !TryParseNumber(values[2], out ushort timer))
            return false;

        line = new ScriptTriggerLine(plugin, type, target, timer);
        return true;
    }

    private static bool TryParseType(string value, out ushort? plugin, out ushort type)
    {
        plugin = null;
        type = 0;

        foreach (string part in value.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (part.StartsWith(FlagPrefix, StringComparison.OrdinalIgnoreCase))
                continue;

            string number = part;
            string digits = part.TrimStart('$');

            // A trigger of a plugin has the number of the plugin before the type, in one hexadecimal value.
            if (digits.Length == 6)
            {
                if (plugin is not null || !ushort.TryParse(digits[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort pluginNumber))
                    return false;

                plugin = pluginNumber;
                number = "$" + digits[2..];
            }

            if (!TryParseNumber(number, out ushort bits))
                return false;

            type |= bits;
        }

        type &= TypeBits;
        return true;
    }

    private static bool TryParseNumber(string value, out ushort number)
        => value.StartsWith('$')
            ? ushort.TryParse(value.Trim('$'), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out number)
            : ushort.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
}
