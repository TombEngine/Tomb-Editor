using System;
using System.Windows;
using System.Windows.Threading;
using DarkUI.WPF;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;

namespace TombLib.Workbench.Wpf.Theming;

/// <summary>
/// Gives a tree list icons that follow the palette: the tree asks for the icon of a row when the row comes into view, so an image that was made for the
/// old palette stays until the factory is set again.
/// </summary>
public static class ThemedTreeIcons
{
    /// <summary>
    /// Sets the icon factory of a tree, and sets it again after each palette change for as long as the tree is in a window.
    /// </summary>
    /// <param name="tree">The tree list.</param>
    /// <param name="factory">Makes the icon of a row, as <see cref="TreeListView.IconFactory"/> does.</param>
    public static void Follow(TreeListView tree, Func<TreeListRow, object?> factory)
    {
        void Apply() => tree.IconFactory = row => factory(row);

        void HandleThemeChanged(Theme theme)
            => tree.Dispatcher.BeginInvoke(DispatcherPriority.Normal, Apply);

        Apply();

        tree.Loaded += (_, _) =>
        {
            ThemeManager.ThemeChanged -= HandleThemeChanged;
            ThemeManager.ThemeChanged += HandleThemeChanged;

            // The palette may have changed while the tree was not in a window.
            Apply();
        };

        tree.Unloaded += (_, _) => ThemeManager.ThemeChanged -= HandleThemeChanged;
    }
}
