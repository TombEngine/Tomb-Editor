#nullable enable

using Keys = TombLib.Input.EditorKey;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Keys;

namespace TombEditor.Commands;

/// <summary>
/// Declares the key bindings of every command of the legacy table (<see cref="LegacyCommandContributor"/>) with the default keys of the editor, so that the user can bind
/// any of them in <c>TombEditorKeyBindings.json</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Defaults.</b> The keys are the defaults of the keyboard layout of the machine (<see cref="HotkeySets"/>, which swaps Q and A, W and Z, Y and Z for the AZERTY and QWERTZ
/// layouts), written as strokes of the kind <see cref="KeyStrokeKind.Character"/> (<see cref="EditorKeyMap"/>). The editor spells its modifiers itself, so the modifier
/// profile of the platform is not used. The order of the keys of a command is the order of the legacy set.
/// </para>
/// <para>
/// <b>Scope.</b> The old key filter did not run a key as a hotkey inside a text box, a password box or a combo box when the key was text relevant (see
/// <see cref="IsTextRelevant"/>, a copy of that test). The key bindings decide that for each command, so a command is <see cref="KeyScope.Global"/> only when every default key of
/// it, in every one of the three layouts, is not text relevant, and <see cref="KeyScope.Editor"/> otherwise. A command with no default key is <see cref="KeyScope.Editor"/>:
/// a key that the user gives it later never takes a key from a text input. The scope is the one place where the old rule and the new one can differ: the old rule was
/// asked for each key, the new one for each command, so a key that the user binds to a Global command works in a text input even when it is a plain key.
/// </para>
/// </remarks>
public sealed class TombEditorKeyContributor : IKeyBindingContributor
{
    private readonly Func<KeyboardLayout> _getLayout;

    /// <summary>
    /// Initializes a new instance of the <see cref="TombEditorKeyContributor"/> class.
    /// </summary>
    /// <param name="getLayout">Returns the keyboard layout whose defaults are declared, or <see langword="null"/> for the layout of this machine; a test gives a layout.</param>
    public TombEditorKeyContributor(Func<KeyboardLayout>? getLayout = null)
        => _getLayout = getLayout ?? (static () => KeyboardLayoutDetector.KeyboardLayout);

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        var defaults = new HotkeySets(_getLayout());
        HotkeySets[] everyLayout = [.. Enum.GetValues<KeyboardLayout>().Select(static layout => new HotkeySets(layout))];

        foreach (CommandObj command in CommandHandler.Commands)
        {
            KeyStroke[] strokes = [.. defaults[command.Name].Select(hotkey => CreateStroke(command.Name, hotkey))];
            KeyScope scope = GetScope(everyLayout.SelectMany(layout => layout[command.Name]).Select(static hotkey => hotkey.Keys));

            yield return WorkbenchKeyBinding.Create(command.Name, scope, strokes);
        }
    }

    /// <summary>
    /// Gets the scope of a command from its default keys.
    /// </summary>
    /// <param name="defaultKeys">The default keys of the command in every layout.</param>
    /// <returns><see cref="KeyScope.Global"/> when there is a key and none of them is text relevant, else <see cref="KeyScope.Editor"/>.</returns>
    internal static KeyScope GetScope(IEnumerable<Keys> defaultKeys)
    {
        Keys[] keys = [.. defaultKeys];

        return keys.Length > 0 && !keys.Any(IsTextRelevant) ? KeyScope.Global : KeyScope.Editor;
    }

    /// <summary>
    /// Tells whether the old key filter left a key to a text input. This is the expression of <c>MainWindow.Hotkeys.cs</c> (<c>FocusedControlSupportsTextInput</c>) as it is written,
    /// not as it was meant: <c>HasFlag(Keys.Control | Keys.A)</c> tests that all the bits of Control and of A are set, so it holds for every Ctrl chord whose key code holds the bits
    /// of A (0x41), X (0x58), C (0x43) or V (0x56), for instance Ctrl+S, Ctrl+O, Ctrl+Z and Ctrl+Y, and not for Ctrl+N or Ctrl+F.
    /// </summary>
    /// <param name="keyData">The key with its modifiers.</param>
    /// <returns><see langword="true"/> when a text input keeps the key.</returns>
    internal static bool IsTextRelevant(Keys keyData)
        => keyData.HasFlag(Keys.Control | Keys.A)
            || keyData.HasFlag(Keys.Control | Keys.X)
            || keyData.HasFlag(Keys.Control | Keys.C)
            || keyData.HasFlag(Keys.Control | Keys.V)
            || (!keyData.HasFlag(Keys.Control) && !keyData.HasFlag(Keys.Alt));

    private static KeyStroke CreateStroke(string commandName, Hotkey hotkey)
        => EditorKeyMap.TryCreateStroke(hotkey.Keys, out KeyStroke stroke)
            ? stroke
            : throw new InvalidOperationException($"The default hotkey {hotkey} of the command {commandName} has no key in the key bindings.");
}
