using System;
using System.ComponentModel;
using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;

namespace TombLib.Workbench.Wpf.Commands;

/// <summary>
/// Gives a view the title that a command has now, so a menu item shows "Undo Edit volume" and not only "Undo".
/// </summary>
/// <remarks>
/// <para>
/// A view binds to <c>Titles[edit.undo]</c>. The indexer answers the title that the command gives for the current state of the program (its context title), else its plain title, else the
/// id. It tells the views to read every title again whenever the host raises a state notice (<see cref="CommandHost.RaiseCommandStateChanged"/>), which is when a context title can
/// change, and when the language changes.
/// </para>
/// <para>
/// There is one instance for each host. A notice refreshes every binding to the indexer, so the cost of a notice grows with the number of bound items: a program with hundreds of
/// commands raises notices for a command id and not for every state change. The instance holds the host and the language source until it is disposed.
/// </para>
/// </remarks>
public sealed class HostCommandTitles : INotifyPropertyChanged, IDisposable
{
    private readonly CommandHost _host;
    private readonly INotifyPropertyChanged? _language;

    /// <summary>
    /// Initializes a new instance of the <see cref="HostCommandTitles"/> class.
    /// </summary>
    /// <param name="host">The host whose commands the views show.</param>
    /// <param name="language">
    /// The source whose change means that the language changed and the titles have to be read again, such as <c>AppLocalization.Instance</c>, or <see langword="null"/> for none.
    /// </param>
    public HostCommandTitles(CommandHost host, INotifyPropertyChanged? language = null)
    {
        _host = host;
        _language = language;

        _host.Runner.CommandStateChanged += HandleStateChanged;

        if (_language is not null)
            _language.PropertyChanged += HandleLanguageChanged;
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the title of a command as the user sees it now.</summary>
    /// <param name="commandId">The id of the command.</param>
    /// <returns>The context title, else the title, else the id.</returns>
    public string this[string commandId]
        => _host.Catalog.TryGetDescriptor(commandId, out CommandDescriptor? descriptor) ? descriptor.GetContextTitle() ?? descriptor.Title ?? commandId : commandId;

    /// <inheritdoc />
    public void Dispose()
    {
        _host.Runner.CommandStateChanged -= HandleStateChanged;

        if (_language is not null)
            _language.PropertyChanged -= HandleLanguageChanged;
    }

    private void HandleStateChanged(object? sender, CommandStateChangedEventArgs e)
        => Refresh();

    private void HandleLanguageChanged(object? sender, PropertyChangedEventArgs e)
        => Refresh();

    private void Refresh()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
}
