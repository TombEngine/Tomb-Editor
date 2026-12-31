#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands.CopyPaste;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of the free space of the 2D map and of the rooms that are not selected.</summary>
/// <param name="clipboard">The rooms of the clipboard.</param>
/// <param name="extensions">Adds the commands of the extensions, or <see langword="null"/> without them.</param>
internal sealed class Space2DMapWpfContextMenu(RoomClipboard clipboard, ExtensionMenuItems? extensions = null)
{
    /// <summary>Shows the menu at the pointer.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    /// <param name="room">The room that was clicked, or <see langword="null"/>.</param>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu.</returns>
    public ContextMenu Show(IWindowOwner owner, Vector2 position, Room? room, UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Paste rooms", "General/paste",
            () => clipboard.Paste(owner, position),
            enabled: ClipboardHelper.Contains<RoomClipboardData>()));

        if (room is not null)
            extensions?.AddTo(menu, LevelMenus.Room, new ClickedPart(room));

        Open(menu, target);
        return menu;
    }
}
