#nullable enable

using Nickelony.Toolkit.KeyBindings;
using NLog;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands;
using TombEditor.ExtensionHosting;
using TombLib.Workbench.Keys;
using TombLib.WPF.Input;
using Keys = TombLib.Input.EditorKey;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Declares the key bindings of the commands of the extensions, so the user can give each a key. A command gets the key that its extension would like only when nothing else has it.
/// </summary>
/// <remarks>
/// The key bindings cannot be made at all when two commands have the same default key, which would leave the editor without keys. So a wanted key is compared with the defaults of the editor and
/// of the extensions before it, and it is left out when one of them has it. A key that the user gave to another command needs no check: the key bindings let the user's choice win.
/// </remarks>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="editorKeys">Declares the keys of the commands of the editor.</param>
public sealed class ExtensionKeyContributor(ExtensionCommands commands, TombEditorKeyContributor editorKeys) : IKeyBindingContributor
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        HashSet<KeyChord> taken = [.. editorKeys.CreateKeyBindings(primary).SelectMany(static binding => binding.DefaultBindings)];

        foreach (ExtensionCommandEntry entry in commands.All)
        {
            KeyStroke[] strokes = [];

            if (entry.Command.DefaultKey is { } wanted)
            {
                if (TryParse(wanted, out KeyStroke stroke) && taken.Add(new KeyChord(stroke)))
                    strokes = [stroke];
                else
                    s_logger.Info("The command {0} does not get the key {1}, which is in use or cannot be used.", entry.Id, wanted);
            }

            yield return WorkbenchKeyBinding.Create(entry.Id, KeyScope.Global, strokes);
        }
    }

    // The plain arrows and page keys move the camera and are never the key of a command.
    private static bool TryParse(string text, out KeyStroke stroke)
        => KeyStroke.TryParse(text, out stroke)
            && EditorKeyMap.TryGetEditorKey(stroke, out Keys keys)
            && !KeyboardInput.DirectionalCameraKeys.Contains(keys);
}
