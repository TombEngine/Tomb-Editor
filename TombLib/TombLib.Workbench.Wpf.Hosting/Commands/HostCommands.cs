using System;
using System.Collections.Generic;
using System.Windows.Input;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Wpf.Commands;

/// <summary>
/// Hands out the <see cref="HostCommand"/> of each command id, so a view binds to <c>Commands[file.save]</c> and the command runs through the
/// <see cref="CommandHost"/>.
/// </summary>
/// <remarks>
/// A view reads the indexer on the UI thread, once for each binding; the same instance answers every ask for an id, so a command that a menu
/// and a toolbar share has one state. The id is not checked against the catalog here: a command that no contributor registered is never
/// executable, and the host reports the run as not found.
/// </remarks>
public sealed class HostCommands
{
    private readonly CommandHost _host;
    private readonly Dictionary<string, HostCommand> _commands = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="HostCommands"/> class.
    /// </summary>
    /// <param name="host">The host that runs the commands.</param>
    public HostCommands(CommandHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        _host = host;
    }

    /// <summary>Gets the command that runs the command id of the host without arguments.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The command, which is the same instance for every ask.</returns>
    public ICommand this[string commandId]
        => Get(commandId);

    /// <summary>Gets the command that runs the command id of the host without arguments.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The command, which is the same instance for every ask.</returns>
    public ICommand Get(string commandId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandId);

        if (!_commands.TryGetValue(commandId, out HostCommand? command))
        {
            command = new HostCommand(_host, commandId);
            _commands.Add(commandId, command);
        }

        return command;
    }

    /// <summary>Creates a command that runs the command id of the host with fixed arguments, such as a menu item of a recent file.</summary>
    /// <typeparam name="TArguments">The arguments record of the command; it serializes as a JSON object.</typeparam>
    /// <param name="commandId">The id of the command.</param>
    /// <param name="arguments">The arguments that every run sends.</param>
    /// <returns>A new command; it is not cached, so a menu that rebuilds its items does not grow the table.</returns>
    public ICommand Create<TArguments>(string commandId, TArguments arguments)
        => new HostCommand(_host, commandId, CommandRunRequest.Create(commandId, arguments));
}
