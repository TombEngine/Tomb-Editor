using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Controls;

/// <summary>Shift and the arrow keys in the object list: they grow and shrink the selected range, as Shift and a click do.</summary>
[TestClass]
[DoNotParallelize]
public sealed class WadTreeViewTests
{
    [TestMethod]
    public void ShiftAndAnArrowKeyGrowAndShrinkTheRange()
    {
        Run((view, window) =>
        {
            WadTreeNode[] nodes = [.. view.RootNodes[0].Children];
            Assert.IsTrue(nodes.Length >= 3, "The wad has objects to select.");
            Select(view, nodes[0]);

            Assert.IsTrue(window.Press(Key.Down, ModifierKeys.Shift));
            CollectionAssert.AreEqual(nodes[..2], Selected(view));

            window.Press(Key.Down, ModifierKeys.Shift);
            CollectionAssert.AreEqual(nodes[..3], Selected(view));
            Assert.AreSame(nodes[2], Focused(), "The next key goes on from the end of the range.");

            window.Press(Key.Up, ModifierKeys.Shift);
            CollectionAssert.AreEqual(nodes[..2], Selected(view));

            window.Press(Key.Up, ModifierKeys.Shift);
            window.Press(Key.Up, ModifierKeys.Shift);
            CollectionAssert.AreEqual(new[] { view.RootNodes[0], nodes[0] }, Selected(view), "The range turns around at its start.");

            window.Press(Key.Up, ModifierKeys.Shift);
            CollectionAssert.AreEqual(new[] { view.RootNodes[0], nodes[0] }, Selected(view), "The list has no row above.");
        });
    }

    [TestMethod]
    public void TheRangePassesTheObjectsOfAClosedGroup()
    {
        Run((view, window) =>
        {
            view.RootNodes[1].IsExpanded = false;
            Select(view, view.RootNodes[0].Children[^1]);

            window.Press(Key.Down, ModifierKeys.Shift);
            window.Press(Key.Down, ModifierKeys.Shift);

            CollectionAssert.AreEqual(new[] { view.RootNodes[0].Children[^1], view.RootNodes[1], view.RootNodes[2] }, Selected(view));
        });
    }

    [TestMethod]
    public void ShiftAndAClickPassTheObjectsOfAClosedGroup_AndTheKeysGoOnFromTheClickedRow()
    {
        Run((view, window) =>
        {
            WadTreeNode first = view.RootNodes[0].Children[^1];
            view.RootNodes[1].IsExpanded = false;
            Select(view, first);

            ShiftClick(view, view.RootNodes[2]);
            CollectionAssert.AreEqual(new[] { first, view.RootNodes[1], view.RootNodes[2] }, Selected(view), "The hidden objects are not selected, so Delete leaves them.");
            Assert.AreSame(view.RootNodes[2], Focused());

            window.Press(Key.Up, ModifierKeys.Shift);
            CollectionAssert.AreEqual(new[] { first, view.RootNodes[1] }, Selected(view), "The next key goes on from the end of the range.");
        });
    }

    [TestMethod]
    public void ARangeWhoseStartWasHidden_StartsAtTheClosedGroup()
    {
        Run((view, _) =>
        {
            Select(view, view.RootNodes[1].Children[0]);
            view.RootNodes[1].IsExpanded = false;
            InputWindow.Flush();

            ShiftClick(view, view.RootNodes[2]);

            CollectionAssert.AreEqual(new[] { view.RootNodes[1], view.RootNodes[2] }, Selected(view));
        });
    }

    private static void ShiftClick(WadTreeView view, WadTreeNode node)
        => InputWindow.Hold(ModifierKeys.Shift, () => InputWindow.Click(InputWindow.Find<TextBlock>(InputWindow.Find<TreeViewItem>(view).Single(item => ReferenceEquals(item.DataContext, node))).First()));

    [TestMethod]
    public void AListForOneObjectSelectsNoRange()
    {
        Run((view, window) =>
        {
            view.MultiSelect = false;
            Select(view, view.RootNodes[0].Children[0]);

            Assert.IsFalse(window.Press(Key.Down, ModifierKeys.Shift), "The list keeps its own keys.");
            Assert.AreEqual(1, Selected(view).Length);
        });
    }

    [TestMethod]
    public void OnlyEnterInTheSearchGoesToTheNextMatch_AndEscapeClosesTheSearch()
    {
        Run((view, _) =>
        {
            WadTreeNode[] nodes = [.. view.RootNodes[0].Children];
            var search = (SearchBox)view.FindName("tbSearch");

            Select(view, nodes[0]);
            ((Button)view.FindName("butSearch")).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            InputWindow.Flush();
            Assert.IsTrue(search.IsKeyboardFocused);

            search.Text = nodes[2].Text;
            InputWindow.Flush();
            CollectionAssert.AreEqual(new[] { nodes[0] }, Selected(view), "Typing selects nothing.");

            Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Enter));
            CollectionAssert.AreEqual(new[] { nodes[2] }, Selected(view));
            Assert.IsTrue(search.IsVisible);

            Assert.IsTrue(SyntheticKeyEvents.Press(search, Key.Escape));
            Assert.IsFalse(search.IsVisible);
            CollectionAssert.AreEqual(new[] { nodes[2] }, Selected(view));
        });
    }

    private static void Run(Action<WadTreeView, InputWindow> body)
    {
        StaUiThread.Run(() =>
        {
            var view = new WadTreeView { Wad = WadFixture.Create() };
            using var window = new InputWindow(view, 400.0, 700.0);

            body(view, window);
        });
    }

    private static void Select(WadTreeView view, WadTreeNode node)
    {
        view.Select((IWadObjectId)node.Tag!);
        InputWindow.Flush();
        InputWindow.Focus(InputWindow.Find<TreeViewItem>(view).Single(item => ReferenceEquals(item.DataContext, node)));
        CollectionAssert.AreEqual(new[] { node }, Selected(view));
    }

    private static object? Focused()
        => (Keyboard.FocusedElement as TreeViewItem)?.DataContext;

    private static WadTreeNode[] Selected(WadTreeView view)
        => [.. WadTreeView.CollectAllNodes(view.RootNodes).Where(static node => node.IsSelected)];
}
