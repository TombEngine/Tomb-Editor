using System.Text.Json;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Compares a part of a JSON answer that a document shows with the whole answer: every property of an object that the part has must be in the answer with
/// a matching value, and the answer may have more. A list with items matches when its items match items of the answer in the same order, with other items
/// between them; an empty list matches only an empty list, so a document can say that a check found nothing. Numbers match within a millionth.
/// </summary>
internal static class JsonSubset
{
    private const double Tolerance = 1e-6;

    /// <summary>
    /// Finds where an answer differs from the part of it that a document shows.
    /// </summary>
    /// <param name="expected">The part that the document shows.</param>
    /// <param name="actual">The whole answer.</param>
    /// <returns>Where and how they differ, or <see langword="null"/> when the answer holds the part.</returns>
    public static string? FindMismatch(JsonElement expected, JsonElement actual)
        => Compare(expected, actual, "$");

    private static string? Compare(JsonElement expected, JsonElement actual, string path)
    {
        return expected.ValueKind switch
        {
            JsonValueKind.Object => CompareObjects(expected, actual, path),
            JsonValueKind.Array => CompareLists(expected, actual, path),
            JsonValueKind.Number when actual.ValueKind == JsonValueKind.Number
                => Math.Abs(expected.GetDouble() - actual.GetDouble()) <= Tolerance ? null : Differs(expected, actual, path),
            _ when expected.ValueKind == actual.ValueKind && expected.GetRawText() == actual.GetRawText() => null,
            _ => Differs(expected, actual, path)
        };
    }

    private static string? CompareObjects(JsonElement expected, JsonElement actual, string path)
    {
        if (actual.ValueKind != JsonValueKind.Object)
            return Differs(expected, actual, path);

        foreach (JsonProperty property in expected.EnumerateObject())
        {
            string at = path + "." + property.Name;

            if (!actual.TryGetProperty(property.Name, out JsonElement value))
                return at + ": the answer has no such property.";

            if (Compare(property.Value, value, at) is { } mismatch)
                return mismatch;
        }

        return null;
    }

    private static string? CompareLists(JsonElement expected, JsonElement actual, string path)
    {
        if (actual.ValueKind != JsonValueKind.Array)
            return Differs(expected, actual, path);

        if (expected.GetArrayLength() == 0)
            return actual.GetArrayLength() == 0 ? null : $"{path}: the answer has {actual.GetArrayLength()} items where the document shows none: {Shorten(actual)}";

        int next = 0;
        int count = actual.GetArrayLength();

        foreach ((JsonElement item, int index) in expected.EnumerateArray().Select((item, index) => (item, index)))
        {
            while (next < count && Compare(item, actual[next], path) is not null)
                next++;

            if (next == count)
                return $"{path}[{index}]: no item of the answer after the ones matched before matches {Shorten(item)}; the answer is {Shorten(actual)}";

            next++;
        }

        return null;
    }

    private static string Differs(JsonElement expected, JsonElement actual, string path)
        => $"{path}: the document shows {Shorten(expected)}, the answer has {Shorten(actual)}.";

    private static string Shorten(JsonElement element)
    {
        string text = element.GetRawText();

        return text.Length <= 300 ? text : text[..300] + "...";
    }
}
