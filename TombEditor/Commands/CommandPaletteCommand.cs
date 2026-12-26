#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System;
using TombLib.Workbench.Palette;

namespace TombEditor.Commands;

/// <summary>
/// The command that opens the command palette: its name and its default key. The command table and the default hotkeys of the editor use them, and the palette of the editor refers to them, so the
/// core of the editor does not depend on the palette feature.
/// </summary>
internal static class CommandPaletteCommand
{
    /// <summary>The name of the command, which is its id in the command host.</summary>
    public const string Name = "ShowCommandPalette";

    /// <summary>
    /// Gets the default hotkey of the command. It is converted from the default key of the command mode of the shared palette (<see cref="PaletteCommands.GetCommandsStroke"/>), so the key is the one
    /// of the other applications and cannot drift from it.
    /// </summary>
    public static Keys DefaultHotkey { get; } = EditorKeyMap.TryGetEditorKey(PaletteCommands.GetCommandsStroke(PrimaryModifierProfile.Windows), out Keys keys)
        ? keys
        : throw new InvalidOperationException("The default key of the command palette has no legacy hotkey.");
}
