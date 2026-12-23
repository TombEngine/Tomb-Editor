using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;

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

    private static NodeEditorViewModel NodesOf(EventSetEditorWindowViewModel viewModel)
        => viewModel.NodeEditor ?? throw new InvalidOperationException("The event has nodes.");

    private static TreeViewItem FocusFirstSet(EventSetEditorWindow view)
    {
        TreeViewItem row = ShownView.Find<TreeViewItem>((TreeView)view.FindName("setsTree")).First();

        ShownView.Focus(row);

        return row;
    }

    private static void Run(Action<EventSetEditorWindow, EventSetEditorWindowViewModel> body)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var scope = new DialogServiceScope();
            List<EventSet> sets = rig.Editor.Level.Settings.VolumeEventSets;

            sets.Clear();

            foreach (string name in new[] { "First set", "Second set" })
            {
                var set = new VolumeEventSet { Name = name };

                foreach (Event entry in set.Events.Values)
                    entry.Mode = EventSetMode.NodeEditor;

                sets.Add(set);
            }

            rig.Editor.SelectedObject = null;

            var viewModel = new EventSetEditorWindowViewModel(rig.Editor, global: false);
            var view = new EventSetEditorWindow();

            using (new ShownView(view, viewModel, 1100.0, 700.0))
            {
                viewModel.SelectedSet = sets[0];
                ShownView.Pump();
                body(view, viewModel);
            }

            viewModel.OnWindowClosed();
        });
}
