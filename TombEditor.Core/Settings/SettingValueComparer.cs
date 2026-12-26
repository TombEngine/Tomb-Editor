using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TombEditor.Settings;

/// <summary>
/// Compares two values of a setting as the settings file would hold them, so a list or a record that is a new instance with the same content is equal.
/// </summary>
internal static class SettingValueComparer
{
    // The options of the settings service for the values: an enum is its name.
    private static readonly JsonSerializerOptions s_options = new() { Converters = { new JsonStringEnumConverter() } };

    /// <summary>
    /// Tells whether two values of one setting are the same.
    /// </summary>
    /// <param name="left">A value.</param>
    /// <param name="right">The other value.</param>
    /// <returns>Whether they are equal or would be written alike.</returns>
    public static bool AreEqual(object? left, object? right)
    {
        if (left is null || right is null)
            return left is null && right is null;

        // A dictionary is written in the order of its keys, which a file and a configuration can give differently.
        if (left is IReadOnlyDictionary<string, WindowPlacement> leftPlaces && right is IReadOnlyDictionary<string, WindowPlacement> rightPlaces)
            return leftPlaces.Count == rightPlaces.Count && leftPlaces.All(pair => rightPlaces.TryGetValue(pair.Key, out WindowPlacement? other) && Equals(pair.Value, other));

        return left.Equals(right) || string.Equals(JsonSerializer.Serialize(left, left.GetType(), s_options), JsonSerializer.Serialize(right, right.GetType(), s_options), StringComparison.Ordinal);
    }
}
