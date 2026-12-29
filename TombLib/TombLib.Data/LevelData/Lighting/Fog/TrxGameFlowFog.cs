#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>Reads the fog of a level from a game flow of TRX, <c>gameflow.json5</c>. A level has the values of its own entry, then the ones of the whole file, then the defaults of the engine.</summary>
internal static class TrxGameFlowFog
{
    // Each of these holds levels or, for the title, is one.
    private static readonly string[] s_levels = ["levels", "title", "cutscenes", "demos"];

    /// <summary>Reads the fog.</summary>
    /// <param name="text">The content of the file.</param>
    /// <param name="query">The level.</param>
    public static LevelFog Read(string text, LevelFogQuery query)
    {
        if (Json5Scanner.Parse(text) is not { Kind: Json5Kind.Object } root || IsForAnotherEngine(root, query))
            return LevelFog.Unknown;

        if (FindLevels(root).FirstOrDefault(entry => GetPaths(entry).Any(query.IsNamedBy)) is not { } level)
            return new LevelFog { Source = LevelFogSource.NoLevel };

        DistanceFog fog = query.Rules.DefaultDistance ?? default;

        if (!TryReadNumber(Find("fog_start"), fog.Start, out float start) || !TryReadNumber(Find("fog_end"), fog.End, out float end) || !TryReadColor(Find("fog_color"), out Vector3? color))
            return new LevelFog { Source = LevelFogSource.NotPlain };

        return new LevelFog { Source = LevelFogSource.Script, Color = color, Range = (Math.Min(start, end), end) };

        Json5Node? Find(string name)
            => (level.Find(name) ?? root.Find(name))?.Value;
    }

    // One folder can hold the game flows of several games, whose levels may have the same names.
    private static bool IsForAnotherEngine(Json5Node root, LevelFogQuery query)
        => root.Find("engine")?.Value is { } engine && int.TryParse(engine.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int game) && game != query.Rules.ScriptGame;

    private static IEnumerable<Json5Node> FindLevels(Json5Node root)
        => s_levels.Select(name => root.Find(name)?.Value).OfType<Json5Node>().SelectMany(static node => node.Kind == Json5Kind.Array ? node.Items : [node]);

    // A path can be a list of files, of which the game takes the first one that is there.
    private static IEnumerable<string> GetPaths(Json5Node level)
        => level.Find("path")?.Value is { } path ? (path.Kind == Json5Kind.Array ? path.Items : [path]).Select(static item => item.Text) : [];

    private static bool TryReadNumber(Json5Node? node, float fallback, out float value)
    {
        value = fallback;
        return node is null || (node.Kind == Json5Kind.Literal && float.TryParse(node.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value));
    }

    // A color is three numbers from 0 to 1, or a text such as "#80FF00".
    private static bool TryReadColor(Json5Node? node, out Vector3? color)
    {
        color = null;

        if (node is null)
            return true;

        if (node.Kind == Json5Kind.String && node.Text.TrimStart('#') is { Length: 6 } digits && int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value))
        {
            color = new Vector3(value >> 16, (value >> 8) & 0xFF, value & 0xFF) / 255.0f;
            return true;
        }

        if (node.Kind != Json5Kind.Array || node.Items.Count != 3)
            return false;

        Vector3 numbers = default;

        for (int i = 0; i < 3; i++)
        {
            if (!TryReadNumber(node.Items[i], 0.0f, out float number) || number is < 0.0f or > 1.0f)
                return false;

            numbers[i] = number;
        }

        color = numbers;
        return true;
    }
}
