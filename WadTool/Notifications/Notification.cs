#nullable enable

using TombLib.Utils;

namespace WadTool.Notifications;

/// <summary>A message for the user that was posted to the notifications of a window (<see cref="INotificationService.Notify"/>).</summary>
/// <param name="Text">The text, never empty.</param>
/// <param name="Type">The kind of the message.</param>
public sealed record Notification(string Text, PopupType Type);
