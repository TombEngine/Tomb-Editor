using TombLib.Utils;

namespace TombEditor.Notifications;

/// <summary>
/// Sent on the messenger of the program when a message for the user was posted (<see cref="INotificationService.Notify"/>). It is sent once per post, also for a text equal to the one
/// before.
/// </summary>
/// <param name="Text">The text, never empty.</param>
/// <param name="Type">The kind of the message.</param>
/// <param name="ShowWhileInactive">Whether the main window shows the message while another window of the program is active.</param>
public sealed record NotificationPostedMessage(string Text, PopupType Type, bool ShowWhileInactive)
{
    /// <summary>Gets a value indicating whether the message says why something is not done (<see cref="INotificationService.Refuse"/>).</summary>
    public bool IsRefusal { get; init; }
}
