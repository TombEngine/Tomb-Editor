using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>A key that is typed on a drop-down list of a node belongs to the list: the shortcuts of the node editor (add, link, delete) do not run.</summary>
[TestClass]
[DoNotParallelize]
public class NodeListKeyTests
{
    [TestMethod]
    [DataRow(false, false)]
    [DataRow(false, true)]
    [DataRow(true, false)]
    [DataRow(true, true)]
    public void PlainKeysOnAListOfANode_RunNoNodeCommand(bool searchable, bool open)
        => WithNodes((nodes, view) =>
        {
            foreach (Key key in new[] { Key.A, Key.N, Key.C, Key.L, Key.Delete, Key.Back })
            {
                ComboBox list = ListOf(view, searchable);

                Assert.IsTrue(list.Focus());
                list.IsDropDownOpen = open;
                Settle();
                Assert.IsTrue(list.IsKeyboardFocusWithin);
                _ = Press(key);

                Assert.AreEqual(2, nodes.Nodes.Count, $"{key} is left to the list.");
                Assert.AreEqual(1, nodes.Nodes.Count(static node => node.IsSelected));
                list.IsDropDownOpen = false;
                Settle();
            }
        });

    [TestMethod]
    public void OtherKeys_KeepTheirNodeCommand()
        => WithNodes((nodes, view) =>
        {
            ComboBox list = ListOf(view, false);

            Assert.IsTrue(list.Focus());
            Assert.IsTrue(Press(Key.A, ModifierKeys.Control), "Ctrl+A on a list selects all nodes.");
            Assert.AreEqual(2, nodes.Nodes.Count(static node => node.IsSelected));
            Assert.IsTrue(Press(Key.Escape), "Escape on a closed list clears the selection.");
            Assert.AreEqual(0, nodes.Nodes.Count(static node => node.IsSelected));

            // An open list closes with Escape first.
            nodes.SelectAll();
            list.IsDropDownOpen = true;
            Settle();
            Assert.IsTrue(Press(Key.Escape));
            Assert.IsFalse(list.IsDropDownOpen);
            Assert.AreEqual(2, nodes.Nodes.Count(static node => node.IsSelected));

            Assert.IsTrue(view.Focus());
            Assert.IsTrue(Press(Key.N), "On the canvas the letters add nodes.");
            Assert.AreEqual(3, nodes.Nodes.Count);
        });

    [TestMethod]
    public void EscapeEndsTheTypingInANode_ThenClearsTheSelection_ThenCancelsTheWindow()
        => WithNodes((nodes, view) =>
        {
            Panel panel = ParentPanelOf(ListOf(view, true));
            var text = new TextBox { Width = 40.0 };

            panel.Children.Add(text);
            Settle();

            Assert.IsTrue(text.Focus());
            Assert.IsTrue(Press(Key.Escape));
            Assert.IsFalse(text.IsKeyboardFocused);
            Assert.IsTrue(view.IsKeyboardFocused);
            Assert.AreEqual(1, nodes.Nodes.Count(static node => node.IsSelected), "The key only ended the typing.");

            Assert.IsTrue(Press(Key.Escape));
            Assert.AreEqual(0, nodes.Nodes.Count(static node => node.IsSelected));

            Assert.IsFalse(Press(Key.Escape), "Nothing in the window needs the key any more, so it goes to the Cancel button.");
            Assert.IsTrue(Descendants<Button>(Window.GetWindow(view)).Single(static button => button.IsCancel).IsVisible);
        });

    [TestMethod]
    public void AListOfTheLevelThatChangesWhileAFunctionListIsOpen_LeavesTheNodeWithItsNewFunction()
        => WithNodes((nodes, view) =>
        {
            NodeFunction withLists = nodes.Nodes[0].AvailableFunctions.First(static function => function.Arguments.Any(static argument => argument.Type is ArgumentType.Moveables));

            nodes.Nodes[0].SelectedFunction = withLists;
            Settle();

            NodeViewModel shown = nodes.Nodes[0];
            NodeFunction[] others = [.. shown.AvailableFunctions.Where(static function => function.Arguments.Count == 0).Take(2)];
            TriggerNode node = shown.Node;

            Assert.IsTrue(shown.Arguments.Any(static argument => argument.Kind is ArgumentEditorKind.List));
            shown.IsFunctionListOpen = true;

            foreach (NodeFunction other in others)
            {
                shown.SelectedFunction = other;
                Settle();
                nodes.RefreshArgumentLists();
            }

            shown.IsFunctionListOpen = false;
            Settle();

            NodeViewModel rebuilt = nodes.Nodes.Single(model => ReferenceEquals(model.Node, node));

            Assert.AreSame(others[^1], rebuilt.SelectedFunction);
            Assert.AreEqual(0, rebuilt.Arguments.Count);
        });

    [TestMethod]
    public void EnterInTheSearchOfTheFunctionList_ChangesNoNode_AndAMatchThatIsTakenGivesTheNodeItsFunctionAtOnce()
        => WithNodes((nodes, view) =>
        {
            NodeViewModel first = nodes.Nodes[0];
            TriggerNode node = first.Node;
            var list = (SearchableComboBox)ListOf(view, true);

            // A text that several functions have.
            string text = first.AvailableFunctions.SelectMany(static function => function.Name.Split(' ')).Where(static word => word.Length > 4)
                .GroupBy(static word => word).First(static words => words.Count() > 2).Key;

            NodeFunction[] matches = [.. list.Items.Cast<NodeFunction>().Where(function => function.Name.Contains(text, StringComparison.OrdinalIgnoreCase))];

            string before = node.Function;

            Assert.IsTrue(list.Focus());
            list.IsDropDownOpen = true;
            Settle();
            list.SearchText = text;

            Assert.IsTrue(Press(Key.Enter));
            Assert.IsTrue(list.IsDropDownOpen && list.IsVisible && list.SearchTextBox!.IsKeyboardFocused, "The search goes on.");
            Assert.AreEqual(before, node.Function, "Enter in the search only shows the matches.");

            for (int i = 0; i <= 2; i++)
                Assert.IsTrue(Press(Key.Down));

            Assert.AreEqual(before, node.Function, "The arrow keys only mark a match.");
            Assert.IsTrue(Press(Key.Enter));
            Assert.AreEqual(matches[2].Signature, node.Function);
            Assert.AreEqual(matches[2].Arguments.Count, node.Arguments.Count, "The arguments belong to the function.");

            NodeViewModel shown = nodes.Nodes.Single(model => ReferenceEquals(model.Node, node));

            Assert.AreNotSame(first, shown);
            Assert.AreSame(matches[2], shown.SelectedFunction);
            Assert.AreEqual(matches[2].Arguments.Count, shown.Arguments.Count, "The node shows the arguments of the function.");

            // Back to the first function in one go, by a list that is closed.
            shown.SelectedFunction = matches[0];
            Settle();
            Assert.AreEqual(matches[0].Signature, node.Function);
            Assert.AreEqual(matches[0].Arguments.Count, nodes.Nodes.Single(model => ReferenceEquals(model.Node, node)).Arguments.Count);
        });

    private static void Settle()
        => Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

    private static void WithNodes(Action<NodeEditorViewModel, NodeEditorView> test)
        => StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            using var services = new DialogServiceScope();
            var set = new VolumeEventSet { Name = "Nodes" };

            foreach (Event setEvent in set.Events.Values)
                setEvent.Mode = EventSetMode.NodeEditor;

            rig.Workspace.Level.Settings.VolumeEventSets.Clear();
            rig.Workspace.Level.Settings.VolumeEventSets.Add(set);
            rig.Workspace.Selection.SelectObject(null);

            var model = rig.Workspace.MakeTool<EventSetEditorWindowViewModel>(false);
            var content = new EventSetEditorWindow { DataContext = model };
            var window = new Window { Content = content, Width = 1100, Height = 700, Left = 20, Top = 20, WindowStartupLocation = WindowStartupLocation.Manual };

            window.Show();
            _ = window.Activate();

            try
            {
                model.SelectedSet = set;
                Settle();

                NodeEditorViewModel nodes = model.NodeEditor ?? throw new InvalidOperationException("The node editor is not shown.");

                nodes.AddNodeOfKind(false, true, false);
                nodes.AddNodeOfKind(false, true, false);
                Settle();
                nodes.SelectSingle(nodes.Nodes[0]);

                test(nodes, Descendants<NodeEditorView>(content).Single());
            }
            finally
            {
                window.Close();
                model.OnWindowClosed();
            }
        });

    // A plain list of a node is not always there, so one is put into the node beside the function list.
    private static ComboBox ListOf(NodeEditorView view, bool searchable)
    {
        SearchableComboBox functions = Descendants<SearchableComboBox>(view).First(static list => list.Name == "functionCombo");

        if (searchable)
            return functions;

        Panel panel = ParentPanelOf(functions);

        if (panel.Children.OfType<ComboBox>().FirstOrDefault(static list => list is not SearchableComboBox) is not { } plain)
        {
            plain = new ComboBox { ItemsSource = new[] { "Apple", "Cat", "Lemon", "Nut" }, SelectedIndex = 0, Width = 40 };
            panel.Children.Insert(0, plain);
            Settle();
        }

        return plain;
    }

    private static Panel ParentPanelOf(DependencyObject element)
    {
        DependencyObject? parent = VisualTreeHelper.GetParent(element);

        while (parent is not null and not Panel { IsItemsHost: false })
            parent = VisualTreeHelper.GetParent(parent);

        return parent as Panel ?? throw new InvalidOperationException("The list is in no panel.");
    }

    private static bool Press(Key key, ModifierKeys modifiers = ModifierKeys.None)
    {
        var target = (UIElement?)Keyboard.FocusedElement ?? throw new InvalidOperationException("Nothing has the focus.");
        PresentationSource source = PresentationSource.FromVisual(target) ?? throw new InvalidOperationException("The element with the focus is not shown.");
        KeyEventArgs e = SyntheticKeyEvents.KeyDown(source, key, modifiers);

        target.RaiseEvent(e);

        if (!e.Handled)
        {
            e = SyntheticKeyEvents.KeyDown(source, key, modifiers);
            e.RoutedEvent = Keyboard.KeyDownEvent;
            target.RaiseEvent(e);
        }

        Settle();

        return e.Handled;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                yield return match;

            foreach (T nested in Descendants<T>(child))
                yield return nested;
        }
    }
}
