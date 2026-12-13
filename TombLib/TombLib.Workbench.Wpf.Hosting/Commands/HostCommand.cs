using System;
using System.Windows.Input;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Wpf.Commands;

/// <summary>
/// Exposes one command of the <see cref="CommandHost"/> as a WPF <see cref="ICommand"/>, so a menu item or a button that binds to it runs the
/// command through the host, which is where the undo groups, the operation tracker and the history of the runs are.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CanExecute"/> asks <see cref="CommandHost.CanRun"/> and <see cref="CanExecuteChanged"/> follows the state notices of the host
/// (<see cref="CommandHost.RaiseCommandStateChanged"/>), on the thread of the host's dispatcher. The command subscribes to the host only while
/// something listens, so a command that a menu created and dropped does not stay in the host's event list.
/// </para>
/// <para>
/// A command that was made with arguments (<see cref="HostCommands.Create{TArguments}"/>) ignores the parameter of the binding and always runs
/// that request. The availability check of a descriptor applies only to runs without arguments (the handler decides for a run with them), so
/// such a command is executable whenever the host knows the command.
/// </para>
/// </remarks>
public sealed class HostCommand : ICommand
{
    private readonly CommandHost _host;
    private readonly string _commandId;
    private readonly CommandRunRequest? _request;

    private EventHandler? _canExecuteChanged;

    /// <summary>
    /// Initializes a new instance of the <see cref="HostCommand"/> class.
    /// </summary>
    /// <param name="host">The host that runs the command.</param>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="request">The request to run, or <see langword="null"/> to run the command without arguments.</param>
    public HostCommand(CommandHost host, string commandId, CommandRunRequest? request = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);

        _host = host;
        _commandId = commandId;
        _request = request;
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
        => _request is null ? _host.CanRun(_commandId) : _host.Catalog.TryGetDescriptor(_commandId, out _);

    /// <inheritdoc />
    public void Execute(object? parameter)
        => _host.Runner.Start(_request ?? new CommandRunRequest(_commandId));

    private void HandleStateChanged(object? sender, CommandStateChangedEventArgs e)
    {
        if (e.CommandId is null || string.Equals(e.CommandId, _commandId, StringComparison.Ordinal))
            _canExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
