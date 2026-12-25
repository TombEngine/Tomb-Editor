using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Utils;

namespace TombEditor.Notifications;

/// <summary>
/// Posts the messages for the user on the messenger of the editor, where the main window picks them up. Work in the background posts messages too, so they are announced on the UI
/// thread, to which the views belong; the caller goes on when everybody heard the message.
/// </summary>
public sealed class NotificationService : INotificationService
{
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    /// <summary>
    /// Initializes a new instance of the <see cref="NotificationService"/> class.
    /// </summary>
    /// <param name="messenger">The messenger of the editor, on which the messages are announced.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, on which the messages are announced; without one, they are announced on the thread that posts them.</param>
    public NotificationService(IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _messenger = messenger;
        _dispatcher = dispatcher;
    }

    /// <inheritdoc/>
    public void Notify(string text, PopupType type, bool showWhileInactive = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        Announce(new NotificationPostedMessage(text, type, showWhileInactive));
    }

    /// <inheritdoc/>
    public void Clear()
        => Announce(new NotificationsClearedMessage());

    private void Announce<TMessage>(TMessage message) where TMessage : class
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            _messenger.Send(message);
            return;
        }

        bool isDelivered = false;

        try
        {
            _dispatcher.Invoke(() =>
            {
                isDelivered = true;
                _messenger.Send(message);
            });
        }
        catch (OperationCanceledException) when (!isDelivered)
        {
            // The UI thread has ended with the program, so nobody is left to read the message.
        }
    }
}
