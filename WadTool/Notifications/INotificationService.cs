#nullable enable

using TombLib.Utils;

namespace WadTool.Notifications;

/// <summary>
/// Tells the user something in passing: a short message that one window shows as a popup over its 3D view, which is no dialog and asks nothing.
/// </summary>
/// <remarks>
/// Every window of WadTool that shows such messages has a service of its own: the main window one for the program, each editor one for as long as it is open. A message is
/// shown by the window whose service it was posted to, and by no other. The service keeps nothing: the same text posted twice is shown twice. Post on the UI thread.
/// </remarks>
public interface INotificationService
{
    /// <summary>Shows the user a message, in place of the one that the window shows.</summary>
    /// <param name="text">The text; it is not empty.</param>
    /// <param name="type">The kind of the message, which gives the popup its title and color.</param>
    void Notify(string text, PopupType type);
}
