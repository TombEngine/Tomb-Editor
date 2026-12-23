using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Surfaces;
using TombLib.LevelData;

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

            rig.Editor.Level.Settings.VolumeEventSets.Clear();
            rig.Editor.Level.Settings.VolumeEventSets.Add(set);
            rig.Editor.SelectedObject = null;

            var model = new EventSetEditorWindowViewModel(rig.Editor, false);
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
