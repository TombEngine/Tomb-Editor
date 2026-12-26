using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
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

    [TestMethod]
    public void AnotherOrderIsOneUndoStep()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using Workspace workspace = CreateWorkspace("", "", "");
            var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

            viewModel.MoveNode(viewModel.TreeRoots[2], viewModel.TreeRoots[0], SetDropPlace.Before);
            Accept(viewModel);

            Assert.AreEqual("C,A,B", Order(workspace));

            workspace.Undo.Undo();

            Assert.AreEqual("A,B,C", Order(workspace));
            Assert.IsFalse(workspace.Undo.UndoPossible, "One step.");

            workspace.Undo.Redo();

            Assert.AreEqual("C,A,B", Order(workspace));
        });

    [TestMethod]
    public void OkWithoutAChangeIsNoUndoStep_AlsoWhenTheListShowsTheSetsInAnotherOrder()
        => StaUiThread.Run(() =>
        {
            // The list shows the sets of one folder together, although another set is between them in the level.
            using var scope = new DialogServiceScope();
            using Workspace workspace = CreateWorkspace("Folder", "", "Folder");

            Accept(workspace.MakeTool<EventSetEditorWindowViewModel>(false));

            Assert.IsFalse(workspace.Undo.UndoPossible);
            Assert.AreEqual("A,B,C", Order(workspace));
        });

    private static void Accept(EventSetEditorWindowViewModel viewModel)
    {
        viewModel.OkCommand.Execute(null);
        viewModel.OnWindowClosed();
    }

    private static string Order(Workspace workspace)
        => string.Join(",", workspace.Level.Settings.VolumeEventSets.Select(static set => set.Name));

    // The sets A, B and C with a folder each.
    private static Workspace CreateWorkspace(params string[] folders)
    {
        Workspace workspace = Workspace.Create();

        for (int index = 0; index < folders.Length; index++)
            workspace.Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = ((char)('A' + index)).ToString(), Folder = folders[index] });

        return workspace;
    }

    private static void Run(Action<EventSetEditorWindowViewModel, Func<string>> body, string folderOfLast = "")
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using Workspace workspace = Workspace.Create();
            List<EventSet> sets = workspace.Level.Settings.VolumeEventSets;

            foreach (string name in new[] { "A", "B", "C" })
                sets.Add(new VolumeEventSet { Name = name });

            sets[^1].Folder = folderOfLast;

            var viewModel = workspace.MakeTool<EventSetEditorWindowViewModel>(false);

            try
            {
                body(viewModel, () => string.Join(",", workspace.Level.Settings.VolumeEventSets.Select(static set => set.Name)));
            }
            finally
            {
                viewModel.OnWindowClosed();
            }
        });
}
