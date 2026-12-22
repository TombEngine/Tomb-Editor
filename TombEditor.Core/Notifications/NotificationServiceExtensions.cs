using TombLib.Utils;

namespace TombEditor.Notifications;

/// <summary>
/// Helpers over <see cref="INotificationService"/>.
/// </summary>
public static class NotificationServiceExtensions
{
    /// <summary>Shows the user a message in place of the one that is shown, or removes the message that is shown when the text is empty.</summary>
    /// <param name="notifications">The notifications.</param>
    /// <param name="text">The text, or an empty text (or <see langword="null"/>) to remove the message that is shown.</param>
    /// <param name="type">The kind of the message.</param>
    /// <param name="showWhileInactive">Whether the main window shows the message while another window of the program is active.</param>
    public static void NotifyOrClear(this INotificationService notifications, string? text, PopupType type, bool showWhileInactive = false)
    {
        if (string.IsNullOrEmpty(text))
            notifications.Clear();
        else
            notifications.Notify(text, type, showWhileInactive);
    }
}
