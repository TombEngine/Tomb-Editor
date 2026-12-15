#nullable enable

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
/// <b>Scope.</b> Every command is <see cref="KeyScope.Global"/> (DECISIONS H.26). The old key filter did not run a key as a hotkey inside a text box, a password box or a combo box when the
/// key was text relevant, and it asked that for each key, not for each command. The gate of the key router (<see cref="TombEditorKeyGate"/>) asks it for each key again, so one rule in one
/// place reproduces the old filter in both directions; an Editor scope on top would also block a key that the user binds to a non-text key inside a text box, which the old filter ran.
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

        foreach (CommandObj command in CommandHandler.Commands)
        {
            KeyStroke[] strokes = [.. defaults[command.Name].Select(hotkey => CreateStroke(command.Name, hotkey))];

            yield return WorkbenchKeyBinding.Create(command.Name, KeyScope.Global, strokes);
        }
    }

    private static KeyStroke CreateStroke(string commandName, Hotkey hotkey)
        => EditorKeyMap.TryCreateStroke(hotkey.Keys, out KeyStroke stroke)
            ? stroke
            : throw new InvalidOperationException($"The default hotkey {hotkey} of the command {commandName} has no key in the key bindings.");
}
