using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Keys;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Declares the key bindings of the commands of the extensions, so the user can give each a key. A command gets the key that its extension would like only when nothing else has it.
/// </summary>
/// <remarks>
/// The key bindings cannot be made at all when two commands have the same default key, which would leave the program without keys. So a wanted key is compared with the defaults of the program and
/// of the extensions before it, and it is left out when one of them has it. A key that the user gave to another command needs no check: the key bindings let the user's choice win.
/// </remarks>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="programKeys">Declare the keys of the commands of the program.</param>
/// <param name="canUse">Tells whether the program lets a command have a key, or <see langword="null"/> when a command can have every key.</param>
/// <param name="logger">Takes the keys that were left out.</param>
public sealed class ExtensionKeyContributor(
    ExtensionCommands commands, IEnumerable<IKeyBindingContributor> programKeys, Func<KeyStroke, bool>? canUse = null, ILogger<ExtensionKeyContributor>? logger = null) : IKeyBindingContributor
{
    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        HashSet<KeyChord> taken = [.. programKeys.SelectMany(keys => keys.CreateKeyBindings(primary)).SelectMany(static binding => binding.DefaultBindings)];

        foreach (ExtensionCommandEntry entry in commands.All)
        {
            KeyStroke[] strokes = [];

            if (entry.Command.DefaultKey is { } wanted)
            {
                if (KeyStroke.TryParse(wanted, out KeyStroke stroke) && canUse?.Invoke(stroke) is not false && taken.Add(new KeyChord(stroke)))
                    strokes = [stroke];
                else
                    logger?.LogInformation("The command {Command} starts without a key, because {Key} is taken or no key of a command.", entry.Id, wanted);
            }

            yield return WorkbenchKeyBinding.Create(entry.Id, KeyScope.Global, strokes);
        }
    }
}
