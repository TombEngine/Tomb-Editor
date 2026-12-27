#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The base of the contributor of a command group: it declares the interactive commands that it claims (<see cref="CommandGroupClaim"/>: some types, single commands included, single commands excluded)
/// under their interactive ids. Every entry of the table is claimed by one group, which is how it reaches the catalog of the host.
/// </summary>
/// <remarks>
/// <para>
/// The interactive id (the name in <see cref="CommandHandler"/>) is what the menu, the toolbar, the keys, the view models and the characterization goldens run. Its descriptor is the one of every entry
/// of the table (<see cref="InteractiveCommandDescriptors"/>): Interactive, with the friendly name as the title and no availability, because the old rules of the menu and the toolbar gate the surfaces
/// only (<see cref="InteractiveCommandStates"/>), and the keys keep working as they did. It runs the body of its entry in the command table, which is a few lines that read the selection and call the
/// same wrapper of the group as every other caller.
/// </para>
/// <para>
/// <b>Layout.</b> A new group goes in a folder of its own, with its own namespace, as the Objects group does (<c>Commands/Objects</c>); the groups that came earlier still keep their files in <c>Commands</c>.
/// </para>
/// </remarks>
public abstract class CommandGroupContributor : ICommandContributor, ICommandGroup
{
    private readonly IReadOnlyList<CommandObj> _commands;
    private readonly string[] _claimedIds;
    private readonly InteractiveCommandRunner _runner;
    private readonly InteractiveCommandStates _states;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandGroupContributor"/> class.
    /// </summary>
    /// <param name="claim">The interactive commands that the group declares.</param>
    /// <param name="runner">Runs the interactive commands.</param>
    /// <param name="states">Tells which commands are toggles and whether they are on.</param>
    /// <exception cref="InvalidOperationException">The claim names a command that is not in the command table.</exception>
    protected CommandGroupContributor(CommandGroupClaim claim, InteractiveCommandRunner runner, InteractiveCommandStates states)
    {
        _commands = claim.Resolve();
        _claimedIds = [.. _commands.Select(static command => command.Name)];
        _runner = runner;
        _states = states;
    }

    /// <inheritdoc />
    public abstract string Contributor { get; }

    /// <inheritdoc />
    public IReadOnlyCollection<string> ClaimedIds
        => _claimedIds;

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
        => [.. _commands.Select(command => InteractiveCommandDescriptors.Create(command, _states, _runner.Run))];
}
