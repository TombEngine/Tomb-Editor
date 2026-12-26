#nullable enable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Commands.Objects;
using TombEditor.Sessions;
using TombLib;
using TombLib.Icons;
using TombLib.LevelData;
using Application = System.Windows.Application;
using Image = System.Windows.Controls.Image;
using MenuItem = System.Windows.Controls.MenuItem;

namespace TombEditor.Features.ContextMenus;

/// <summary>
/// Shared helpers for the WPF context menus of the editor.
/// Each context menu builds its items in code (it captures the
/// runtime target passed in at right-click time) and opens itself at the
/// supplied physical screen point. The two helpers here build a menu
/// item and open a menu at a point, so each menu file stays focused on
/// its item list.
/// </summary>
internal static class WpfContextMenuHelper
{
    /// <summary>
    /// Build a <see cref="MenuItem"/> with the supplied header, optional
    /// icon path (e.g. <c>"General/paste"</c>), click handler,
    /// enabled and checked flags.
    /// </summary>
    public static MenuItem Item(string header, string? iconPath, Action onClick,
                                bool enabled = true, bool isChecked = false)
    {
        var item = new MenuItem
        {
            Header      = header,
            IsEnabled   = enabled,
            IsChecked   = isChecked,
            IsCheckable = isChecked,
        };
        ApplyImplicitStyle(item);
        if (iconPath != null)
        {
            var image = new Image { Source = IconSources.LoadLive(iconPath) };
            ApplyIconStyle(image);
            item.Icon = image;
        }
        item.Click += (_, _) => onClick();
        return item;
    }

    /// <summary>
    /// Build the item that adds a flyby camera to a sector. The camera follows the selected one, which renumbers the cameras after it, in one undo step.
    /// </summary>
    public static MenuItem FlybyCameraItem(ICurrent<ObjectPlacement> placement, Room room, VectorInt2 sector)
        => Item("Add flyby camera", "Objects/movie_projector", () => placement.Value.AddFlybyCamera(room, sector));

    /// <summary>
    /// Build a styled separator that matches the active DarkUI theme.
    /// </summary>
    public static Separator Sep()
    {
        var sep = new Separator();
        var style = Application.Current?.TryFindResource(System.Windows.Controls.MenuItem.SeparatorStyleKey) as Style;
        if (style != null)
            sep.Style = style;
        return sep;
    }

    /// <summary>
    /// Opens a menu at the pointer.
    /// </summary>
    /// <remarks>
    /// WPF takes the pointer in the pixels of the screen, so the menu lies under it at every scale and on every monitor.
    /// The offsets of an absolute point count in the scale of the window that the menu gets, which is not the scale of any window that is open before.
    /// </remarks>
    /// <param name="menu">The menu.</param>
    /// <param name="target">The view that was clicked: the menu gets the scale of its monitor.</param>
    public static void Open(ContextMenu menu, UIElement? target)
    {
        ApplyImplicitStyle(menu);
        menu.PlacementTarget = target;
        menu.Placement = PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private static void ApplyImplicitStyle(FrameworkElement element)
    {
        if (element.Style != null)
            return;
        var style = Application.Current?.TryFindResource(element.GetType()) as Style;
        if (style != null)
            element.Style = style;
    }

    private static void ApplyIconStyle(Image image)
    {
        var style = Application.Current?.TryFindResource("SmallImageIcon") as Style;
        if (style != null)
            image.Style = style;
    }
}
