#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using TombEditor.Viewport;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Tells the menus, the toolbar and the host which commands may have changed their state, after the events of the editor and the notices of the main window, one notice for each command id and
/// each turn of the dispatcher.
/// </summary>
/// <remarks>
/// <para>
/// The editor raises its events synchronously and a drag raises many of them in one turn, so a notice for each event would make every concerned item ask its rule again for each event. The relay
/// collects the ids that the rules name for an event (<see cref="InteractiveCommandStates.GetAffectedCommands"/>) and tells the host once for each id when the turn ends
/// (<see cref="CommandHost.RaiseCommandStateChanged"/>); a surface reads the rule again then. A notice always names a command: nothing here asks every command to refresh.
/// </para>
/// <para>
/// The surfaces read their state from the rules through the host; no event handler sets the state of an item.
/// </para>
/// </remarks>
public sealed class CommandStateRelay : IDisposable
{
    private readonly CommandHost _host;
    private readonly InteractiveCommandStates _states;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;
    private readonly object _gate = new();
    private readonly HashSet<string> _pending = new(StringComparer.Ordinal);

    private Editor? _editor;
    private bool _flushScheduled;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandStateRelay"/> class.
    /// </summary>
    /// <param name="host">The host that tells the surfaces.</param>
    /// <param name="states">The rules, which know what an event concerns.</param>
    /// <param name="messenger">The messenger of the editor, which tells when the camera starts or stops flying, also when the 3D view ends the flight itself.</param>
    /// <param name="dispatcher">The dispatcher whose turn ends the collecting, or <see langword="null"/> to tell the host at once.</param>
    public CommandStateRelay(CommandHost host, InteractiveCommandStates states, IMessenger messenger, IUiDispatcher? dispatcher)
    {
        _host = host;
        _states = states;
        _messenger = messenger;
        _dispatcher = dispatcher;
    }

    /// <summary>
    /// Starts listening to the events of an editor and to the fly mode of its camera.
    /// </summary>
    /// <param name="editor">The editor.</param>
    public void Attach(Editor editor)
    {
        Detach();

        _editor = editor;
        editor.EditorEventRaised += HandleEditorEvent;
        _messenger.Register<CommandStateRelay, FlyModeChangedMessage>(this, static (relay, _) => relay.Notify(["ToggleFlyMode"]));
    }

    /// <summary>Stops listening to the editor.</summary>
    public void Detach()
    {
        if (_editor is not null)
            _editor.EditorEventRaised -= HandleEditorEvent;

        _editor = null;
        _messenger.Unregister<FlyModeChangedMessage>(this);
    }

    /// <summary>Tells the surfaces that the state of commands may have changed, at the end of the turn.</summary>
    /// <param name="commandIds">The ids of the commands.</param>
    public void Notify(IEnumerable<string> commandIds)
    {
        bool schedule;

        lock (_gate)
        {
            _pending.UnionWith(commandIds);
            schedule = _pending.Count > 0 && !_flushScheduled;

            if (schedule && _dispatcher is not null)
                _flushScheduled = true;
        }

        if (!schedule)
            return;

        if (_dispatcher is null)
            Flush();
        else
            _dispatcher.Post(Flush, UiDispatcherPriority.Normal);
    }

    /// <summary>Tells the surfaces that the clipboard changed, which concerns the paste items.</summary>
    public void NotifyClipboardChanged()
        => Notify(["Paste"]);

    /// <summary>Tells the surfaces to read the panels of the Window menu again; the main window calls it when the menu opens, because a panel can be closed with its own button.</summary>
    public void NotifyPanelsChanged()
        => Notify(_states.PanelCommands);

    /// <summary>Tells the host about the collected commands now, one notice for each.</summary>
    public void Flush()
    {
        string[] commandIds;

        lock (_gate)
        {
            _flushScheduled = false;
            commandIds = [.. _pending];
            _pending.Clear();
        }

        foreach (string commandId in commandIds)
            _host.RaiseCommandStateChanged(commandId);
    }

    /// <inheritdoc />
    public void Dispose()
        => Detach();

    private void HandleEditorEvent(IEditorEvent editorEvent)
    {
        IReadOnlyCollection<string> affected = _states.GetAffectedCommands(editorEvent);

        if (affected.Count > 0)
            Notify(affected);
    }
}
