using System;
using System.ComponentModel;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Wpf.Commands;

/// <summary>
/// Gives a view the title that a command has now, so a menu item shows "Undo Edit volume" and not only "Undo".
/// </summary>
/// <remarks>
/// A view binds to <c>Titles[edit.undo]</c>. The indexer answers the title that the command gives for the current state of the program (its context title), else its plain title, else the
/// id. It tells the views to read every title again whenever the host raises a state notice (<see cref="CommandHost.RaiseCommandStateChanged"/>), which is when a context title can
/// change. The class subscribes to the host for its whole life, so one instance serves a window.
/// </remarks>
public sealed class HostCommandTitles : INotifyPropertyChanged
{
    private readonly CommandHost _host;

    /// <summary>
    /// Initializes a new instance of the <see cref="HostCommandTitles"/> class.
    /// </summary>
    /// <param name="host">The host whose commands the views show.</param>
    public HostCommandTitles(CommandHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        _host = host;
        _host.Runner.CommandStateChanged += HandleStateChanged;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the title of a command as the user sees it now.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The context title, else the title, else the id.</returns>
    public string this[string commandId]
        => _host.Catalog.TryGetDescriptor(commandId, out CommandDescriptor? descriptor) ? descriptor.GetContextTitle() ?? descriptor.Title ?? commandId : commandId;

    private void HandleStateChanged(object? sender, CommandStateChangedEventArgs e)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
}
