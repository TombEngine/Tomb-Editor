#nullable enable

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TombLib.LevelData.Analysis.Statistics;

/// <summary>The ranges that the sample levels of a style have in the numbers of <see cref="LevelProportions"/>.</summary>
/// <param name="Levels">How many levels were measured.</param>
/// <param name="Ranges">The range of each number.</param>
public sealed record StyleNumbers(int Levels, IReadOnlyDictionary<LevelMeasure, MeasureRange> Ranges)
{
    private static readonly JsonSerializerOptions s_options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    /// <summary>Reads the numbers from their text.</summary>
    /// <param name="json">The text, as <see cref="ToJson"/> writes it.</param>
    /// <returns>The numbers.</returns>
    /// <exception cref="JsonException">The text is not one of this kind.</exception>
    public static StyleNumbers FromJson(string json)
        => JsonSerializer.Deserialize<StyleNumbers>(json, s_options) is { Ranges: not null } numbers ? numbers : throw new JsonException("The text holds no numbers of a style.");

    /// <summary>Reads the numbers from a stream of their text.</summary>
    /// <param name="stream">The stream.</param>
    /// <returns>The numbers.</returns>
    /// <exception cref="JsonException">The text is not one of this kind.</exception>
    public static StyleNumbers FromStream(Stream stream)
    {
        using var reader = new StreamReader(stream);

        return FromJson(reader.ReadToEnd());
    }

    /// <summary>Writes the numbers as text.</summary>
    /// <returns>The text.</returns>
    public string ToJson()
        => JsonSerializer.Serialize(this, s_options);
}
