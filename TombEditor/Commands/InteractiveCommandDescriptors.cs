#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Threading.Tasks;

namespace TombEditor.Commands;

/// <summary>
/// Makes the descriptor of an interactive command, which the command groups (<see cref="CommandGroupContributor"/>) and the undo contributor (<see cref="TombEditorUndoContributor"/>) declare, so that
/// the id, the title, the category, the kind and the checked state of an interactive command are the same whichever group declares it.
/// </summary>
internal static class InteractiveCommandDescriptors
{
    /// <summary>
    /// Creates the descriptor of an interactive command: the id is its name, the title its friendly name and the category its type, and it is <see cref="CommandKind.Interactive"/> whatever it does.
    /// </summary>
    /// <param name="command">The interactive command.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on; nothing else about the state of a command is declared (see <see cref="InteractiveCommandStates"/>).</param>
    /// <param name="run">Runs the command.</param>
    /// <returns>The descriptor.</returns>
    public static CommandDescriptor Create(CommandObj command, InteractiveCommandStates states, Action<CommandObj, InteractiveCommandValues?> run)
    {
        CommandDescriptor descriptor = (InteractiveCommandValues.AreTakenBy(command.Name) ? CreateWithValues(command, run) : CreateWithoutValues(command, run))
            .WithTitle(command.FriendlyName)
            .WithCategory(command.Type.ToString());

        // A toggle shows whether it is on. Nothing else about the state of a command is declared here: see InteractiveCommandStates for why the availability stays with the surfaces.
        return states.IsCheckable(command.Name) ? descriptor.WithChecked(() => states.IsChecked(command.Name)) : descriptor;
    }

    private static CommandDescriptor CreateWithoutValues(CommandObj command, Action<CommandObj, InteractiveCommandValues?> run)
        => CommandDescriptor.CreateWithoutResult(
            command.Name,
            CommandKind.Interactive,
            (_, _) =>
            {
                run(command, null);

                return Task.CompletedTask;
            });

    // It runs without the values too, as the menus and the keys run it. The result says only that the command did its work.
    private static CommandDescriptor CreateWithValues(CommandObj command, Action<CommandObj, InteractiveCommandValues?> run)
        => CommandDescriptor.Create<InteractiveCommandValues, bool>(
            command.Name,
            CommandKind.Interactive,
            (values, _, _) =>
            {
                run(command, values);

                return Task.FromResult(true);
            });
}
