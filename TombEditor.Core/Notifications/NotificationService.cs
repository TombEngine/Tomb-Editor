using CommunityToolkit.Mvvm.Messaging;
using System;
using TombLib.Utils;

namespace TombEditor.Notifications;

/// <summary>
/// Posts the messages for the user on the messenger of the editor, where the main window picks them up.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly IMessenger _messenger;

    /// <summary>
    /// Initializes a new instance of the <see cref="NotificationService"/> class.
    /// </summary>
    /// <param name="messenger">The messenger of the editor, on which the messages are announced.</param>
    public NotificationService(IMessenger messenger)
        => _messenger = messenger;

    /// <inheritdoc/>
    public void Notify(string text, PopupType type, bool showWhileInactive = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        _messenger.Send(new NotificationPostedMessage(text, type, showWhileInactive));
    }

    /// <inheritdoc/>
    public void Clear()
        => _messenger.Send(new NotificationsClearedMessage());
}
