#nullable enable

using TombLib.Extensions;
using TombLib.Utils;
using WadTool.Notifications;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Shows the messages of the extensions as popups over the preview of the main window.
/// </summary>
/// <param name="notifications">The notifications of the main window.</param>
public sealed class WadToolExtensionMessages(INotificationService notifications) : IExtensionMessages
{
    /// <inheritdoc />
    public void Show(string text, MessageKind kind = MessageKind.Information)
        => notifications.Notify(text, GetPopup(kind));

    private static PopupType GetPopup(MessageKind kind) => kind switch
    {
        MessageKind.Warning => PopupType.Warning,
        MessageKind.Error => PopupType.Error,
        _ => PopupType.Info
    };
}
