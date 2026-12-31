namespace TombEditor.Notifications;

/// <summary>
/// Sent on the messenger of the program when the message that is shown to the user was removed (<see cref="INotificationService.Clear"/>). It is sent for every call, also when no
/// message is shown.
/// </summary>
public sealed record NotificationsClearedMessage;
