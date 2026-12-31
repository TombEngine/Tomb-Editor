using TombLib.Utils;

namespace TombEditor.Notifications;

/// <summary>
/// Tells the user something in passing: a short message that the main window shows as a popup over the level view, which is no dialog and asks nothing. One instance serves the
/// whole program, whichever level is open.
/// </summary>
/// <remarks>
/// A notification is announced on the messenger of the program (<see cref="NotificationPostedMessage"/>, <see cref="NotificationsClearedMessage"/>) and kept nowhere: the same text
/// posted twice is shown twice. The recipients run on the thread that posts, so post on the UI thread.
/// </remarks>
public interface INotificationService
{
    /// <summary>Shows the user a message, in place of the one that is shown.</summary>
    /// <param name="text">The text; it is not empty (<see cref="Clear"/> removes the message that is shown).</param>
    /// <param name="type">The kind of the message, which gives the popup its title and color.</param>
    /// <param name="showWhileInactive">
    /// Whether the main window shows the message while another window of the program is active, for a message about the work of that window; otherwise the message is dropped then.
    /// </param>
    void Notify(string text, PopupType type, bool showWhileInactive = false);

    /// <summary>
    /// Shows the user why something that they asked for is not done: nothing suitable is selected, for example. It looks as with <see cref="Notify"/>; an extension that runs a command learns from
    /// it that the command did nothing.
    /// </summary>
    /// <param name="text">The text; it is not empty.</param>
    /// <param name="type">The kind of the message.</param>
    void Refuse(string text, PopupType type);

    /// <summary>Removes the message that is shown, if any.</summary>
    void Clear();
}
