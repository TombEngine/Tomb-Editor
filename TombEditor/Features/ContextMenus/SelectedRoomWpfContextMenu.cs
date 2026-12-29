#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Extensions;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.Services;
using TombLib.Utils;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of the selected rooms of the 2D map.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="files">Exports rooms.</param>
/// <param name="rooms">Deletes, turns and merges rooms.</param>
/// <param name="clipboard">The rooms of the clipboard.</param>
/// <param name="extensions">Adds the commands of the extensions, or <see langword="null"/> without them.</param>
internal sealed class SelectedRoomWpfContextMenu(
    ICurrent<ISelectionService> selection,
    ICurrent<RoomFileInteractiveCommands> files,
    ICurrent<RoomStructureCommands> rooms,
    RoomClipboard clipboard,
    ExtensionMenuItems? extensions = null)
{
    /// <summary>Shows the menu at the pointer.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu.</returns>
    public ContextMenu Show(IWindowOwner owner, Vector2 position, UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Export rooms...", "General/Export",
            () => files.Value.ExportSelected(owner)));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Delete rooms", "General/trash",
            () => rooms.Value.Delete(selection.Value.Rooms, owner)));

        menu.Items.Add(Item("Copy rooms", "General/copy",
            () => clipboard.Copy(position)));

        menu.Items.Add(Item("Paste rooms", "General/paste",
            () => clipboard.Paste(owner, position),
            enabled: ClipboardHelper.Contains<RoomClipboardData>()));

        menu.Items.Add(Sep());

        menu.Items.Add(Item("Rotate rooms clockwise", null,
            () => rooms.Value.Transform(new RectTransformation { QuadrantRotation = -1 }, owner)));
        menu.Items.Add(Item("Rotate rooms counterclockwise", null,
            () => rooms.Value.Transform(new RectTransformation { QuadrantRotation = 1 }, owner)));
        menu.Items.Add(Item("Mirror rooms on X axis", null,
            () => rooms.Value.Transform(new RectTransformation { MirrorX = true }, owner)));
        menu.Items.Add(Item("Mirror rooms on Z axis", null,
            () => rooms.Value.Transform(new RectTransformation { MirrorX = true, QuadrantRotation = 2 }, owner)));
        menu.Items.Add(Item("Merge rooms horizontally", null,
            () => rooms.Value.MergeSelected(owner)));

        extensions?.AddTo(menu, LevelMenus.Room);
        Open(menu, target);
        return menu;
    }
}
