#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.Workbench.Commands;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>
/// Gives the commands of the legacy table (<see cref="CommandHandler"/>) to the command host of the workbench, one descriptor for each, under the name that the
/// legacy command has.
/// </summary>
/// <remarks>
/// <para>
/// The legacy table stays the executable truth while the commands move to the suite architecture: a descriptor runs the legacy command exactly as the main menu
/// and the characterization tests do, with the editor and the owner window of the moment (see the seam of the constructor). The name is the id because it is already the id of the hotkeys, of
/// the toolbar settings, of the menu and of the golden files, so nothing needs a migration.
/// </para>
/// <para>
/// Every descriptor is <see cref="CommandKind.Interactive"/>, whatever the command does. Most of the commands change the level without a dialog, but a few of
/// them ask the user in some cases (a confirmation, a locked room, a file), and the kind of a command decides whether an agent may run it: sorting the legacy
/// commands by what they ask is a decision for each command group, taken when the group gets its own commands with arguments. Until then the agent bridge cannot
/// reach any of these. The editor is read when a command runs, never when the commands are created, so the contributor can be resolved before the editor exists.
/// </para>
/// </remarks>
public sealed class LegacyCommandContributor : ICommandContributor
{
    private readonly EditorAccessor _editor;
    private readonly LegacyCommandStates _states;
    private readonly Func<IWindowOwner?> _getWindowOwner;

    /// <summary>
    /// Initializes a new instance of the <see cref="LegacyCommandContributor"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the legacy commands run on.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <param name="getWindowOwner">
    /// Returns the window that owns the dialogs of a command, or <see langword="null"/> for none; the default is the window of the moment (<see cref="WPFUtils.GetWindowOwner"/>),
    /// which is what the main menu passes. A command that asks the user only when it has an owner (the delete of objects and of rooms) is silent with <see langword="null"/>,
    /// which is what the characterization tests pass. The container gives this seam when a test registers it.
    /// </param>
    public LegacyCommandContributor(EditorAccessor editor, LegacyCommandStates states, Func<IWindowOwner?>? getWindowOwner = null)
    {
        _editor = editor;
        _states = states;
        _getWindowOwner = getWindowOwner ?? (static () => WPFUtils.GetWindowOwner());
    }

    /// <inheritdoc />
    public string Contributor => "legacy";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
        => [.. CommandHandler.Commands.Select(CreateCommand)];

    private CommandDescriptor CreateCommand(CommandObj command)
    {
        CommandDescriptor descriptor = CommandDescriptor.CreateWithoutResult(
                command.Name,
                CommandKind.Interactive,
                (_, _) =>
                {
                    Run(command);

                    return Task.CompletedTask;
                })
            .WithTitle(command.FriendlyName)
            .WithCategory(command.Type.ToString());

        // A toggle shows whether it is on. Nothing else about the state of a command is declared here: see LegacyCommandStates for why the availability stays with the surfaces.
        return _states.IsCheckable(command.Name) ? descriptor.WithChecked(() => _states.IsChecked(command.Name)) : descriptor;
    }

    // The arguments of the main menu: the editor, and the window that owns the dialogs of the moment. The key is not given: a command reads the modifier keys live.
    private void Run(CommandObj command)
    {
        command.Execute?.Invoke(new CommandArgs
        {
            Editor = _editor.Current,
            Window = _getWindowOwner()
        });
    }
}
