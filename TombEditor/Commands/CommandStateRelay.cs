#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Modes;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Undo;
using TombEditor.Viewport;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Tells the menus, the toolbar and the host which commands may have changed their state, after the messages of the services and the notices of the main window, one notice for each command id and
/// each turn of the dispatcher.
/// </summary>
/// <remarks>
/// <para>
/// The messages are sent synchronously and a drag sends many of them in one turn, so a notice for each message would make every concerned item ask its rule again for each message. The relay
/// collects the ids that the rules name for a message (<see cref="InteractiveCommandStates.GetAffectedCommands"/>) and tells the host once for each id when the turn ends
/// (<see cref="CommandHost.RaiseCommandStateChanged"/>); a surface reads the rule again then. A notice always names a command: nothing here asks every command to refresh.
/// </para>
/// <para>
/// The surfaces read their state from the rules through the host; no handler of a message sets the state of an item.
/// </para>
/// </remarks>
internal sealed class CommandStateRelay : IDisposable
{
    private readonly CommandHost _host;
    private readonly InteractiveCommandStates _states;
    private readonly ViewMessages _messages;
    private readonly IUiDispatcher? _dispatcher;
    private readonly object _gate = new();
    private readonly HashSet<string> _pending = new(StringComparer.Ordinal);

    private bool _flushScheduled;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandStateRelay"/> class.
    /// </summary>
    /// <param name="host">The host that tells the surfaces.</param>
    /// <param name="states">The rules, which know what a message concerns.</param>
    /// <param name="messages">Hands the messages to the relay.</param>
    /// <param name="dispatcher">The dispatcher whose turn ends the collecting, or <see langword="null"/> to tell the host at once.</param>
    public CommandStateRelay(CommandHost host, InteractiveCommandStates states, ViewMessages messages, IUiDispatcher? dispatcher)
    {
        _host = host;
        _states = states;
        _messages = messages;
        _dispatcher = dispatcher;
    }

    /// <summary>Starts to listen to the messages that the rules name (<see cref="InteractiveCommandStates.MessageTypes"/>).</summary>
    public void Attach()
    {
        Detach();

        _messages.For(this)
            .On<LevelOpenedMessage>(static (relay, _) => relay.NotifyAfter<LevelOpenedMessage>())
            .On<UnsavedChangesChangedMessage>(static (relay, _) => relay.NotifyAfter<UnsavedChangesChangedMessage>())
            .On<GameVersionChangedMessage>(static (relay, _) => relay.NotifyAfter<GameVersionChangedMessage>())
            .On<LoadedTexturesChangedMessage>(static (relay, _) => relay.NotifyAfter<LoadedTexturesChangedMessage>())
            .On<LoadedWadsChangedMessage>(static (relay, _) => relay.NotifyAfter<LoadedWadsChangedMessage>())
            .On<LoadedSoundCatalogsChangedMessage>(static (relay, _) => relay.NotifyAfter<LoadedSoundCatalogsChangedMessage>())
            .On<RoomListChangedMessage>(static (relay, _) => relay.NotifyAfter<RoomListChangedMessage>())
            .On<RoomPropertiesChangedMessage>(static (relay, _) => relay.NotifyAfter<RoomPropertiesChangedMessage>())
            .On<ObjectChangedMessage>(static (relay, _) => relay.NotifyAfter<ObjectChangedMessage>())
            .On<UndoStackChangedMessage>(static (relay, _) => relay.NotifyAfter<UndoStackChangedMessage>())
            .On<RoomSelectionChangedMessage>(static (relay, message) =>
            {
                // The rules read the first of the selected rooms.
                if (message.IsOtherRoom)
                    relay.NotifyAfter<RoomSelectionChangedMessage>();
            })
            .On<ObjectSelectionChangedMessage>(static (relay, _) => relay.NotifyAfter<ObjectSelectionChangedMessage>())
            .On<SectorSelectionChangedMessage>(static (relay, _) => relay.NotifyAfter<SectorSelectionChangedMessage>())
            .On<BookmarkChangedMessage>(static (relay, _) => relay.NotifyAfter<BookmarkChangedMessage>())
            .On<ModeChangedMessage>(static (relay, _) => relay.NotifyAfter<ModeChangedMessage>())
            .On<FlyModeChangedMessage>(static (relay, _) => relay.NotifyAfter<FlyModeChangedMessage>())
            .On<SettingsAppliedMessage>(static (relay, _) => relay.NotifyAfter<SettingsAppliedMessage>())
            .On<ToolWindowToggleRequestedMessage>(static (relay, _) => relay.NotifyAfter<ToolWindowToggleRequestedMessage>())
            .On<LayoutSwitchRequestedMessage>(static (relay, _) => relay.NotifyAfter<LayoutSwitchRequestedMessage>());
    }

    /// <summary>Stops listening to the messages.</summary>
    public void Detach()
        => _messages.Stop(this);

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

    /// <summary>Tells the surfaces to read the state of every command that has a rule; the main window calls it once it has its panels.</summary>
    public void NotifyAll()
        => Notify(_states.StatefulCommands);

    /// <summary>Tells the surfaces that the clipboard changed, which concerns the paste items.</summary>
    public void NotifyClipboardChanged()
        => Notify(["Paste", "PasteTextures"]);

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

    private void NotifyAfter<TMessage>() where TMessage : class
        => Notify(_states.GetAffectedCommands(typeof(TMessage)));
}
