using System;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Controls;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>The keys of the mesh editor: the box of the vertex number after a pick, and the key that turns the texture.</summary>
[TestClass]
[DoNotParallelize]
public sealed class MeshEditorKeyTests
{
    [TestMethod]
    public void APickedVertexGivesTheFocusToTheBoxOfItsNumber_WhereTheKeysOfTheMeshStillWork()
    {
        Run((editor, view, window) =>
        {
            PanelRenderingMesh panel = PanelOf<PanelRenderingMesh>(view, "_panelMesh");
            editor.EditingModeIndex = (int)MeshEditingMode.VertexRemap - 1;
            InputWindow.Flush();

            panel.CurrentElement = 1;
            InputWindow.Flush();

            var box = (NumericUpDown)view.FindName("vertexNumberBox");
            Assert.IsTrue(box.IsKeyboardFocusWithin);
            Assert.AreEqual(box.TextBox!.Text, box.TextBox.SelectedText, "Typing replaces the number.");

            Assert.IsFalse(window.Press(Key.D5), "A digit goes to the box.");
            Assert.IsTrue(window.Press(Key.Escape));
            Assert.AreEqual(-1, panel.CurrentElement, "Escape clears the picked vertex.");
        });
    }

    [TestMethod]
    [DataRow(Key.Oem5)]
    [DataRow(Key.OemBackslash)]
    public void BothBackslashKeysTurnTheTexture(Key key)
    {
        Run((editor, view, window) =>
        {
            PanelTextureMap map = PanelOf<PanelTextureMap>(view, "_panelTextureMap");
            editor.EditingModeIndex = (int)MeshEditingMode.FaceAttributes - 1;
            map.VisibleTexture = WadFixture.CheckerTexture(32, 32);
            InputWindow.Focus(InputWindow.Find<TreeViewItem>(view).First());

            Assert.IsTrue(window.Press(key));
        });
    }

    [TestMethod]
    public void UndoAndRedoWorkFromTheBoxOfTheVertexNumber()
    {
        Run((editor, view, window) =>
        {
            editor.EditingModeIndex = (int)MeshEditingMode.VertexRemap - 1;
            PanelOf<PanelRenderingMesh>(view, "_panelMesh").CurrentElement = 1;
            InputWindow.Flush();

            editor.VertexTools.VertexNum = 0;
            editor.VertexTools.RemapVertexCommand.Execute(null);
            InputWindow.Flush();
            Assert.IsTrue(editor.UndoEnabled);

            InputWindow.Focus(((NumericUpDown)view.FindName("vertexNumberBox")).TextBox!);

            Assert.IsTrue(window.Press(Key.Z, ModifierKeys.Control), "The key is one of the mesh, not of the text.");
            Assert.IsFalse(editor.UndoEnabled);
            Assert.IsTrue(window.Press(Key.Y, ModifierKeys.Control));
            Assert.IsTrue(editor.UndoEnabled);
        });
    }

    [TestMethod]
    public void ADoubleClickRenamesTheMeshOnItsRowOnly()
    {
        Run((editor, view, _) =>
        {
            var tree = (TreeView)view.FindName("meshTree");
            MethodInfo doubleClick = typeof(TreeView).GetMethod("OnMouseDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            int renames = 0;
            RowDoubleClick.SetCommand(tree, new CountingCommand(RowDoubleClick.GetCommand(tree)!, () => renames++));

            foreach ((DependencyObject source, int expected) in new (DependencyObject, int)[] { (InputWindow.Find<ScrollViewer>(tree).First(), 0), (InputWindow.Find<TreeViewItem>(tree).Last(), 1) })
            {
                doubleClick.Invoke(tree, [new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = source }]);

                Assert.AreEqual(expected, renames);
            }
        });
    }

    // Stands before the command of the tree, which would open the box for the name.
    private sealed class CountingCommand(ICommand command, Action executed) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => command.CanExecuteChanged += value;
            remove => command.CanExecuteChanged -= value;
        }

        public bool CanExecute(object? parameter) => command.CanExecute(parameter);

        public void Execute(object? parameter) => executed();
    }

    private static T PanelOf<T>(MeshEditorWindow view, string field)
        => (T)typeof(MeshEditorWindow).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view)!;

    private static void Run(Action<MeshEditorWindowViewModel, MeshEditorWindow, InputWindow> body)
    {
        StaUiThread.Run(() => InputWindow.WithoutRendering(() =>
        {
            using var scope = new ToolScope();
            var wad = new Wad2();
            wad.Statics.Add(new WadStaticId(1), WadFixture.Static(1, WadFixture.CheckerTexture(32, 32), WadMeshLightingType.Normals));
            scope.Wads.Destination = wad;

            var editor = new MeshEditorWindowViewModel(scope.OpenEditor(), scope.Messenger, scope.Configuration);
            var view = new MeshEditorWindow { DataContext = editor };
            using var window = new InputWindow(view, 1000.0, 700.0);

            MeshEditorTreeNode mesh = editor.Tree.Leaves.First();
            mesh.IsSelected = true;
            editor.SelectTreeNode(mesh);
            InputWindow.Flush();

            body(editor, view, window);
        }));
    }
}
