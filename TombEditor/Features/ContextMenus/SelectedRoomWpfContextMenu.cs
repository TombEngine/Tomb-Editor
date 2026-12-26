#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombLib;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Features.ContextMenus;

internal static class SelectedRoomWpfContextMenu
{
    public static ContextMenu Show(Editor editor, IWindowOwner owner,
                                   Vector2 position, UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Export rooms...", "General/Export",
            () => RoomFileInteractiveCommands.Export(editor, editor.SelectedRooms, owner)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Delete rooms", "General/trash",
            () => RoomInteractiveCommands.Delete(editor, editor.SelectedRooms, owner)));

        menu.Items.Add(Item("Copy rooms", "General/copy",
            () => ClipboardHelper.Copy(new RoomClipboardData(editor, position))));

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

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Rotate rooms clockwise", null,
            () => RoomInteractiveCommands.Transform(editor, new RectTransformation { QuadrantRotation = -1 }, owner)));
        menu.Items.Add(Item("Rotate rooms counterclockwise", null,
            () => RoomInteractiveCommands.Transform(editor, new RectTransformation { QuadrantRotation = 1 }, owner)));
        menu.Items.Add(Item("Mirror rooms on X axis", null,
            () => RoomInteractiveCommands.Transform(editor, new RectTransformation { MirrorX = true }, owner)));
        menu.Items.Add(Item("Mirror rooms on Z axis", null,
            () => RoomInteractiveCommands.Transform(editor, new RectTransformation { MirrorX = true, QuadrantRotation = 2 }, owner)));
        menu.Items.Add(Item("Merge rooms horizontally", null,
            () => RoomInteractiveCommands.Merge(editor, editor.SelectedRooms, owner)));

        Open(menu, target);
        return menu;
    }
}
