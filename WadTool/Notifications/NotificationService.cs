#nullable enable

using System;
using TombLib.Utils;

namespace WadTool.Notifications;

/// <summary>
/// The notifications of one window: what is posted to it goes to the window that owns it, which shows the popup.
/// </summary>
public sealed class NotificationService : INotificationService
{
    /// <summary>Occurs once for every message that was posted, on the thread that posted it; the window that owns the service shows it.</summary>
    public event Action<Notification>? Posted;

    /// <inheritdoc/>
    public void Notify(string text, PopupType type)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);

        Posted?.Invoke(new Notification(text, type));
    }
}
