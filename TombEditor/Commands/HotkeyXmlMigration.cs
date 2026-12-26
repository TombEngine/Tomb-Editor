#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using TombLib.WPF.Input;

namespace TombEditor.Commands;

/// <summary>The keys that one command has after the migration, when they are not the default of the command.</summary>
/// <param name="CommandId">The id of the command, which is its legacy name.</param>
/// <param name="Chords">The keys of the command; none means that the user removed them all.</param>
internal sealed record MigratedBinding(string CommandId, IReadOnlyList<KeyChord> Chords);

/// <summary>The result of the migration of the hotkeys.</summary>
/// <param name="Overrides">The commands whose keys are not their default keys, in the order of their names.</param>
/// <param name="Warnings">What was left out or changed, as sentences for the log.</param>
/// <param name="LostKeys">The keys that worked for a command before and do not any more.</param>
internal sealed record HotkeyMigrationResult(IReadOnlyList<MigratedBinding> Overrides, IReadOnlyList<string> Warnings, IReadOnlyList<LostHotkey> LostKeys);

/// <summary>A key that ran a command in the old editor and does not run it any more.</summary>
/// <param name="Key">The key as text.</param>
/// <param name="Command">The command that lost the key.</param>
/// <param name="Owner">The command that keeps the key, or <see langword="null"/> when the key bindings cannot hold the key at all.</param>
internal sealed record LostHotkey(string Key, CommandObj Command, CommandObj? Owner);

/// <summary>
/// Turns the hotkeys that the user saved in the XML configuration (the element <c>UI_Hotkeys</c>) into the overrides of the key bindings. It is a pure function of the element, the
/// keyboard layout and the key names of the machine: it reads and writes no file.
/// </summary>
/// <remarks>
/// <para>The rules, in the order in which they apply:</para>
/// <list type="number">
/// <item>
/// <description>
/// <b>What the file says.</b> Every element under <c>UI_Hotkeys</c> is read like the loader reads it (the loader looks at every element, whatever its name). <c>Hotkeys="UseDefault"</c> (in any case),
/// no <c>Hotkeys</c> attribute at all, and a command that does not exist mean that the element changes nothing (the last two are logged). A set without <c>CommandName</c> is skipped. If a command has two
/// explicit sets, the last one counts, as in the loader; a <c>UseDefault</c> after an explicit set does not undo it, because the loader skips such an element.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>The text of a set</b> is a list of hotkeys separated by a comma and a space, read by <see cref="HotkeyText"/>: <c>Ctrl++</c> keeps its plus, and a hotkey that is not valid
/// is left out with a warning while the other hotkeys of the command stay. <c>Hotkeys=""</c> is a valid, empty list: the user removed every key of the command, which is an override
/// with no key.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>The default of the layout.</b> A set that equals the default of the keyboard layout of this machine (<see cref="HotkeySets"/>) is no override, whatever its text, because the
/// default is what the contributor of the keys declares. A set that equals the default of another layout is an override, as it was explicit in the file.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>The keys.</b> A hotkey becomes a stroke of the kind <see cref="KeyStrokeKind.Character"/> (the legacy keys are the characters of the layout) with the same modifiers
/// (<see cref="EditorKeyMap"/>). A hotkey is left out, with a warning, when its key cannot be held by the key bindings (CapsLock, ScrollLock, NumLock, the Windows keys, mouse buttons), when it has no key
/// (<c>Ctrl+</c>), or when it is one of the camera keys that never ran as a hotkey (the arrow keys and PageUp and PageDown with no modifier,
/// <see cref="KeyboardInput.DirectionalCameraKeys"/>). A set that loses all its keys this way is an override with no key.
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>One chord, one command.</b> The key bindings refuse a chord that two commands share, while the old editor ran both. Over the final keys of all the commands (an override, or
/// the default of the layout), the chords are claimed in this order: first by the commands that the user customized, then by the others, and inside each group by the category
/// of the command (<see cref="CommandType"/>) and then its name. A command that finds a chord already claimed loses it, with a warning. So when two commands of the file share a
/// chord, the one that comes first by category and name keeps it; when a chord of the file is also the default of a command that was not customized,
/// the user's command keeps it and the other command gets an override without that chord, because a key that the user chose on purpose must work and the default can go.
/// </description>
/// </item>
/// </list>
/// <para>
/// The result lists only the commands whose final keys differ from the default of the layout, so a file with nothing customized gives no override.
/// </para>
/// </remarks>
internal static class HotkeyXmlMigration
{
    /// <summary>
    /// Converts the hotkeys of the XML configuration.
    /// </summary>
    /// <param name="uiHotkeys">The element <c>UI_Hotkeys</c>, or <see langword="null"/> when the file has none.</param>
    /// <param name="layout">The keyboard layout of this machine, whose defaults a <c>UseDefault</c> means.</param>
    /// <param name="names">The names that this machine gives to keys (<see cref="Hotkey.FriendlyKeyNameTable"/>).</param>
    /// <returns>The overrides, the warnings and the keys that a command of the old version lost.</returns>
    public static HotkeyMigrationResult Convert(XElement? uiHotkeys, KeyboardLayout layout, IReadOnlyDictionary<Keys, string> names)
    {
        var warnings = new List<string>();
        var lostKeys = new List<LostHotkey>();
        var defaults = new HotkeySets(layout);
        Dictionary<string, CommandObj> commands = CommandHandler.Commands.ToDictionary(static command => command.Name, StringComparer.OrdinalIgnoreCase);

        Dictionary<string, SortedSet<Hotkey>> explicitSets = ReadSets(uiHotkeys, commands, defaults, names, warnings);

        // The final keys of every command: the explicit set where there is one, else the default of the layout.
        var final = new Dictionary<string, List<KeyChord>>(StringComparer.Ordinal);

        foreach (CommandObj command in CommandHandler.Commands)
        {
            final[command.Name] = explicitSets.TryGetValue(command.Name, out SortedSet<Hotkey>? set)
                ? ToChords(command.Name, set, warnings, hotkey => lostKeys.Add(new LostHotkey(hotkey.ToString(), command, null)))
                : ToChords(command.Name, defaults[command.Name], null);
        }

        // The old version wrote every command it had into the file. A key of a command that it did not have was never a key of the user, so losing it is no news.
        // The palette counts as known when the user gave a key to the menu search, which had none and which the palette replaced.
        var known = (uiHotkeys?.Descendants() ?? [])
            .Select(static element => (Name: (string?)element.Attribute("CommandName"), Keys: (string?)element.Attribute("Hotkeys")))
            .Select(static set => IsMenuSearch(set.Name) && !IsDefault(set.Keys) ? CommandPaletteCommand.Name : set.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        ResolveSharedChords(commands, explicitSets.Keys.ToHashSet(StringComparer.Ordinal), final, warnings, lostKeys);

        lostKeys.RemoveAll(lost => !known.Contains(lost.Command.Name));

        var overrides = new List<MigratedBinding>();

        foreach (CommandObj command in commands.Values.OrderBy(static command => command.Name, StringComparer.Ordinal))
        {
            List<KeyChord> chords = final[command.Name];

            if (!chords.ToHashSet().SetEquals(ToChords(command.Name, defaults[command.Name], null)))
                overrides.Add(new MigratedBinding(command.Name, chords));
        }

        return new HotkeyMigrationResult(overrides, warnings, lostKeys);
    }

    private static bool IsMenuSearch(string? commandName)
        => string.Equals(commandName, KeyBindingMigrations.MenuSearchCommandName, StringComparison.OrdinalIgnoreCase);

    private static bool IsDefault(string? hotkeys)
        => string.Equals(hotkeys, "UseDefault", StringComparison.OrdinalIgnoreCase);

    // The sets of the file that are not the default of the layout, by the name of the command as the table spells it.
    private static Dictionary<string, SortedSet<Hotkey>> ReadSets(
        XElement? uiHotkeys,
        Dictionary<string, CommandObj> commands,
        HotkeySets defaults,
        IReadOnlyDictionary<Keys, string> names,
        List<string> warnings)
    {
        var sets = new Dictionary<string, SortedSet<Hotkey>>(StringComparer.Ordinal);

        foreach (XElement element in uiHotkeys?.Descendants() ?? [])
        {
            string? commandName = (string?)element.Attribute("CommandName");
            string? text = (string?)element.Attribute("Hotkeys");

            // The menu search is gone and the command palette took its place, so the keys that the user set for the search are the keys of the palette.
            if (IsMenuSearch(commandName))
                commandName = CommandPaletteCommand.Name;

            if (commandName is null)
            {
                warnings.Add("A HotkeySet has no CommandName and was skipped.");
                continue;
            }

            if (!commands.TryGetValue(commandName, out CommandObj? command))
            {
                // A file saved by an older version names every command of that version, among them the ones that were removed since. A removed command that kept its default has nothing
                // to migrate; only the keys that the user set are lost, and that is reported.
                if (!IsDefault(text))
                    warnings.Add($"The hotkeys of the unknown command '{commandName}' were skipped.");

                continue;
            }

            if (text is null)
            {
                warnings.Add($"The HotkeySet of '{command.Name}' has no Hotkeys attribute, so the default applies.");
                continue;
            }

            // The loader lets a later set replace an earlier one; so does this. It skips a UseDefault, so an explicit set before it stays.
            if (IsDefault(text))
                continue;

            var errors = new List<string>();
            SortedSet<Hotkey> hotkeys = HotkeyText.ParseList(text, names, errors);

            foreach (string error in errors)
                warnings.Add($"The hotkeys of '{command.Name}': {error} was left out.");

            if (hotkeys.SetEquals(defaults[command.Name]))
                sets.Remove(command.Name);
            else
                sets[command.Name] = hotkeys;
        }

        return sets;
    }

    // The strokes of a set. Warnings are given for the hotkeys of the user's file only: a default hotkey that cannot be mapped would be a defect of the table, which a test pins.
    // The action gets the hotkeys that worked in the old editor and cannot be held; a camera key never ran a command there.
    private static List<KeyChord> ToChords(string commandName, IEnumerable<Hotkey> hotkeys, List<string>? warnings, Action<Hotkey>? reportLost = null)
    {
        var chords = new List<KeyChord>();

        foreach (Hotkey hotkey in hotkeys)
        {
            Keys keys = hotkey.Keys;

            if (hotkey.MainKey == Keys.None)
            {
                warnings?.Add($"The hotkey '{hotkey}' of '{commandName}' has no key and was left out.");
            }
            else if (KeyboardInput.DirectionalCameraKeys.Contains(keys))
            {
                warnings?.Add($"The hotkey '{hotkey}' of '{commandName}' is a camera key that the editor never ran as a hotkey and was left out.");
            }
            else if (!EditorKeyMap.TryGetKeyCode(hotkey.MainKey, out _))
            {
                warnings?.Add($"The hotkey '{hotkey}' of '{commandName}' is on a key that the key bindings cannot hold ({hotkey.MainKey}) and was left out.");
                reportLost?.Invoke(hotkey);
            }
            else if (!EditorKeyMap.TryCreateStroke(keys, out KeyStroke stroke))
            {
                warnings?.Add($"The hotkey '{hotkey}' of '{commandName}' is not a valid stroke and was left out.");
                reportLost?.Invoke(hotkey);
            }
            else if (!chords.Contains(new KeyChord(stroke)))
            {
                chords.Add(new KeyChord(stroke));
            }
        }

        return chords;
    }

    private static void ResolveSharedChords(
        Dictionary<string, CommandObj> commands,
        HashSet<string> customized,
        Dictionary<string, List<KeyChord>> final,
        List<string> warnings,
        List<LostHotkey> lostKeys)
    {
        var owners = new Dictionary<KeyChord, CommandObj>();

        foreach (CommandObj command in commands.Values
            .OrderBy(command => customized.Contains(command.Name) ? 0 : 1)
            .ThenBy(static command => command.Type)
            .ThenBy(static command => command.Name, StringComparer.OrdinalIgnoreCase))
        {
            foreach (KeyChord chord in final[command.Name].ToArray())
            {
                if (!owners.TryGetValue(chord, out CommandObj? owner))
                {
                    owners[chord] = command;
                    continue;
                }

                final[command.Name].Remove(chord);
                warnings.Add($"The key {chord} of '{command.Name}' is also the key of '{owner.Name}', which has it first, so '{command.Name}' lost it.");
                lostKeys.Add(new LostHotkey(chord.ToString() ?? string.Empty, command, owner));
            }
        }
    }
}
