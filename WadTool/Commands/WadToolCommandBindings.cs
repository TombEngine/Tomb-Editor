#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Commands;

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
    private readonly Services.IWadSelection _selection;
    private readonly Dictionary<string, SelectionActionCommand> _selectionCommands = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="WadToolCommandBindings"/> class.</summary>
    /// <param name="commands">The commands of the host that a view binds to.</param>
    /// <param name="host">The host that runs the commands.</param>
    /// <param name="selection">The selection of the trees.</param>
    public WadToolCommandBindings(HostCommands commands, CommandHost host, Services.IWadSelection selection)
    {
        _commands = commands;
        _host = host;
        _selection = selection;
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
                command = new SelectionActionCommand(_host, commandId, _selection);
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

/// <summary>
/// A command of the host that needs the ids of the objects that are selected in the destination tree: it reads the selection when it runs, and its availability is the one that
/// the descriptor declares for a run without arguments (a destination wad and a selection).
/// </summary>
public sealed class SelectionActionCommand : ICommand
{
    private readonly CommandHost _host;
    private readonly string _commandId;
    private readonly Services.IWadSelection _selection;

    private EventHandler? _canExecuteChanged;

    /// <summary>Initializes a new instance of the <see cref="SelectionActionCommand"/> class.</summary>
    /// <param name="host">The host that runs the command.</param>
    /// <param name="commandId">The id of the command, which takes <see cref="ObjectIdsArguments"/>.</param>
    /// <param name="selection">The selection of the trees.</param>
    public SelectionActionCommand(CommandHost host, string commandId, Services.IWadSelection selection)
    {
        _host = host;
        _commandId = commandId;
        _selection = selection;
    }

    /// <summary>Gets the id of the command that this instance runs.</summary>
    public string CommandId => _commandId;

    /// <inheritdoc />
    public event EventHandler? CanExecuteChanged
    {
        add
        {
            if (_canExecuteChanged is null)
                _host.Runner.CommandStateChanged += HandleStateChanged;

            _canExecuteChanged += value;
        }
        remove
        {
            _canExecuteChanged -= value;

            if (_canExecuteChanged is null)
                _host.Runner.CommandStateChanged -= HandleStateChanged;
        }
    }

    /// <inheritdoc />
    public bool CanExecute(object? parameter)
        => _host.Catalog.TryGetDescriptor(_commandId, out CommandDescriptor? descriptor) && descriptor.GetUnavailableReason() is null;

    /// <inheritdoc />
    public void Execute(object? parameter)
    {
        var ids = _selection.GetSelectedObjects(WadArea.Destination).Select(WadObjectIdArgument.From).ToList();

        _host.Runner.Start(CommandRunRequest.Create(_commandId, new ObjectIdsArguments(ids)));
    }

    private void HandleStateChanged(object? sender, CommandStateChangedEventArgs e)
    {
        if (e.CommandId is null || string.Equals(e.CommandId, _commandId, StringComparison.Ordinal))
            _canExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
