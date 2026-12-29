using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Turns the values of the options of extensions into the texts that the settings keep (<see cref="IExtensionSettings.Options"/>), and back.
/// </summary>
public static class ExtensionOptionValues
{
    /// <summary>
    /// Reads the value of an option.
    /// </summary>
    /// <param name="stored">The stored texts.</param>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="option">The option.</param>
    /// <returns>The value, or the default when none is stored that the option can have.</returns>
    public static object Read(IReadOnlyDictionary<string, string> stored, string extensionId, ExtensionOption option)
        => Find(stored, GetKey(extensionId, option.Name)) is { } text && TryParse(option, text, out object? value) ? value : GetDefault(option);

    /// <summary>
    /// Gets the stored texts of one extension.
    /// </summary>
    /// <param name="stored">The stored texts of all extensions.</param>
    /// <param name="extensionId">The id of the extension.</param>
    /// <returns>A copy of its texts.</returns>
    public static IReadOnlyDictionary<string, string> GetStored(IReadOnlyDictionary<string, string> stored, string extensionId)
        => stored.Where(pair => pair.Key.StartsWith(GetKey(extensionId, string.Empty), StringComparison.OrdinalIgnoreCase)).ToDictionary();

    /// <summary>
    /// Reads a value from its text.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <param name="text">The text, as <see cref="ToText"/> writes it.</param>
    /// <param name="value">The value.</param>
    /// <returns><see langword="false"/> when the option cannot have the value.</returns>
    public static bool TryParse(ExtensionOption option, string text, [NotNullWhen(true)] out object? value)
    {
        value = option switch
        {
            SwitchOption => bool.TryParse(text, out bool isOn) ? isOn : null,
            NumberOption item => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) && number >= item.Minimum && number <= item.Maximum ? number : null,
            ChoiceOption item => item.Choices.Any(choice => choice.Value == text) ? text : null,
            TextOption or FileOption => text,
            CheckListOption => ParseCheckList(text),
            _ => throw CreateUnknownKind(option)
        };

        return value is not null;
    }

    /// <summary>Writes a value as a text that is the same in every language.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    public static string ToText(object value) => value switch
    {
        CheckListValue checks => JsonSerializer.Serialize(new SortedDictionary<string, bool>(checks.Changed.ToDictionary(), StringComparer.Ordinal)),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    /// <summary>Gets the default of an option.</summary>
    /// <param name="option">The option.</param>
    /// <returns>The value.</returns>
    public static object GetDefault(ExtensionOption option) => option switch
    {
        ExtensionOption<bool> item => item.Default,
        ExtensionOption<double> item => item.Default,
        ExtensionOption<string> item => item.Default,
        CheckListOption item => item.Default,
        _ => throw CreateUnknownKind(option)
    };

    /// <summary>Tells whether an option can have the default that it names.</summary>
    /// <param name="option">The option.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool HasValidDefault(ExtensionOption option) => option switch
    {
        NumberOption item => item.Default >= item.Minimum && item.Default <= item.Maximum,
        ChoiceOption item => item.Choices.Any(choice => choice.Value == item.Default),
        _ => true
    };

    /// <summary>
    /// Puts the values of options into the stored texts. A default is not stored, so an extension can change it in a new version.
    /// </summary>
    /// <param name="stored">The texts that are stored now.</param>
    /// <param name="values">The options with the ids of their extensions and their new values.</param>
    /// <returns>The texts to store. The ones of other options are kept.</returns>
    public static IReadOnlyDictionary<string, string> Write(IReadOnlyDictionary<string, string> stored, IEnumerable<(string ExtensionId, ExtensionOption Option, object Value)> values)
    {
        var texts = new Dictionary<string, string>(stored, StringComparer.Ordinal);

        foreach ((string extensionId, ExtensionOption option, object value) in values)
        {
            string key = GetKey(extensionId, option.Name);

            // The extension can have written its id in another case before.
            foreach (string old in texts.Keys.Where(old => IsSameKey(old, key)).ToArray())
                texts.Remove(old);

            if (!value.Equals(GetDefault(option)))
                texts[key] = ToText(value);
        }

        return texts;
    }

    private static string? Find(IReadOnlyDictionary<string, string> stored, string key)
        => stored.TryGetValue(key, out string? text) ? text : stored.FirstOrDefault(pair => IsSameKey(pair.Key, key)).Value;

    private static bool IsSameKey(string first, string second)
        => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    // A check list is a JSON object with the entries that differ from their default, such as {"statics":false}, because the names of the entries can hold any character.
    private static CheckListValue? ParseCheckList(string text)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, bool>>(text) is { } changed ? new CheckListValue(changed) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static ArgumentException CreateUnknownKind(ExtensionOption option)
        => new($"The option {option.Name} is of a kind that the program does not know.", nameof(option));

    /// <summary>Gets the key under which the settings hold the value of an option. Its case does not count.</summary>
    /// <param name="extensionId">The id of the extension.</param>
    /// <param name="optionName">The name of the option, or an empty text for the beginning of all keys of the extension.</param>
    /// <returns>The key.</returns>
    public static string GetKey(string extensionId, string optionName)
        => $"{extensionId}/{optionName}";
}
