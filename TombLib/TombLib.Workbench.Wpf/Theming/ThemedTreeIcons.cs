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
    /// <remarks>
    /// The palette event is static, so the follower holds the tree only weakly and takes itself off the event when the tree has gone: a tree that is never unloaded (a host that is
    /// disposed with it still in a window) is not kept alive by the subscription.
    /// </remarks>
    /// <param name="tree">The tree list.</param>
    /// <param name="factory">Makes the icon of a row, as <see cref="TreeListView.IconFactory"/> does.</param>
    public static void Follow(TreeListView tree, Func<TreeListRow, object?> factory)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(factory);

        var follower = new Follower(tree, factory);

        follower.Apply();

        tree.Loaded += (_, _) => follower.Subscribe();
        tree.Unloaded += (_, _) => follower.Unsubscribe();
    }

    private sealed class Follower
    {
        private readonly WeakReference<TreeListView> _tree;
        private readonly Func<TreeListRow, object?> _factory;

        public Follower(TreeListView tree, Func<TreeListRow, object?> factory)
        {
            _tree = new WeakReference<TreeListView>(tree);
            _factory = factory;
        }

        public void Apply()
        {
            if (_tree.TryGetTarget(out TreeListView? tree))
                tree.IconFactory = row => _factory(row);
        }

        public void Subscribe()
        {
            ThemeManager.ThemeChanged -= HandleThemeChanged;
            ThemeManager.ThemeChanged += HandleThemeChanged;

            // The palette may have changed while the tree was not in a window.
            Apply();
        }

        public void Unsubscribe()
            => ThemeManager.ThemeChanged -= HandleThemeChanged;

        private void HandleThemeChanged(Theme theme)
        {
            if (!_tree.TryGetTarget(out TreeListView? tree))
            {
                Unsubscribe();

                return;
            }

            tree.Dispatcher.BeginInvoke(DispatcherPriority.Normal, Apply);
        }
    }
}
