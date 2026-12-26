#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TombLib;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Features.ContextMenus;

internal static class Space2DMapWpfContextMenu
{
    public static ContextMenu Show(Editor editor, IWindowOwner owner,
                                   Vector2 position, UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Paste rooms", "General/paste",
            () =>
            {
                var data = ClipboardHelper.Get<RoomClipboardData>();
                if (data == null)
                    editor.SendMessage("Clipboard contains no room data.", PopupType.Error);
                else
                    data.Paste(owner, editor, VectorInt2.FromRounded(position - data.DropPosition));
            },
            enabled: ClipboardHelper.Contains<RoomClipboardData>()));

        Open(menu, target);
        return menu;
    }
}
