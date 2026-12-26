#nullable enable

using System;
using System.Numerics;
using TombEditor.Notifications;
using TombLib;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Commands.CopyPaste;

/// <summary>Copies the selected rooms and pastes those of the clipboard at a place of the 2D map.</summary>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="copy">Makes the clipboard data of the selected rooms, for the place that was clicked.</param>
/// <param name="paste">Adds the rooms of the clipboard to the level, moved by a number of sectors.</param>
internal sealed class RoomClipboard(
    INotificationService notifications,
    Func<Vector2, RoomClipboardData> copy,
    Action<RoomClipboardData, IWindowOwner, VectorInt2> paste)
{
    /// <summary>Copies the selected rooms.</summary>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    public void Copy(Vector2 position)
        => ClipboardHelper.Copy(copy(position));

    /// <summary>Pastes the rooms of the clipboard, or tells that it has none.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    public void Paste(IWindowOwner owner, Vector2 position)
    {
        if (ClipboardHelper.Get<RoomClipboardData>() is not { } data)
            notifications.NotifyOrClear("Clipboard contains no room data.", PopupType.Error);
        else
            paste(data, owner, VectorInt2.FromRounded(position - data.DropPosition));
    }
}
