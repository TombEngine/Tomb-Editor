#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using Nickelony.Toolkit.KeyBindings.OverrideEntries;
using Nickelony.Toolkit.Settings.KeyBindings;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Xml;
using System.Xml.Linq;
using TombLib.Workbench.Keys;

namespace TombEditor.Commands;

/// <summary>
/// Writes the keys that the user saved in the XML configuration into the file of the key bindings, once.
/// </summary>
/// <remarks>
/// <para>
/// <b>Not wired in yet.</b> Nothing calls <see cref="RunWhenMissing"/> in this step. The program must call it in the same commit that makes the file of the key bindings the only store of
/// the keys (step W2b), which retires every reader and writer of <c>UI_Hotkeys</c> (the old key filter, the key dialog, the menus, the toolbar, the tool tips and the 3D panel). Until
/// then the XML is the live store: a migration that ran now would freeze a snapshot, and every key that the user changed afterwards in the old dialog would be lost when the switch comes.
/// </para>
/// <para>
/// When it runs, it runs at the start of the program, before anything writes the XML file (the theme store and the first save of the configuration do), and only when
/// <c>TombEditorKeyBindings.json</c> does not exist. It reads the element <c>UI_Hotkeys</c> of the XML as it is on the disk, with no help of the loader, and it never changes
/// the XML: the element stays in the file as it was, so an older version of the editor still finds its keys.
/// </para>
/// <para>
/// A file with nothing customized gives no override and so no JSON file; the next start reads the XML again, which costs one parse. Nothing here stops the start of the program: a
/// file that cannot be read or written, and any other failure, is logged and the editor goes on with the default keys; the next start tries again.
/// </para>
/// </remarks>
internal static class HotkeyMigrationStartup
{
    private const string LoggerName = "TombEditor.HotkeyMigration";

    // The start of the program waits on the UI thread for the turn on the file. A second instance that migrates at the same moment holds it for a few milliseconds, and a folder that refuses the lock file
    // (a read-only user-data folder) is retried until this deadline, so it is short: a turn that is not ours by then is a migration that the next start does again.
    private static readonly TimeSpan s_turnTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Migrates the hotkeys when the file of the key bindings is missing.
    /// </summary>
    /// <param name="configurationFile">The full path of the XML configuration.</param>
    /// <param name="keyBindingsFile">The full path of the file of the key bindings.</param>
    /// <param name="layout">The keyboard layout of this machine.</param>
    /// <param name="names">The names that this machine gives to keys (<see cref="Hotkey.FriendlyKeyNameTable"/>).</param>
    /// <param name="log">Receives the log lines; the logging of the program is not set up yet when this runs.</param>
    /// <returns><see langword="true"/> when the file of the key bindings was written.</returns>
    public static bool RunWhenMissing(string configurationFile, string keyBindingsFile, KeyboardLayout layout, IReadOnlyDictionary<Keys, string> names, ICollection<LogEventInfo> log)
    {
        if (File.Exists(keyBindingsFile) || !File.Exists(configurationFile))
            return false;

        try
        {
            // A second instance that starts at the same moment migrates too: the one that has the turn on the file writes it, and the other finds it there.
            using IDisposable turn = ProcessFileTurn.AcquireAsync(keyBindingsFile, s_turnTimeout).GetAwaiter().GetResult();

            if (File.Exists(keyBindingsFile))
                return false;

            XElement? uiHotkeys = ReadHotkeys(configurationFile);

            if (uiHotkeys is null)
                return false;

            HotkeyMigrationResult result = HotkeyXmlMigration.Convert(uiHotkeys, layout, names);

            foreach (string warning in result.Warnings)
                log.Add(new LogEventInfo(LogLevel.Warn, LoggerName, warning));

            if (result.Overrides.Count == 0)
                return false;

            // The store creates the folder. A save that fails (a locked or unwritable file, a rejected one) answers false and throws nothing.
            if (!JsonKeyBindingOverrideStore.Create(keyBindingsFile).SaveAsync(CreateOverrides(result.Overrides), CancellationToken.None).GetAwaiter().GetResult())
            {
                log.Add(new LogEventInfo(LogLevel.Warn, LoggerName, $"The {result.Overrides.Count} customized hotkeys could not be written to \"{keyBindingsFile}\"; the next start tries again."));

                return false;
            }

            log.Add(new LogEventInfo(LogLevel.Info, LoggerName, $"{result.Overrides.Count} customized hotkeys were migrated to \"{keyBindingsFile}\"."));

            return true;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // This is a boundary of the start: whatever goes wrong, the editor starts with the default keys and the next start tries again.
            log.Add(new LogEventInfo(LogLevel.Warn, LoggerName, null, "The hotkeys of the configuration could not be migrated to the file of the key bindings.", null, exception));

            return false;
        }
    }

    /// <summary>
    /// Makes the document of the overrides that the file holds: one entry for each command, one binding for each chord, the key as the name of its <see cref="KeyCode"/> and the
    /// modifiers as the names that the file writes. A stroke of the file has no kind, so it names its key by the character, which is what the migration made.
    /// </summary>
    /// <param name="bindings">The migrated commands.</param>
    /// <returns>The document, at the current version.</returns>
    internal static KeyBindingOverrides CreateOverrides(IEnumerable<MigratedBinding> bindings)
    {
        var overrides = new KeyBindingOverrides();

        foreach (MigratedBinding binding in bindings)
        {
            var entry = new KeyBindingOverrideEntry { CommandId = binding.CommandId };

            foreach (KeyChord chord in binding.Chords)
            {
                var persisted = new KeyBindingOverrideChord();

                foreach (KeyStroke stroke in chord.Strokes)
                    persisted.Strokes.Add(new KeyBindingOverrideStroke { KeyName = stroke.Key.ToString(), Modifiers = GetModifierNames(stroke.Modifiers) });

                entry.Bindings.Add(persisted);
            }

            overrides.Entries.Add(entry);
        }

        return overrides;
    }

    private static string GetModifierNames(KeyModifiers modifiers)
    {
        var names = new List<string>();

        if (modifiers.HasFlag(KeyModifiers.Control))
            names.Add(nameof(KeyModifiers.Control));

        if (modifiers.HasFlag(KeyModifiers.Shift))
            names.Add(nameof(KeyModifiers.Shift));

        if (modifiers.HasFlag(KeyModifiers.Alt))
            names.Add(nameof(KeyModifiers.Alt));

        if (modifiers.HasFlag(KeyModifiers.Meta))
            names.Add(nameof(KeyModifiers.Meta));

        return string.Join(", ", names);
    }

    private static XElement? ReadHotkeys(string configurationFile)
    {
        using var reader = XmlReader.Create(configurationFile, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });

        return XDocument.Load(reader).Root?.Element("UI_Hotkeys");
    }
}
