using TombEditor.Notifications;
using TombLib.Extensions;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Shows the messages of the extensions as popups over the level.
/// </summary>
/// <param name="notifications">Shows messages to the user.</param>
public sealed class EditorExtensionMessages(INotificationService notifications) : IExtensionMessages
{
    /// <inheritdoc />
    public void Show(string text, MessageKind kind = MessageKind.Information)
        => notifications.Notify(text, GetPopup(kind), showWhileInactive: kind is MessageKind.Error);

    private static PopupType GetPopup(MessageKind kind) => kind switch
    {
        MessageKind.Warning => PopupType.Warning,
        MessageKind.Error => PopupType.Error,
        _ => PopupType.Info
    };
}
