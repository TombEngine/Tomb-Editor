#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands.CopyPaste;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of the free space of the 2D map.</summary>
/// <param name="clipboard">The rooms of the clipboard.</param>
internal sealed class Space2DMapWpfContextMenu(RoomClipboard clipboard)
{
    /// <summary>Shows the menu in the 2D map, which still has the editor and not the services.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu.</returns>
    public static ContextMenu Show(Editor editor, IWindowOwner owner, Vector2 position, UIElement? target)
        => DockPanels.CreateMapMenu<Space2DMapWpfContextMenu>(editor, editor.Service<LevelSession>().Services).Show(owner, position, target);

    /// <summary>Shows the menu at the pointer.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="position">The place in the map that was clicked, in sectors.</param>
    /// <param name="target">The view that was clicked.</param>
    /// <returns>The menu.</returns>
    public ContextMenu Show(IWindowOwner owner, Vector2 position, UIElement? target)
    {
        var menu = new ContextMenu();

        menu.Items.Add(Item("Paste rooms", "General/paste",
            () => clipboard.Paste(owner, position),
            enabled: ClipboardHelper.Contains<RoomClipboardData>()));

        Open(menu, target);
        return menu;
    }
}
