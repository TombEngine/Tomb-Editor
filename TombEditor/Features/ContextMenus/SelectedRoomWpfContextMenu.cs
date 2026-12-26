#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Composition;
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
internal sealed class SelectedRoomWpfContextMenu(
    ICurrent<ISelectionService> selection,
    ICurrent<RoomFileInteractiveCommands> files,
    ICurrent<RoomStructureCommands> rooms,
    RoomClipboard clipboard)
{
    /// <summary>Shows the menu in the 2D map, which still has the editor and not the services.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu.</returns>
    public static ContextMenu Show(Editor editor, IWindowOwner owner, Vector2 position, UIElement? target)
        => DockPanels.CreateMapMenu<SelectedRoomWpfContextMenu>(editor, editor.Service<LevelSession>().Services).Show(owner, position, target);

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

        Open(menu, target);
        return menu;
    }
}
