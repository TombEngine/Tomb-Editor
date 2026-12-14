#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Linq;
using System.Windows.Input;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using WadTool.Services;

namespace WadTool.Commands;

/// <summary>
/// A command of the host that needs the ids of the objects that are selected in the destination tree: it reads the selection when it runs, and its availability is the one that
/// the descriptor declares for a run without arguments (a destination wad and a selection), and not while the selected object is in the source tree.
/// </summary>
public sealed class SelectionActionCommand : ICommand
{
    private readonly CommandHost _host;
    private readonly string _commandId;
    private readonly IWadSelection _selection;

    private EventHandler? _canExecuteChanged;

    /// <summary>Initializes a new instance of the <see cref="SelectionActionCommand"/> class.</summary>
    /// <param name="host">The host that runs the command.</param>
    /// <param name="commandId">The id of the command, which takes <see cref="ObjectIdsArguments"/>.</param>
    /// <param name="selection">The selection of the trees.</param>
    public SelectionActionCommand(CommandHost host, string commandId, IWadSelection selection)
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
    {
        // The wrappers of the old menu did nothing while the selected object was in the source wad, and a conversion of objects that the user does not see as the target is a
        // surprise even when it can be undone: the item is unavailable then (DECISIONS-SUITE G.17). The guard is for the menu; an agent names the ids and is not asked.
        if (_selection.MainSelection?.WadArea == WadArea.Source)
            return false;

        return _host.Catalog.TryGetDescriptor(_commandId, out CommandDescriptor? descriptor) && descriptor.GetUnavailableReason() is null;
    }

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
