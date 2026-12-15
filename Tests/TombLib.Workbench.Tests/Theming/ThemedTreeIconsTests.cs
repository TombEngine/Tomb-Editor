using System.Runtime.CompilerServices;
using System.Windows;
using DarkUI.WPF;
using Nickelony.Toolkit.TreeList;
using Nickelony.Toolkit.TreeList.Wpf;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Theming;

namespace TombLib.Workbench.Tests.Theming;

/// <summary>
/// The icons of a tree list follow the palette (plan phase 10; phase 9 visual/iris review 8): the follower listens to a static event, so it must not keep a tree alive that nobody uses.
/// </summary>
[TestClass]
public class ThemedTreeIconsTests
{
    private sealed record Item(string Name, IReadOnlyList<Item> Children);

    [TestMethod]
    public void ATreeThatWasLoaded_AndIsNeverUnloaded_IsNotKeptAliveByThePaletteEvent()
        => WpfTestHost.Run(() =>
        {
            WeakReference tree = MakeLoadedTree();

            for (int i = 0; i < 3; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }

            Assert.IsFalse(tree.IsAlive, "The static ThemeDefinitionChanged event does not hold the tree.");
        });

    [TestMethod]
    public void ALoadedTree_AsksForItsIconsAgainAfterAPaletteChange()
        => WpfTestHost.Run(() =>
        {
            int calls = 0;
            var source = new DelegateTreeListSource<Item, string>(item => item.Name, () => [new("a.txt", [])], item => item.Children);

            using var controller = new TreeListController<Item, string>(source, new TreeListControllerHooks<Item> { DescribeItem = item => new TreeListItemDescriptor(item.Name) });
            using var tree = new TreeListView(controller);

            ThemedTreeIcons.Follow(tree, _ =>
            {
                calls++;

                return null;
            });

            tree.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

            var window = new Window { Content = tree, Width = 300, Height = 200, Left = -10000, Top = -10000, WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };

            try
            {
                window.Show();
                WpfTestHost.WaitUntil(() => calls > 0, "the rows to ask for their icons");

                int before = calls;

                // The follower sets the same factory again after the palette change, once the dispatcher is idle, and the setter makes every visible row ask again.
                ThemeManager.Apply(Theme.Dark);
                WpfTestHost.WaitUntil(() => calls > before, "the rows to ask again");
            }
            finally
            {
                tree.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                window.Close();
            }
        });

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MakeLoadedTree()
    {
        var source = new DelegateTreeListSource<Item, string>(item => item.Name, () => [new("a.txt", [])], item => item.Children);
        var controller = new TreeListController<Item, string>(source, new TreeListControllerHooks<Item> { DescribeItem = item => new TreeListItemDescriptor(item.Name) });
        var tree = new TreeListView(controller);

        ThemedTreeIcons.Follow(tree, _ => null);

        // Loaded subscribes to the palette event; nothing ever unloads this tree.
        tree.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));

        return new WeakReference(tree);
    }
}
