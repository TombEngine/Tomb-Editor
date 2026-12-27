using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Settings;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Turns the values of the options of extensions into the texts that the settings keep (<see cref="ExtensionSettings.Options"/>), and back.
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
    {
        string? text = stored.GetValueOrDefault(GetKey(extensionId, option));

        return option switch
        {
            SwitchOption item => bool.TryParse(text, out bool value) ? value : item.Default,
            NumberOption item => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && value >= item.Minimum && value <= item.Maximum ? value : item.Default,
            ChoiceOption item => text is not null && item.Choices.Any(choice => choice.Value == text) ? text : item.Default,
            TextOption item => text ?? item.Default,
            _ => throw new ArgumentException($"The option {option.Name} is of a kind that the editor does not know.", nameof(option))
        };
    }

    /// <summary>Gets the default of an option.</summary>
    /// <param name="option">The option.</param>
    /// <returns>The value.</returns>
    public static object GetDefault(ExtensionOption option)
        => Read(new Dictionary<string, string>(), string.Empty, option);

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
            string key = GetKey(extensionId, option);

            if (value.Equals(GetDefault(option)))
                texts.Remove(key);
            else
                texts[key] = Convert.ToString(value, CultureInfo.InvariantCulture)!;
        }

        return texts;
    }

    private static string GetKey(string extensionId, ExtensionOption option)
        => $"{extensionId}/{option.Name}";
}
