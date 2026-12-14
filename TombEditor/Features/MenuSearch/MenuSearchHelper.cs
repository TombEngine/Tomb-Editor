#nullable enable

using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Threading;

namespace TombEditor.Features.MenuSearch;

/// <summary>Finds a menu entry by its text and opens the menus leading to it.</summary>
public static class MenuSearchHelper
{
    /// <summary>
    /// Opens the submenus leading to the first enabled entry whose text contains the request and
    /// highlights that entry. Returns the menu that holds the entry, or null when nothing matches.
    /// </summary>
    public static MenuItem? FindAndOpen(ItemsControl items, string request)
    {
        if (FindEnabled(items, request) is not { } match)
            return null;

        var holder = match.Parent as MenuItem;

        for (var submenu = holder; submenu is not null; submenu = submenu.Parent as MenuItem)
            submenu.IsSubmenuOpen = true;

        match.Dispatcher.BeginInvoke(() => match.Focus(), DispatcherPriority.Input);

        return holder;
    }

    /// <summary>Finds the first enabled entry, in the order of the menus, whose text contains the request, without opening anything.</summary>
    /// <param name="items">The menu, or the entry whose submenu is searched.</param>
    /// <param name="request">The text to look for, in any case; it is not matched when empty.</param>
    /// <returns>The entry, or <see langword="null"/> when nothing matches.</returns>
    internal static MenuItem? FindEnabled(ItemsControl items, string request)
    {
        if (string.IsNullOrEmpty(request))
            return null;

        foreach (var menuItem in items.Items.OfType<MenuItem>())
        {
            if (menuItem.HasItems)
            {
                if (FindEnabled(menuItem, request) is { } nested)
                    return nested;
            }
            else if (menuItem.IsEnabled && GetText(menuItem).Contains(request, StringComparison.InvariantCultureIgnoreCase))
            {
                return menuItem;
            }
        }

        return null;
    }

    private static string GetText(MenuItem item) => (item.Header?.ToString() ?? string.Empty).Replace("_", string.Empty);
}
