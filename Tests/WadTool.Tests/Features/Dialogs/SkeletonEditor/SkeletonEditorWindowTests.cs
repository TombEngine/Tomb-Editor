using System;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.Wad;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.SkeletonEditor;

/// <summary>The bone tree of the skeleton editor under the mouse and the keyboard.</summary>
[TestClass]
[DoNotParallelize]
public sealed class SkeletonEditorWindowTests
{
    private static readonly WadMoveableId s_id = new(35);

    [TestMethod]
    public void TheRightButtonSelectsTheBoneThatTheMenuActsOn()
    {
        Run((editor, tree, _, _) =>
        {
            TreeViewItem[] rows = [.. InputWindow.Find<TreeViewItem>(tree)];
            Select(rows[0]);

            InputWindow.Click(InputWindow.Find<TextBlock>(rows[1]).First(), MouseButton.Right);

            Assert.AreSame(rows[1].DataContext, tree.SelectedItem);
            Assert.IsTrue(((BoneTreeNode)rows[1].DataContext).IsSelected);
        });
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ControlAndAnArrowKeyMoveTheBone_FromTheTreeAndFromANumberBox(bool fromTree)
    {
        Run((editor, tree, view, window) =>
        {
            Select(InputWindow.Find<TreeViewItem>(tree).Last());
            BoneTreeNode bone = (BoneTreeNode)tree.SelectedItem;
            int place = PlaceOf(bone);
            Assert.IsTrue(place >= 2, "The bone can move twice.");

            if (!fromTree)
                InputWindow.Focus(InputWindow.Find<TextBox>(view).First(static box => box.IsVisible && !box.IsReadOnly));

            for (int move = 1; move <= 2; move++)
            {
                Assert.IsTrue(window.Press(Key.Up, ModifierKeys.Control));
                Assert.AreSame(bone.BoneNode, ((BoneTreeNode)tree.SelectedItem).BoneNode, "The bone stays selected.");
                Assert.AreEqual(place - move, PlaceOf((BoneTreeNode)tree.SelectedItem));
                Assert.AreEqual(fromTree, tree.IsKeyboardFocusWithin);
            }

            Assert.IsTrue(window.Press(Key.Down, ModifierKeys.Control));
            Assert.AreEqual(place - 1, PlaceOf((BoneTreeNode)tree.SelectedItem));

            if (fromTree)
                Assert.IsFalse(window.Press(Key.Up), "The arrow keys alone go through the tree.");
        });
    }

    // The label of a bone starts with its place in the list.
    private static int PlaceOf(BoneTreeNode node)
        => int.Parse(node.Text[..node.Text.IndexOf(':')]);

    private static void Select(TreeViewItem row)
    {
        row.IsSelected = true;
        InputWindow.Focus(row);
    }

    private static void Run(Action<SkeletonEditorWindowViewModel, TreeView, SkeletonEditorWindow, InputWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var host = new WadToolTestHost();
            var wad = WadFixture.Create();
            wad.Moveables[s_id].Bones.ForEach(static bone => bone.OpCode = WadLinkOpcode.NotUseStack);
            host.Wads.Destination = wad;

            var editor = new SkeletonEditorWindowViewModel(host.OpenEditor(s_id), host.Session.Configuration, host.Editors);
            var view = new SkeletonEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 820.0, 700.0);

            body(editor, (TreeView)view.FindName("treeSkeleton"), view, window);
        }));
    }
}
