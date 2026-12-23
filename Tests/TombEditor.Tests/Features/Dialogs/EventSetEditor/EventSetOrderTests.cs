using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>Dragging in the list of the event sets gives a set any place, not only one in a folder.</summary>
[TestClass]
[DoNotParallelize]
public class EventSetOrderTests
{
    [TestMethod]
    public void ASetCanGoBetweenOthersAndToTheEnd()
        => Run((viewModel, order) =>
        {
            viewModel.MoveNode(viewModel.TreeRoots[2], viewModel.TreeRoots[0], SetDropPlace.After);
            Assert.AreEqual("A,C,B", order());

            viewModel.MoveNode(viewModel.TreeRoots[1], viewModel.TreeRoots[0], SetDropPlace.Before);
            Assert.AreEqual("C,A,B", order());

            viewModel.MoveNode(viewModel.TreeRoots[0], null);
            Assert.AreEqual("A,B,C", order());
        });

    [TestMethod]
    public void ASetKeepsItsSelectionWhenItMoves()
        => Run((viewModel, order) =>
        {
            viewModel.SelectedSet = viewModel.TreeRoots[2].Set;

            EventSet? selected = viewModel.SelectedSet;

            viewModel.MoveNode(viewModel.TreeRoots[2], viewModel.TreeRoots[0], SetDropPlace.Before);

            Assert.AreEqual("C,A,B", order());
            Assert.AreSame(selected, viewModel.SelectedSet);
        });

    [TestMethod]
    public void ASetCanGoBesideASetInAFolder_AndAFolderNeverIntoItself()
        => Run((viewModel, order) =>
        {
            SetTreeNode folder = viewModel.TreeRoots.Single(static node => node.IsFolder);
            SetTreeNode inside = folder.Children.Single();
            SetTreeNode set = viewModel.TreeRoots.First(static node => !node.IsFolder);

            Assert.IsFalse(viewModel.CanMoveNode(folder, folder, SetDropPlace.Into));
            Assert.IsFalse(viewModel.CanMoveNode(folder, inside, SetDropPlace.Before));
            Assert.IsFalse(viewModel.CanMoveNode(set, inside, SetDropPlace.Into), "A set holds nothing.");
            Assert.IsTrue(viewModel.CanMoveNode(set, inside, SetDropPlace.Before));

            viewModel.MoveNode(set, inside, SetDropPlace.Before);

            CollectionAssert.AreEqual(new[] { set, inside }, folder.Children);
            Assert.AreEqual("Folder", set.Set?.Folder);
        },
        folderOfLast: "Folder");

    private static void Run(Action<EventSetEditorWindowViewModel, Func<string>> body, string folderOfLast = "")
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using Editor editor = UndoTestSupport.CreateEditor();
            List<EventSet> sets = editor.Level.Settings.VolumeEventSets;

            foreach (string name in new[] { "A", "B", "C" })
                sets.Add(new VolumeEventSet { Name = name });

            sets[^1].Folder = folderOfLast;

            var viewModel = new EventSetEditorWindowViewModel(editor, global: false);

            try
            {
                body(viewModel, () => string.Join(",", editor.Level.Settings.VolumeEventSets.Select(static set => set.Name)));
            }
            finally
            {
                viewModel.OnWindowClosed();
            }
        });
}
