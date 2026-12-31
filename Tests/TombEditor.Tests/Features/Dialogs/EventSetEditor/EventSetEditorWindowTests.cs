using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>The keys and the mouse in the shown event set editor.</summary>
[TestClass]
[DoNotParallelize]
public class EventSetEditorWindowTests
{
    [TestMethod]
    public void TheKeysOfTheNodes_WorkWhileTheListOfTheSetsHasTheFocus()
        => Run((view, viewModel) =>
        {
            NodeEditorViewModel nodes = NodesOf(viewModel);
            TreeViewItem row = FocusFirstSet(view);

            Assert.IsTrue(ShownView.Press(row, Key.N));
            Assert.AreEqual(1, nodes.Nodes.Count);

            Assert.IsTrue(ShownView.Press(row, Key.C));
            Assert.AreEqual(2, nodes.Nodes.Count);
        });

    [TestMethod]
    public void DeleteInTheListOfTheSets_LeavesTheNodesAlone()
        => Run((view, viewModel) =>
        {
            NodeEditorViewModel nodes = NodesOf(viewModel);

            nodes.AddNodeOfKind(false, true, false);
            nodes.SelectAll();

            _ = ShownView.Press(FocusFirstSet(view), Key.Back);

            Assert.AreEqual(1, nodes.Nodes.Count);
        });

    [TestMethod]
    public void TypingInTheSearchBox_LeavesTheSelectedSet_AndEnterFindsTheNextOne()
        => Run((view, viewModel) =>
        {
            var search = (TextBox)view.FindName("searchBox");

            ((Popup)view.FindName("searchPopup")).IsOpen = true;
            ShownView.Pump();
            search.Text = "Second";
            ShownView.Pump();

            Assert.AreEqual("First set", viewModel.SelectedSet?.Name);

            _ = ShownView.Press(search, Key.Enter);

            Assert.AreEqual("Second set", viewModel.SelectedSet?.Name);
        });

    [TestMethod]
    public void EscapeInTheSearchBox_ClosesTheSearch()
        => Run((view, viewModel) =>
        {
            var search = (SearchBox)view.FindName("searchBox");
            var popup = (Popup)view.FindName("searchPopup");

            popup.IsOpen = true;
            ShownView.Pump();
            search.Text = "Second";

            Assert.IsTrue(ShownView.Press(search, Key.Escape));
            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual("First set", viewModel.SelectedSet?.Name);
        });

    [TestMethod]
    public void ARightClickOnTheBodyOfANode_OpensTheListOfTheFunctions()
        => Run((view, viewModel) =>
        {
            NodesOf(viewModel).AddNodeOfKind(false, true, false);
            view.UpdateLayout();
            ShownView.Pump();

            var canvas = (FrameworkElement)ShownView.Find<NodeEditorView>(view).Single();
            Thumb body = ShownView.Find<Thumb>(canvas).First(static thumb => thumb is { DataContext: NodeViewModel, IsEnabled: true });

            body.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseUpEvent });
            ShownView.Pump();

            FunctionListWindow list = Application.Current.Windows.OfType<FunctionListWindow>().Single();

            list.Close();
            ShownView.Pump();
        });

    [TestMethod]
    public void ARightClickInTheTextBoxThatIsEdited_LeavesItsOwnMenu()
        => Run((view, viewModel) =>
        {
            NodeEditorViewModel nodes = NodesOf(viewModel);

            nodes.AddNodeOfKind(false, true, false);

            NodeViewModel node = nodes.Nodes.Single();

            node.SelectedFunction = node.AvailableFunctions.First(static function => function.Arguments.Any(static argument => argument.Type is ArgumentType.String));
            view.UpdateLayout();
            ShownView.Pump();

            NodeEditorView canvas = ShownView.Find<NodeEditorView>(view).Single();
            TextBox box = ShownView.Find<TextBox>(canvas).First(static box => box is { DataContext: ArgumentViewModel, IsVisible: true, IsEnabled: true });

            ShownView.Focus(box);

            var click = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Right) { RoutedEvent = UIElement.PreviewMouseUpEvent };

            box.RaiseEvent(click);
            ShownView.Pump();

            Assert.IsFalse(click.Handled);
            Assert.AreEqual(0, Application.Current.Windows.OfType<FunctionListWindow>().Count());
        });

    [TestMethod]
    [DataRow(EventSetMode.NodeEditor)]
    [DataRow(EventSetMode.LevelScript)]
    public void TheEnableBox_ShowsAndSwitchesTheEvent_AndOkMakesItOneUndoStep(EventSetMode mode)
        => Run((view, viewModel, workspace) =>
        {
            Event entry = viewModel.CurrentEvent ?? throw new InvalidOperationException("The set has an event.");

            viewModel.IsLevelScriptMode = mode is EventSetMode.LevelScript;
            viewModel.IsNodeEditorMode = mode is EventSetMode.NodeEditor;
            ShownView.Pump();
            workspace.Document.MarkSaved();

            CheckBox box = ShownView.Find<CheckBox>(view).Single(static box => box.IsVisible && box.GetBindingExpression(ToggleButton.IsCheckedProperty)
                is { ParentBinding.Path.Path: "DataContext.CurrentEventEnabled" });

            Assert.IsTrue(entry.Enabled, "An event is on when it is made.");
            Assert.AreEqual(true, box.IsChecked, "The box shows an event that is on.");

            box.IsChecked = false;
            Assert.IsFalse(entry.Enabled, "The box switches the event off.");

            viewModel.OkCommand.Execute(null);
            viewModel.OnWindowClosed();

            Assert.IsTrue(workspace.Document.HasUnsavedChanges, "The level has to be saved.");
            Assert.IsFalse(entry.Enabled);

            workspace.Undo.Undo();
            Assert.IsTrue(entry.Enabled);

            workspace.Undo.Redo();
            Assert.IsFalse(entry.Enabled);
        });

    private static NodeEditorViewModel NodesOf(EventSetEditorWindowViewModel viewModel)
        => viewModel.NodeEditor ?? throw new InvalidOperationException("The event has nodes.");

    private static TreeViewItem FocusFirstSet(EventSetEditorWindow view)
    {
        TreeViewItem row = ShownView.Find<TreeViewItem>((TreeView)view.FindName("setsTree")).First();

        ShownView.Focus(row);

        return row;
    }

    private static void Run(Action<EventSetEditorWindow, EventSetEditorWindowViewModel> body)
        => Run((view, viewModel, _) => body(view, viewModel));

    private static void Run(Action<EventSetEditorWindow, EventSetEditorWindowViewModel, Workspace> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            List<EventSet> sets = rig.Workspace.Level.Settings.VolumeEventSets;

            sets.Clear();

            foreach (string name in new[] { "First set", "Second set" })
            {
                var set = new VolumeEventSet { Name = name };

                foreach (Event entry in set.Events.Values)
                    entry.Mode = EventSetMode.NodeEditor;

                sets.Add(set);
            }

            rig.Workspace.Selection.SelectObject(null);

            var viewModel = rig.Workspace.MakeTool<EventSetEditorWindowViewModel>(false);
            var view = new EventSetEditorWindow();

            using (new ShownView(view, viewModel, 1100.0, 700.0))
            {
                viewModel.SelectedSet = sets[0];
                ShownView.Pump();
                body(view, viewModel, rig.Workspace);
            }

            viewModel.OnWindowClosed();
        });
}
