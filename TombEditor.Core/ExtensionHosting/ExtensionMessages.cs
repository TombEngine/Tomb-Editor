using System;
using TombEditor.Extensions;
using TombEditor.Notifications;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Shows the messages of one extension, with its name before the text, so the user knows who says it.
/// </summary>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="name">The name of the extension.</param>
internal sealed class ExtensionMessages(INotificationService notifications, string name) : IExtensionMessages
{
    /// <inheritdoc />
    public void Show(string text, MessageKind kind = MessageKind.Information)
        => notifications.Notify($"{name}: {text}", GetPopup(kind));

    private static PopupType GetPopup(MessageKind kind) => kind switch
    {
        MessageKind.Warning => PopupType.Warning,
        MessageKind.Error => PopupType.Error,
        _ => PopupType.Info
    };
}
