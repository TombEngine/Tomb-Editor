#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Utils;

namespace TombEditor;

// The state and the notices that moved out of the editor into services: the ones of the level session and the notifications of the program. The members here forward to the
// service (of the current session, for the state of a level) for the callers that still reach it through the editor, and the messages of the services are raised again as the
// events of EditorEventRaised for the subscribers that listen there. A message type is only ever raised from the messenger to the events here, never the other way, so no change
// comes back as an echo.
public partial class Editor
{
    private ISectorSelectionService? _sectors;

    /// <summary>Gets or sets the selected sectors of the selected room, as <see cref="ISectorSelectionService.Selected"/> of the current level session holds them.</summary>
    public SectorSelection SelectedSectors
    {
        get => Sectors.Selected;
        set => Sectors.Select(value);
    }

    /// <summary>Gets or sets the sectors that the pointer highlights, as <see cref="ISectorSelectionService.Highlighted"/> of the current level session holds them.</summary>
    public SectorSelection HighlightedSectors
    {
        get => Sectors.Highlighted;
        set => Sectors.Highlight(value);
    }

    /// <summary>Gets what the user selected last, sectors or a spatial object (<see cref="ISectorSelectionService.LastKind"/> of the current level session).</summary>
    public LastSelectionType LastSelection => Sectors.LastKind;

    private ISectorSelectionService Sectors
        => _sectors ?? throw new InvalidOperationException("The editor has no level yet.");

    /// <summary>Shows the user a message in a popup, which is no dialog, through <see cref="INotificationService"/>.</summary>
    /// <param name="message">The text, or an empty text to remove the message that is shown.</param>
    /// <param name="type">The kind of the message.</param>
    /// <param name="force">Whether the message is shown in the main window even when another window is active.</param>
    public void SendMessage(string message = "", PopupType type = PopupType.None, bool force = false)
    {
        if (string.IsNullOrEmpty(message))
            _notifications.Clear();
        else
            _notifications.Notify(message, type, force);
    }

    private void RegisterServiceMessages()
    {
        _messenger.Register<Editor, LevelSessionChangedMessage>(this, static (editor, message)
            => editor._sectors = message.Current.Services.GetRequiredService<ISectorSelectionService>());

        _messenger.Register<Editor, SectorSelectionChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new SelectedSectorsChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, SectorHighlightChangedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new HighlightedSectorChangedEvent { Previous = message.Previous, Current = message.Current }));

        _messenger.Register<Editor, NotificationPostedMessage>(this, static (editor, message)
            => editor.RaiseBridgedEvent(new MessageEvent { Message = message.Text, Type = message.Type, ForceInMainWindow = message.ShowWhileInactive }));

        _messenger.Register<Editor, NotificationsClearedMessage>(this, static (editor, _)
            => editor.RaiseBridgedEvent(new MessageEvent { Message = string.Empty, Type = PopupType.None }));

        // A host that already has a session (one that another editor opened for the same level) sends no message for this editor, so the editor takes the service of that
        // session now.
        _sectors = _sessions.Current?.Services.GetRequiredService<ISectorSelectionService>();
    }

#if DEBUG
    // Chains deeper than this are logged: a subscriber of a raised event changed state through a service, whose message came back here, and so on (rule 5 of the bus in
    // docs/editor-state.md). Setters keep their equality check, so a chain ends; a deep one is worth reading.
    private const int DeepBridgeChain = 4;

    private int _bridgeDepth;
#endif

    private void RaiseBridgedEvent(IEditorEvent eventObj)
    {
#if DEBUG
        _bridgeDepth++;

        try
        {
            if (_bridgeDepth > DeepBridgeChain)
                logger.Debug("The message-to-event bridge of the editor is {Depth} events deep at {Event}.", _bridgeDepth, eventObj.GetType().Name);

            RaiseEvent(eventObj);
        }
        finally
        {
            _bridgeDepth--;
        }
#else
        RaiseEvent(eventObj);
#endif
    }
}
