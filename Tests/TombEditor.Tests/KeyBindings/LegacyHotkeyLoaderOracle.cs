// The old loader was written with nullable reference types off, and its failures (a null attribute) are part of what this oracle reproduces.
#nullable disable

using System.Xml;
using System.Xml.Linq;
using TombEditor.Commands;
using TombLib.Input;

namespace TombEditor.Tests.KeyBindings;

/// <summary>
/// A FROZEN COPY of the loader of the element <c>UI_Hotkeys</c> as it was in commit 7bf7787cf, before the loader was fixed (commit 436a65a2a). It is the oracle of the differential
/// test of the migration (<see cref="HotkeyLoaderDifferentialTests"/>): the old behavior, bugs included, over the same text. Do not fix or tidy it; its value is that it does not change.
/// </summary>
/// <remarks>
/// The code of <c>Hotkey.FromString</c>, <c>HotkeySets.ReadXml</c> and <c>HotkeySets.ParseHotkeys</c> is copied as it was. The two changes of shape are that the table of the key
/// names comes in as an argument (the old code read the static table of the machine) and that the sets are a plain dictionary over the default sets of the layout.
/// </remarks>
internal static class LegacyHotkeyLoaderOracle
{
    /// <summary>The result of one load: the sets, or the exception that the old loader threw. A <see langword="null"/> set is what the old loader stored for an invalid key.</summary>
    /// <param name="Sets">The sets of every command, or <see langword="null"/> when the load threw.</param>
    /// <param name="Failure">The exception that the load threw.</param>
    public sealed record Outcome(Dictionary<string, SortedSet<Hotkey>> Sets, Exception Failure);

    /// <summary>Loads the element as the old loader did.</summary>
    /// <param name="uiHotkeys">The element <c>UI_Hotkeys</c>.</param>
    /// <param name="layout">The keyboard layout whose defaults a <c>UseDefault</c> means.</param>
    /// <param name="names">The names that the machine gives to keys.</param>
    public static Outcome Load(XElement uiHotkeys, KeyboardLayout layout, IReadOnlyDictionary<EditorKey, string> names)
    {
        var defaults = new HotkeySets(layout);
        var list = new SortedList<string, SortedSet<Hotkey>>(StringComparer.InvariantCultureIgnoreCase);

        foreach (CommandObj command in CommandHandler.Commands)
            list.Add(command.Name, new SortedSet<Hotkey>(defaults[command.Name]));

        try
        {
            using XmlReader reader = uiHotkeys.CreateReader();

            reader.MoveToContent();
            ReadXml(reader, list, names);

            return new Outcome(list.ToDictionary(static pair => pair.Key, static pair => pair.Value, StringComparer.OrdinalIgnoreCase), null);
        }
        catch (Exception exception)
        {
            return new Outcome(null, exception);
        }
    }

    // HotkeySets.ReadXml, as it was.
    private static void ReadXml(XmlReader reader, SortedList<string, SortedSet<Hotkey>> list, IReadOnlyDictionary<EditorKey, string> names)
    {
        string startNodeName = reader.Name;
        if (reader.IsEmptyElement)
            return;
        while (reader.Name != startNodeName || reader.NodeType != XmlNodeType.EndElement)
        {
            reader.Read();
            if (reader.NodeType != XmlNodeType.Element)
                continue;

            string commandName = reader.GetAttribute("CommandName");
            string hotkeys = reader.GetAttribute("Hotkeys");

            if (hotkeys.Equals("UseDefault", StringComparison.InvariantCultureIgnoreCase))
                continue;
            if (!list.ContainsKey(commandName))
                continue;
            list[commandName] = ParseHotkeys(reader.GetAttribute("Hotkeys"), names);
        }
        reader.ReadEndElement();
    }

    // HotkeySets.ParseHotkeys, as it was (the error message is not kept).
    private static SortedSet<Hotkey> ParseHotkeys(string str, IReadOnlyDictionary<EditorKey, string> names)
    {
        SortedSet<Hotkey> hotkeys = new SortedSet<Hotkey>();
        string[] keyGroups = str.Split(new[] { ", " }, StringSplitOptions.None);
        foreach (string keyGroup in keyGroups)
            if (!string.IsNullOrWhiteSpace(keyGroup))
                try
                {
                    hotkeys.Add(FromString(keyGroup, names));
                }
                catch (Exception)
                {
                    return null;
                }
        return hotkeys;
    }

    // Hotkey.FromString, as it was.
    private static Hotkey FromString(string str, IReadOnlyDictionary<EditorKey, string> names)
    {
        Hotkey result = new Hotkey();
        string[] keyNames = str.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (string keyName in keyNames)
        {
            if (keyName.Equals("Ctrl", StringComparison.InvariantCultureIgnoreCase) ||
                keyName.Equals("Control", StringComparison.InvariantCultureIgnoreCase))
                result.Keys |= EditorKey.Control;
            else if (keyName.Equals("Shift", StringComparison.InvariantCultureIgnoreCase))
                result.Keys |= EditorKey.Shift;
            else if (keyName.Equals("Alt", StringComparison.InvariantCultureIgnoreCase))
                result.Keys |= EditorKey.Alt;
            else
                result.MainKey = names.Values.Contains(keyName) ? names.First(n => n.Value == keyName).Key : (EditorKey)Enum.Parse(typeof(EditorKey), keyName, true);
        }
        return result;
    }
}
