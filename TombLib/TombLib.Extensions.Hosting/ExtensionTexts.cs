using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Reads the texts of one extension from the files of its folder <c>Texts</c>.
/// </summary>
/// <param name="folder">The full path of the folder of the extension.</param>
/// <param name="getLanguage">Gets the tag of the language of the program.</param>
internal sealed class ExtensionTexts(string folder, Func<string?> getLanguage) : IExtensionTexts
{
    private const string FallbackLanguage = "en";

    // The files are read at the first text, so an extension without texts needs none. The language of the program stays the same until its next start.
    private readonly Lazy<IReadOnlyDictionary<string, string>> _texts = new(() => ReadAll(Path.Combine(folder, "Texts"), getLanguage()));

    /// <inheritdoc />
    public string this[string key] => _texts.Value.GetValueOrDefault(key, key);

    /// <inheritdoc />
    public string Format(string key, params object[] values)
        => string.Format(CultureInfo.CurrentCulture, this[key], values);

    // From the fallback to the exact language, so a text of "de-AT" wins over the one of "de".
    private static IReadOnlyDictionary<string, string> ReadAll(string folder, string? language)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (string tag in new[] { FallbackLanguage, language?.Split('-')[0], language }.OfType<string>())
        {
            string file = Path.Combine(folder, tag.ToLowerInvariant() + ".json");

            if (!File.Exists(file))
                continue;

            foreach ((string key, string text) in Read(file))
                texts[key] = text;
        }

        return texts;
    }

    private static Dictionary<string, string> Read(string file)
    {
        try
        {
            using FileStream stream = File.OpenRead(file);

            return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Texts/{Path.GetFileName(file)} is damaged: {exception.Message}", exception);
        }
    }
}
