#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Windows.Input;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// The command that a menu item or a toolbar button runs: it starts a command of the host, and it is executable while the host knows the command and the rule of its surface
/// (<see cref="InteractiveCommandStates"/>) enables the item.
/// </summary>
/// <remarks>
/// <para>
/// The rule belongs to the surface, not to the command, so a key press runs the command as before (see <see cref="InteractiveCommandStates"/>). Everything else is what the command of the host does
/// (<c>HostCommand</c> in the workbench): it runs through the host, so the run has its history and its failure is reported, and it follows the state notices of its command id on the
/// thread of the host's dispatcher, while something listens.
/// </para>
/// </remarks>
public sealed class SurfaceCommand : ICommand
{
    private readonly CommandHost _host;
    private readonly InteractiveCommandStates _states;
    private readonly string _commandId;
    private readonly CommandSurface _surface;

    private EventHandler? _canExecuteChanged;

    /// <summary>
    /// Initializes a new instance of the <see cref="SurfaceCommand"/> class.
    /// </summary>
    /// <param name="host">The host that runs the command.</param>
    /// <param name="states">The rules of the surfaces.</param>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="surface">The surface whose rule applies.</param>
    public SurfaceCommand(CommandHost host, InteractiveCommandStates states, string commandId, CommandSurface surface)
    {
        _host = host;
        _states = states;
        _commandId = commandId;
        _surface = surface;
    }

    /// <summary>Gets the id of the command that this instance runs.</summary>
    public string CommandId
        => _commandId;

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
        => _host.CanRun(_commandId) && _states.IsEnabled(_commandId, _surface);

    /// <inheritdoc />
    public void Execute(object? parameter)
        => _host.Start(_commandId);

    private void HandleStateChanged(object? sender, CommandStateChangedEventArgs e)
    {
        if (e.CommandId is null || string.Equals(e.CommandId, _commandId, StringComparison.Ordinal))
            _canExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
