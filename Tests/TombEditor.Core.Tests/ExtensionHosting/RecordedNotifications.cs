using TombEditor.Notifications;
using TombLib.Utils;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// Keeps the messages for the user instead of showing them.
/// </summary>
internal sealed class RecordedNotifications : INotificationService
{
    /// <summary>Gets the messages in their order.</summary>
    public List<(PopupType Type, string Text)> All { get; } = [];

    /// <inheritdoc />
    public void Notify(string text, PopupType type, bool showWhileInactive = false)
        => All.Add((type, text));

    /// <inheritdoc />
    public void Refuse(string text, PopupType type)
        => All.Add((type, text));

    /// <inheritdoc />
    public void Clear() { }
}
