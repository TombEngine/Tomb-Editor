#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>
/// Makes the descriptor of a legacy command, which the command groups (<see cref="CommandGroupContributor"/>) and the undo contributor (<see cref="TombEditorUndoContributor"/>) declare, so that
/// the id, the title, the category, the kind and the checked state of a legacy command are the same whichever group declares it.
/// </summary>
internal static class LegacyCommandDescriptors
{
    /// <summary>
    /// Creates the descriptor of a legacy command: the id is its name, the title its friendly name and the category its type, and it is <see cref="CommandKind.Interactive"/> whatever it does.
    /// </summary>
    /// <param name="command">The legacy command.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on; nothing else about the state of a command is declared (see <see cref="LegacyCommandStates"/>).</param>
    /// <param name="run">Runs the command.</param>
    /// <returns>The descriptor.</returns>
    public static CommandDescriptor Create(CommandObj command, LegacyCommandStates states, Action<CommandObj> run)
    {
        CommandDescriptor descriptor = CommandDescriptor.CreateWithoutResult(
                command.Name,
                CommandKind.Interactive,
                (_, _) =>
                {
                    run(command);

                    return Task.CompletedTask;
                })
            .WithTitle(command.FriendlyName)
            .WithCategory(command.Type.ToString());

        // A toggle shows whether it is on. Nothing else about the state of a command is declared here: see LegacyCommandStates for why the availability stays with the surfaces.
        return states.IsCheckable(command.Name) ? descriptor.WithChecked(() => states.IsChecked(command.Name)) : descriptor;
    }

    /// <summary>
    /// Gives the source of the window that owns the dialogs of a legacy command.
    /// </summary>
    /// <param name="getWindowOwner">The source that a test registers, or <see langword="null"/> for the window of the moment (<see cref="WPFUtils.GetWindowOwner"/>), which is what the main menu passes.</param>
    /// <returns>The source.</returns>
    public static Func<IWindowOwner?> GetWindowOwnerSource(Func<IWindowOwner?>? getWindowOwner)
        => getWindowOwner ?? (static () => WPFUtils.GetWindowOwner());

    /// <summary>
    /// Runs a legacy command as the main menu does: with the editor, and the window that owns the dialogs of the moment. The key is not given: a command reads the modifier keys live.
    /// </summary>
    /// <param name="command">The legacy command.</param>
    /// <param name="editor">Gives the editor, which is read now and not when the descriptor was made.</param>
    /// <param name="getWindowOwner">Returns the window that owns the dialogs, or <see langword="null"/> for none.</param>
    public static void Run(CommandObj command, EditorAccessor editor, Func<IWindowOwner?> getWindowOwner)
    {
        command.Execute?.Invoke(new CommandArgs
        {
            Editor = editor.Current,
            Window = getWindowOwner()
        });
    }
}
