#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>
/// Reads the fog of a level from the game flow of Tomb Engine, <c>Gameflow.lua</c>. The script is not run: a level is a name that the script gives a <c>levelFile</c>, and its fog is read when it is
/// written as <c>name.fog = Flow.Fog(Color.new(red, green, blue), start, end)</c> with plain numbers. The level can still change its fog while it is played.
/// </summary>
internal static class TombEngineGameFlowFog
{
    /// <summary>Reads the fog.</summary>
    /// <param name="text">The script.</param>
    /// <param name="query">The level.</param>
    public static LevelFog Read(string text, LevelFogQuery query)
    {
        List<LuaToken> tokens = LuaScanner.Scan(text);
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var fogs = new Dictionary<string, LevelFog>(StringComparer.Ordinal);
        LevelFog found = new() { Source = LevelFogSource.NoLevel };

        for (int i = 0; i < tokens.Count; i++)
        {
            // A name inside of another expression, such as a.b, is no level.
            if (tokens[i].Kind != LuaTokenKind.Name || (i > 0 && tokens[i - 1].Text is "." or ":"))
                continue;

            string name = tokens[i].Text;

            // The name stands for another level from here on.
            if (IsAt(tokens, i + 1, "=") && !IsAt(tokens, i + 2, "="))
            {
                files.Remove(name);
                fogs.Remove(name);
                continue;
            }

            if (!IsAt(tokens, i + 1, "."))
                continue;

            if (IsAt(tokens, i + 2, "levelFile", "=") && i + 4 < tokens.Count)
                files[name] = tokens[i + 4].Text;
            else if (IsAt(tokens, i + 2, "fog", "="))
                fogs[name] = ReadFog(tokens, i + 4);
            else if (IsAt(tokens, i + 2, "fog", "."))
                fogs[name] = new LevelFog { Source = LevelFogSource.NotPlain };
            else
                continue;

            if (files.TryGetValue(name, out string? file) && query.IsNamedBy(file))
                found = fogs.GetValueOrDefault(name) ?? new LevelFog { Source = LevelFogSource.Script };
        }

        return found;
    }

    private static LevelFog ReadFog(List<LuaToken> tokens, int position)
    {
        Span<float> color = stackalloc float[3];
        Span<float> range = stackalloc float[2];

        bool isPlain = SkipCall(tokens, ref position, "Fog") && SkipCall(tokens, ref position, "Color")
            && ReadNumbers(tokens, ref position, color) && SkipAlpha(tokens, ref position) && Skip(tokens, ref position, ")") && Skip(tokens, ref position, ",")
            && ReadNumbers(tokens, ref position, range) && Skip(tokens, ref position, ")");

        if (!isPlain)
            return new LevelFog { Source = LevelFogSource.NotPlain };

        // The game draws no fog that ends at the camera.
        return range[1] > 0.0f
            ? new LevelFog { Source = LevelFogSource.Script, Color = Vector3.Clamp(new Vector3(color) / 255.0f, Vector3.Zero, Vector3.One), Range = (range[0], range[1]) }
            : new LevelFog { Source = LevelFogSource.Script };
    }

    // Skips the start of a call such as TEN.Flow.Fog( or Color.new(.
    private static bool SkipCall(List<LuaToken> tokens, ref int position, string type)
    {
        foreach (string module in new[] { "TEN", "Flow" })
        {
            if (IsAt(tokens, position, module, "."))
                position += 2;
        }

        if (!Skip(tokens, ref position, type))
            return false;

        if (IsAt(tokens, position, ".", "new"))
            position += 2;

        return Skip(tokens, ref position, "(");
    }

    // A color can have a fourth number, which the fog does not use.
    private static bool SkipAlpha(List<LuaToken> tokens, ref int position)
        => !Skip(tokens, ref position, ",") || ReadNumbers(tokens, ref position, stackalloc float[1]);

    // Reads numbers with commas between them.
    private static bool ReadNumbers(List<LuaToken> tokens, ref int position, Span<float> numbers)
    {
        for (int i = 0; i < numbers.Length; i++)
        {
            if (i > 0 && !Skip(tokens, ref position, ","))
                return false;

            float sign = Skip(tokens, ref position, "-") ? -1.0f : 1.0f;

            if (position >= tokens.Count || tokens[position].Kind != LuaTokenKind.Other
                || !float.TryParse(tokens[position].Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }

            numbers[i] *= sign;
            position++;
        }

        return true;
    }

    private static bool Skip(List<LuaToken> tokens, ref int position, string text)
    {
        if (!IsAt(tokens, position, text))
            return false;

        position++;
        return true;
    }

    private static bool IsAt(List<LuaToken> tokens, int position, params string[] texts)
    {
        foreach (string text in texts)
        {
            if (position >= tokens.Count || tokens[position].Kind is not (LuaTokenKind.Name or LuaTokenKind.Punctuation) || tokens[position].Text != text)
                return false;

            position++;
        }

        return true;
    }
}
