#nullable enable

using System.Numerics;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombLib;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Commands.CopyPaste;

/// <summary>Copies the selected rooms and pastes those of the clipboard at a place of the 2D map.</summary>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="level">Copies the rooms of the open level and adds copies to it.</param>
internal sealed class RoomClipboard(INotificationService notifications, ICurrent<LevelClipboard> level)
{
    /// <summary>Copies the selected rooms.</summary>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    public void Copy(Vector2 position)
        => ClipboardHelper.Copy(level.Value.CopyRooms(position));

    /// <summary>Pastes the rooms of the clipboard, or tells that it has none.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    public void Paste(IWindowOwner owner, Vector2 position)
    {
        if (ClipboardHelper.Get<RoomClipboardData>() is not { } data)
            notifications.NotifyOrClear("Clipboard contains no room data.", PopupType.Error);
        else
            level.Value.PasteRooms(data, owner, VectorInt2.FromRounded(position - data.DropPosition));
    }
}
