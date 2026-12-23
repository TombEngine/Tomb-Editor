#nullable enable

using System;
using System.Collections.Generic;
using System.Windows.Input;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// What the views of the main window bind to: <c>Commands[file.save]</c> is the command of the host, and the conversions of the Selection menu are the commands of the host that
/// run with the objects that are selected in the destination tree as their argument.
/// </summary>
/// <remarks>
/// The commands that change objects require their ids (an agent names them, and no run takes what the user selected by itself), so the menu supplies the ids when it runs:
/// <see cref="SelectionActionCommand"/> reads the selection at the click and starts the run with it, through the host like any other.
/// </remarks>
public sealed class WadToolCommandBindings
{
    private static readonly HashSet<string> s_selectionActions =
    [
        WadToolCommandIds.LightingToVertexColors,
        WadToolCommandIds.LightingToNormals,
        WadToolCommandIds.UvToTiled,
        WadToolCommandIds.UvToUvMapped,
        WadToolCommandIds.TexturesConsolidate
    ];

    private readonly HostCommands _commands;
    private readonly CommandHost _host;
    private readonly IWadWorkspace _workspace;
    private readonly Dictionary<string, SelectionActionCommand> _selectionCommands = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="WadToolCommandBindings"/> class.</summary>
    /// <param name="commands">The commands of the host that a view binds to.</param>
    /// <param name="host">The host that runs the commands.</param>
    /// <param name="workspace">The open wads, which hold the selection of the trees.</param>
    public WadToolCommandBindings(HostCommands commands, CommandHost host, IWadWorkspace workspace)
    {
        _commands = commands;
        _host = host;
        _workspace = workspace;
    }

    /// <summary>Gets the command to bind to for a command id; it is the same instance for every ask.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The command.</returns>
    public ICommand this[string commandId]
    {
        get
        {
            if (!s_selectionActions.Contains(commandId))
                return _commands[commandId];

            if (!_selectionCommands.TryGetValue(commandId, out var command))
            {
                command = new SelectionActionCommand(_host, commandId, _workspace);
                _selectionCommands.Add(commandId, command);
            }

            return command;
        }
    }

    /// <summary>Gets a command that runs a command id of the host with fixed arguments, such as the menu item of a recent wad.</summary>
    /// <typeparam name="TArguments">The arguments record of the command.</typeparam>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="arguments">The arguments that every run sends.</param>
    /// <returns>A new command.</returns>
    public ICommand Create<TArguments>(string commandId, TArguments arguments)
        => _commands.Create(commandId, arguments);

    /// <summary>Starts a command of the host without arguments, as a mouse gesture of a window does (a double click, a click on an empty tree).</summary>
    /// <param name="commandId">The id of the command.</param>
    public void Start(string commandId)
    {
        var command = this[commandId];

        if (command.CanExecute(null))
            command.Execute(null);
    }
}
