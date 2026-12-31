#nullable enable
using System;
using System.Linq;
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
    // What a click on an item does. The menu takes it away from its items when it closes.
    private static readonly DependencyProperty ActionProperty
        = DependencyProperty.RegisterAttached("Action", typeof(Action), typeof(WpfContextMenuHelper));

    // What makes the items that are not of this class let go of what was clicked.
    private static readonly DependencyProperty ForgetProperty
        = DependencyProperty.RegisterAttached("Forget", typeof(Action), typeof(WpfContextMenuHelper));

    /// <summary>Sets what the menu calls when it lets go of what was clicked: after it has closed, or when its level is closed.</summary>
    /// <param name="menu">The menu.</param>
    /// <param name="forget">Lets go of what was clicked.</param>
    public static void SetForget(ContextMenu menu, Action forget)
        => menu.SetValue(ForgetProperty, forget);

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
        item.SetValue(ActionProperty, onClick);
        item.Click += static (sender, _) => (((MenuItem)sender).GetValue(ActionProperty) as Action)?.Invoke();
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
        menu.Closed += OnClosed;
        menu.IsOpen = true;
    }

    /// <summary>
    /// Closes a menu whose level is closed. Its items do nothing any more, and they hold nothing of the level.
    /// </summary>
    /// <param name="menu">The menu.</param>
    public static void Close(ContextMenu menu)
    {
        menu.IsOpen = false;
        ForgetActions(menu);
    }

    // WPF raises the click of an item before it reports the menu as closed.
    private static void OnClosed(object sender, RoutedEventArgs e)
    {
        var menu = (ContextMenu)sender;

        menu.Closed -= OnClosed;
        ForgetActions(menu);
    }

    // The actions hold the object or the room that was clicked, and with it the whole level. WPF can hold a menu after it has closed, as the last place of the mouse or of the focus.
    private static void ForgetActions(ContextMenu menu)
    {
        foreach (MenuItem item in menu.Items.OfType<MenuItem>())
            item.ClearValue(ActionProperty);

        (menu.GetValue(ForgetProperty) as Action)?.Invoke();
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
