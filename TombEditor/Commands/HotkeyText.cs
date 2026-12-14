#nullable enable

using Keys = TombLib.Input.EditorKey;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace TombEditor.Commands;

/// <summary>
/// Reads the text of one legacy hotkey, such as <c>Ctrl+Shift+S</c>, <c>Alt+F4</c> or <c>Ctrl++</c>, without asking the machine: the names of the keys that
/// the keyboard layout gives come in as a table. The loader of <c>UI_Hotkeys</c> (<see cref="Hotkey.FromString"/>) and the migration to the key bindings
/// (<see cref="HotkeyXmlMigration"/>) read the text with this one function, so they cannot disagree.
/// </summary>
/// <remarks>
/// <para>
/// The text is the modifiers <c>Ctrl</c> (or <c>Control</c>), <c>Shift</c> and <c>Alt</c> and one key, separated by <c>+</c>, in any order and in any case. The key is a name from
/// the table (the friendly names, and the characters that the keyboard layout gives to the OEM keys) or a member of <see cref="Keys"/> by name or by number.
/// </para>
/// <para>
/// The plus key: the text that <see cref="Hotkey.ToString"/> writes for the key that the machine names <c>+</c> ends in <c>++</c>. The old reader split the text at every <c>+</c> and dropped the
/// empty parts, which lost the key and left <c>Ctrl</c> alone. Here a <c>+</c> that follows a separator and ends the text is the key. When the table of the machine has no key
/// named <c>+</c> (a layout where the plus is a shifted key), the key is <see cref="Keys.Oemplus"/>, the key that carries the plus on the layouts that have it.
/// </para>
/// </remarks>
internal static class HotkeyText
{
    /// <summary>
    /// Reads one hotkey.
    /// </summary>
    /// <param name="text">The text of the hotkey.</param>
    /// <param name="names">The names that the machine gives to keys (<see cref="Hotkey.FriendlyKeyNameTable"/>).</param>
    /// <param name="keys">The key and its modifiers; <see cref="Keys.None"/> for an empty text.</param>
    /// <param name="error">The reason when the text is not a hotkey.</param>
    /// <returns><see langword="true"/> when the text is a hotkey.</returns>
    public static bool TryParse(string text, IReadOnlyDictionary<Keys, string> names, out Keys keys, [NotNullWhen(false)] out string? error)
    {
        keys = Keys.None;
        error = null;

        foreach (string token in Split(text.Trim()))
        {
            if (token.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) || token.Equals("Control", StringComparison.OrdinalIgnoreCase))
            {
                keys |= Keys.Control;
            }
            else if (token.Equals("Shift", StringComparison.OrdinalIgnoreCase))
            {
                keys |= Keys.Shift;
            }
            else if (token.Equals("Alt", StringComparison.OrdinalIgnoreCase))
            {
                keys |= Keys.Alt;
            }
            else if (TryParseKey(token, names, out Keys key))
            {
                keys = (key & Keys.KeyCode) | (keys & ~Keys.KeyCode);
            }
            else
            {
                keys = Keys.None;
                error = "Invalid key combination '" + text + "'";

                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Reads a list of hotkeys, separated by a comma and a space (the comma key has a text of its own, so a comma alone does not separate). A hotkey that is not valid is left out and
    /// its error is added to <paramref name="errors"/>; the result is never <see langword="null"/>.
    /// </summary>
    /// <param name="text">The text of the hotkeys.</param>
    /// <param name="names">The names that the machine gives to keys.</param>
    /// <param name="errors">Receives the reason of each hotkey that was left out.</param>
    /// <returns>The valid hotkeys, in the order of the keys.</returns>
    public static SortedSet<Hotkey> ParseList(string text, IReadOnlyDictionary<Keys, string> names, ICollection<string> errors)
    {
        var hotkeys = new SortedSet<Hotkey>();

        foreach (string group in text.Split(", ", StringSplitOptions.None).Where(static group => !string.IsNullOrWhiteSpace(group)))
        {
            if (TryParse(group, names, out Keys keys, out string? error))
                hotkeys.Add(new Hotkey { Keys = keys });
            else
                errors.Add(error);
        }

        return hotkeys;
    }

    // The text split at the plus signs; a plus that ends the text after a separator ("Ctrl++", or "+" alone) is the key, as the text of Hotkey.ToString has it.
    private static IEnumerable<string> Split(string text)
    {
        if (text == "+")
            return ["+"];

        if (text.EndsWith("++", StringComparison.Ordinal))
            return [.. text[..^2].Split('+', StringSplitOptions.RemoveEmptyEntries), "+"];

        return text.Split('+', StringSplitOptions.RemoveEmptyEntries);
    }

    private static bool TryParseKey(string token, IReadOnlyDictionary<Keys, string> names, out Keys key)
    {
        foreach ((Keys candidate, string name) in names)
        {
            if (name == token)
            {
                key = candidate;

                return true;
            }
        }

        if (token == "+")
        {
            key = Keys.Oemplus;

            return true;
        }

        // Enum parsing reads "A,B" as both flags; no key name holds a comma but the comma key itself, which the table names.
        key = Keys.None;

        return !token.Contains(',', StringComparison.Ordinal) && Enum.TryParse(token, ignoreCase: true, out key);
    }
}
