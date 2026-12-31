using CommunityToolkit.Mvvm.Messaging;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Data;
using TestSupport;
using TombLib.Wad;
using TombLib.WPF.Services;
using WadTool.Editors;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.StateChangesEditor;

/// <summary>The grid of the state changes window: a number that was typed is in the animation as soon as its cell is left.</summary>
[TestClass]
[DoNotParallelize]
public sealed class StateChangesEditorWindowTests
{
    [TestMethod]
    [DataRow("77", (ushort)77)]
    [DataRow("99999", null)]
    public void LeavingACellSavesItsNumber_WhileTheRowIsStillEdited(string typed, ushort? expected)
    {
        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = WadFixture.Create();
            var editor = scope.EditAnimations(new WadMoveableId(35));
            var states = editor.Animations[1].WadAnimation.StateChanges;
            var viewModel = new StateChangesEditorWindowViewModel(editor, editor.Animations[1], localizationService: new LocalizationService());
            var view = new StateChangesEditorWindow { DataContext = viewModel };
            using var window = new InputWindow(view);
            var grid = (DataGrid)view.FindName("dataGrid");
            int before = viewModel.Rows[0].StateId;

            grid.CurrentCell = new DataGridCellInfo(viewModel.Rows[0], grid.Columns.Single(static column => column is DataGridBoundColumn { Binding: Binding { Path.Path: "StateId" } }));
            Assert.IsTrue(grid.BeginEdit());
            InputWindow.Flush();

            TextBox box = InputWindow.Find<TextBox>(grid).Single();
            box.Text = typed;

            // The next cell of the row takes the focus, as Tab or a click on it does.
            DataGridCell next = InputWindow.Find<DataGridCell>(grid).First(cell => ReferenceEquals(cell.DataContext, viewModel.Rows[0]) && cell.Column.DisplayIndex > grid.CurrentCell.Column.DisplayIndex);
            InputWindow.Focus(next);

            Assert.AreEqual(expected ?? before, viewModel.Rows[0].StateId, "A number that does not fit goes back to the one before.");
            Assert.AreEqual(expected is not null, states.Any(static state => state.StateId == 77));
            Assert.AreEqual(expected is not null, editor.UndoManager.UndoPossible);
        });
    }

    [TestMethod]
    public void AcceptingOrApplyingWithoutAnEdit_LeavesNoStepAndKeepsTheRedo()
    {
        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = WadFixture.Create();
            var editor = scope.EditAnimations(new WadMoveableId(35));
            var animation = editor.Animations[1];
            bool isReported = false;

            editor.UndoManager.PushAnimationChanged(editor, animation);
            editor.UndoManager.Undo();
            editor.Messenger.Register<AnimationChangedMessage>(this, (_, _) => isReported = true);

            // Two groups of one state, which only an edit joins.
            animation = editor.Animations[1];
            animation.WadAnimation.StateChanges.Add(animation.WadAnimation.StateChanges[0].Clone());
            int groups = animation.WadAnimation.StateChanges.Count;

            var viewModel = new StateChangesEditorWindowViewModel(editor, animation, localizationService: new LocalizationService());
            viewModel.ApplyCommand.Execute(null);
            viewModel.ConfirmCommand.Execute(null);

            Assert.AreEqual(true, viewModel.DialogResult);
            Assert.IsFalse(editor.UndoManager.UndoPossible);
            Assert.IsTrue(editor.UndoManager.RedoPossible);
            Assert.IsFalse(isReported, "The animation did not change, so nothing marks it as changed.");
            Assert.AreEqual(groups, animation.WadAnimation.StateChanges.Count);

            // A deleted row is an edit that only OK takes over.
            viewModel.Rows.RemoveAt(0);
            viewModel.ConfirmCommand.Execute(null);
            Assert.IsTrue(editor.UndoManager.UndoPossible);
        });
    }

    [TestMethod]
    [DataRow("close")]
    [DataRow("another animation")]
    public void ANumberThatIsStillTyped_IsSavedInItsAnimation(string way)
    {
        StaUiThread.Run(() =>
        {
            using var scope = new ToolScope();
            scope.Wads.Destination = WadFixture.Create();
            var editor = scope.EditAnimations(new WadMoveableId(35));
            var animation = editor.Animations[1];
            var viewModel = new StateChangesEditorWindowViewModel(editor, animation, localizationService: new LocalizationService());
            var view = new StateChangesEditorWindow { DataContext = viewModel };
            using var window = new InputWindow(view);
            var grid = (DataGrid)view.FindName("dataGrid");

            grid.CurrentCell = new DataGridCellInfo(viewModel.Rows[0], grid.Columns.Single(static column => column is DataGridBoundColumn { Binding: Binding { Path.Path: "StateId" } }));
            Assert.IsTrue(grid.BeginEdit());
            InputWindow.Flush();
            InputWindow.Find<TextBox>(grid).Single().Text = "77";

            if (way == "close")
                Assert.IsTrue(viewModel.CanClose());
            else
                editor.Messenger.Send(new CurrentAnimationChangedMessage(animation, editor.Animations[0]));

            Assert.IsTrue(animation.WadAnimation.StateChanges.Any(static state => state.StateId == 77));
            Assert.IsFalse(editor.Animations[0].WadAnimation.StateChanges.Any(static state => state.StateId == 77));
        });
    }
}
